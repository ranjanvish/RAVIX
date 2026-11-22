import argparse,json,subprocess,time,wave,uuid,urllib.request,hashlib,os
from pathlib import Path
ROOT=Path(__file__).resolve().parent
EXE=ROOT/'auto-editor.exe'
def run(action,source=None,preset='natural'):
 if action=='status': return {'ok':EXE.exists(),'version':subprocess.check_output([str(EXE),'--version'],text=True).strip(),'root':str(ROOT)}
 if action=='check-update':
  req=urllib.request.Request('https://api.github.com/repos/WyattBlue/auto-editor/releases/latest',headers={'User-Agent':'RAVIX-AutoEditor'})
  with urllib.request.urlopen(req,timeout=30) as r: data=json.load(r)
  return {'ok':True,'installed':run('status')['version'],'latest':data['tag_name'],'release_url':data['html_url']}
 if action not in ('clean','preview'): raise ValueError('Unknown action')
 src=Path(source or '').resolve()
 if not src.is_file(): raise ValueError('Select an existing local audio file')
 if preset not in ('natural','tight'): raise ValueError('Unknown preset')
 outdir=Path(os.environ.get('RAVIX_OUTPUT_FOLDER') or Path.home()/'Downloads');outdir.mkdir(exist_ok=True)
 out=outdir/('.ravix-'+uuid.uuid4().hex+'.wav')
 args=[str(EXE),str(src),'--edit','audio:-40dB','--margin','0.12s,0.18s' if preset=='natural' else '0.06s,0.09s','--smooth','0.35s,0.1s' if preset=='natural' else '0.2s,0.1s','-vn','-c:a','pcm_s16le','--no-open','--progress','none']
 args+=['--stats'] if action=='preview' else ['-o',str(out)]
 start=time.perf_counter();p=subprocess.run(args,capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=7200)
 if p.returncode: raise RuntimeError((p.stderr+p.stdout)[-4000:])
 result={'ok':True,'elapsed_seconds':round(time.perf_counter()-start,3),'preset':preset,'source':str(src),'log':(p.stdout+p.stderr)[-4000:]}
 if action=='clean':
  with wave.open(str(out),'rb') as w:
   duration=w.getnframes()/w.getframerate()
   if duration<=0: raise RuntimeError('Empty output')
   result.update(output=str(out),duration_seconds=duration,sample_rate=w.getframerate())
  base=src.stem+'-'+preset
  for index in range(1,1000000):
   final=outdir/(base+' ('+str(index)+').wav')
   try: os.link(out,final); break
   except FileExistsError: continue
  else: raise RuntimeError('No available output name')
  out.unlink()
  result['output']=str(final)
  reports=ROOT/'Reports';reports.mkdir(exist_ok=True)
  (reports/(uuid.uuid4().hex+'.json')).write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
 return result
if __name__=='__main__':
 parser=argparse.ArgumentParser();parser.add_argument('action',choices=['status','check-update','clean','preview']);parser.add_argument('source',nargs='?');parser.add_argument('--preset',default='natural');a=parser.parse_args()
 try: print(json.dumps(run(a.action,a.source,a.preset),ensure_ascii=False))
 except Exception as e: print(json.dumps({'ok':False,'error':str(e)}));raise SystemExit(1)
