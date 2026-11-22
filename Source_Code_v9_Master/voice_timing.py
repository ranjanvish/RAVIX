"""Standalone voice alignment through the same isolated RAVIX WhisperX worker."""
from pathlib import Path
import hashlib, json, os, re, subprocess, sys, time

ROOT=Path(__file__).resolve().parent
DATA=Path(os.environ.get('RAVIX_VOICE_DATA', str(ROOT/'Data'/'VoiceTiming')))

def folder(task):
    if not re.fullmatch(r'[a-zA-Z0-9_-]{1,100}',str(task)):raise ValueError('Invalid timing task ID')
    return DATA/str(task)

def write(path,value):
    temp=path.with_suffix('.tmp');temp.write_text(json.dumps(value,ensure_ascii=False),encoding='utf-8');os.replace(temp,path)

def status(task):
    p=folder(task)
    if not (p/'status.json').exists():return {'task_id':task,'state':'queued','stage':'Waiting for worker','completed_stages':0,'total_stages':5}
    s=json.loads((p/'status.json').read_text(encoding='utf-8'))
    if s['state']=='complete':s['words']=json.loads((p/'words.json').read_text(encoding='utf-8'))
    return s

def analyze(data,task):
    p=folder(task);p.mkdir(parents=True,exist_ok=True)
    audio=Path(str(data.get('audio',''))).resolve(strict=True)
    if not audio.is_file() or audio.suffix.lower() not in {'.wav','.mp3','.m4a','.aac','.ogg','.flac','.wma','.mp4','.mov','.webm','.opus','.mkv','.aiff','.aif','.m4b'}:raise ValueError('Choose a supported audio or video file')
    script=str(data.get('transcript','')).strip()
    if len(script)>500000:raise ValueError('Transcript is too large')
    language=str(data.get('language','auto'))
    if language!='auto' and not re.fullmatch('[a-z]{2,3}',language):raise ValueError('Invalid language')
    with audio.open('rb') as audio_file:
        digest=hashlib.file_digest(audio_file,'sha256').hexdigest()
    request={'audio_path':str(audio),'transcript':script or None,'language':language,'audio_hash':digest}
    signature=hashlib.sha256(json.dumps(request,sort_keys=True).encode()).hexdigest()
    lock=p/'request.json'
    try:
        with lock.open('x',encoding='utf-8') as f:json.dump({'signature':signature,**request},f,ensure_ascii=False)
    except FileExistsError:
        # Retry reading in case another process is still writing
        for _attempt in range(5):
            try:
                old=json.loads(lock.read_text(encoding='utf-8'))
                break
            except (json.JSONDecodeError, OSError):
                import time as _t; _t.sleep(0.1)
        else:
            raise ValueError('Task lock file is corrupted; delete '+str(lock)+' and retry')
        if old['signature']!=signature:raise ValueError('Task ID already belongs to different inputs')
        return status(task)
    state={'task_id':task,'state':'running','stage':'Loading WhisperX','completed_stages':0,'total_stages':5,'started':time.time(),'audio':str(audio),'name':audio.name,'mode':'script' if script else 'audio_only','language':language}
    write(p/'status.json',state)
    try:
        modelroot=Path(os.environ.get('RAVIX_WHISPERX_ROOT',str(ROOT/'RAVIX AI Models'/'WhisperX-Fast')))
        python=modelroot/'runtime'/'Scripts'/'python.exe'
        if not python.is_file():raise RuntimeError('WhisperX runtime not installed. Install/repair it in RAVIX Models.')
        worker={**request,'model_root':str(modelroot),'output_json':str(p/'words.json'),'progress_path':str(p/'status.json')}
        write(p/'worker.json',worker)
        env=dict(os.environ,HF_HOME=str(modelroot/'cache'),HF_HUB_CACHE=str(modelroot/'cache'/'hub'),TORCH_HOME=str(modelroot/'cache'/'torch'),PYTHONUTF8='1')
        with (p/'worker.log').open('w',encoding='utf-8') as log:
            result=subprocess.run([str(python),str(ROOT/'whisperx_runner.py'),str(p/'worker.json')],env=env,stdout=log,stderr=log,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        if result.returncode:raise RuntimeError((p/'worker.log').read_text(encoding='utf-8',errors='replace')[-2200:])
        words=json.loads((p/'words.json').read_text(encoding='utf-8'))
        state=json.loads((p/'status.json').read_text(encoding='utf-8'))
        state.update(state='complete',stage='Alignment complete',completed_stages=5,word_count=len(words),transcript=' '.join(w['word'] for w in words),finished=time.time(),review_needed=not bool(script))
        write(p/'status.json',state)
        return status(task)
    except Exception as e:
        state.update(state='failed',stage='Alignment failed',error=str(e),finished=time.time());write(p/'status.json',state);raise
