"""Standalone, range-based source clip extraction; no speech alignment required."""
from pathlib import Path
import hashlib, json, math, subprocess, zipfile

def guide():
    return {'purpose':'Extract reviewed source ranges as separate video files without narration or alignment.', 'sequence':['Call clip_probe with data.source, visually inspect the source and identify ranges in seconds.','Call clip_cut with unique request_id and data {source, output_folder, ranges:[{start,end}], audio:"keep"|"mute"}.','Poll the returned job_id and inspect the files, boundaries and audio.'], 'limits':'No automatic face detection; do not claim footage was inspected from sampled metadata. Existing text and graphics remain baked into the source. Never retry a failed or uncertain job without inspecting its output folder.'}

def inspect(data):
    p=Path(data.get('source',''))
    if not p.is_absolute(): raise ValueError('source must be an absolute path')
    p=p.resolve(strict=True)
    if not p.is_file(): raise ValueError('source must be a file')
    info=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_format','-show_streams','-of','json',str(p)],text=True))
    video=next((v for v in info.get('streams',[]) if v.get('codec_type')=='video' and not v.get('disposition',{}).get('attached_pic')),None)
    if not video: raise ValueError('source has no video stream')
    duration=float(info['format']['duration'])
    if not math.isfinite(duration) or duration<=0: raise ValueError('source duration unavailable')
    return {'source':str(p),'duration':duration,'width':video['width'],'height':video['height'],'video_stream':video['index'],'audio_present':any(x.get('codec_type')=='audio' for x in info['streams'])}

def cut(data,request_id):
    info=inspect(data); ranges=data.get('ranges'); audio=data.get('audio','keep')
    if audio not in ('keep','mute'): raise ValueError('audio must be keep or mute')
    if not isinstance(ranges,list) or not 1<=len(ranges)<=500: raise ValueError('Supply 1–500 ranges')
    intervals=[]
    for item in ranges:
        if not isinstance(item,dict): raise ValueError('Each range must have start and end')
        a=float(item['start']); b=float(item['end'])
        if not math.isfinite(a) or not math.isfinite(b) or not 0<=a<b<=info['duration']+.001: raise ValueError('Invalid source range')
        intervals.append((a,min(b,info['duration'])))
    destination=Path(data.get('output_folder',''))
    if not destination.is_absolute() or not destination.is_dir(): raise ValueError('output_folder must be an existing absolute directory')
    folder=destination/('RAVIX-clips-'+request_id)
    folder.mkdir(exist_ok=False)
    results=[]
    for i,(start,end) in enumerate(intervals,1):
        target=folder/('clip-%03d.mp4'%i)
        cmd=['ffmpeg','-v','error','-n','-ss',str(start),'-i',info['source'],'-t',str(end-start),'-map','0:'+str(info['video_stream'])]
        if audio=='keep' and info['audio_present']: cmd+=['-map','0:a:0','-c:a','aac','-b:a','192k']
        else: cmd+=['-an']
        cmd+=['-c:v','libx264','-preset','fast','-crf','18','-pix_fmt','yuv420p','-movflags','+faststart',str(target)]
        subprocess.run(cmd,check=True)
        actual=inspect({'source':str(target)})
        if abs(actual['duration']-(end-start))>0.25: raise ValueError('Output duration verification failed: '+str(target))
        if audio=='keep' and info['audio_present'] and not actual['audio_present']: raise ValueError('Output audio missing: '+str(target))
        results.append({'path':str(target),'start':start,'end':end,'duration':actual['duration'],'audio_present':actual['audio_present']})
    archive=folder/'clips.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_STORED) as z:
        for x in results:z.write(x['path'],arcname=Path(x['path']).name)
    result={'folder':str(folder),'source':info['source'],'audio':audio,'clips':results,'zip':str(archive),'review':'Inspect actual frames at every cut and listen to output audio.'}
    (folder/'manifest.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    return result
