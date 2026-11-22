import argparse,json,subprocess,sys,os,uuid,shutil,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parent
SCRIPT=ROOT/'service'/'scripts'
SUPPORTED={'.jpg','.jpeg','.png','.webp','.tif','.tiff','.bmp','.gif','.avif','.heic','.mp4','.mov','.m4v'}
def invoke(script,args):
 p=subprocess.run([sys.executable,str(SCRIPT/script),*args],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=7200)
 # inspect_file.py uses exit code 1 to mean "findings detected" while still
 # emitting a valid JSON inspection report. Treat that as data, not failure;
 # clean_file.py and other actions must still exit successfully.
 if p.returncode not in ((0,1) if script=='inspect_file.py' else (0,)):
  raise RuntimeError((p.stderr or p.stdout)[-5000:])
 try:return json.loads(p.stdout)
 except json.JSONDecodeError:raise RuntimeError('Tool did not return valid JSON: '+p.stdout[-1000:])
def work(action,source=None):
 if action=='status':return {'ok':True,'tool':'watermarks-remover metadata','commit':(ROOT/'upstream-commit.txt').read_text().strip(),'exiftool_available':bool(shutil.which('exiftool')),'warning':'Pixel/waveform watermarks are not removed or verified.'}
 src=Path(source or '').resolve()
 if not src.is_file() or src.suffix.lower() not in SUPPORTED:raise ValueError('Choose an existing supported image or video file')
 before=invoke('inspect_file.py',[str(src),'--json'])
 if action=='inspect':return {'ok':True,'file':str(src),'inspection':before,'warning':'This inspection cannot prove absence of invisible pixel or audio watermarks.'}
 outdir=Path(os.environ.get('RAVIX_OUTPUT_FOLDER') or Path.home()/'Downloads');outdir.mkdir(exist_ok=True)
 temp=outdir/('.ravix-metadata-'+uuid.uuid4().hex+src.suffix)
 try:
  result=invoke('clean_file.py',[str(src),'-o',str(temp),'--json'])
  if not temp.is_file() or temp.stat().st_size==0:raise RuntimeError('No output file generated')
  after=invoke('inspect_file.py',[str(temp),'--json'])
  for i in range(1,1000000):
   dest=outdir/(src.stem+'-metadata-clean ('+str(i)+')'+src.suffix)
   try:os.link(temp,dest);break
   except FileExistsError:continue
  else:raise RuntimeError('No available output name')
  return {'ok':True,'source':str(src),'output':str(dest),'result':result,'after':after,'warning':'Metadata inspection is format-dependent; pixel/audio watermarks and external records are not verified. C2PA provenance may be removed.'}
 finally:
  if temp.exists():temp.unlink()
if __name__=='__main__':
 if hasattr(sys.stdout, 'reconfigure'): sys.stdout.reconfigure(encoding='utf-8', errors='backslashreplace')
 if hasattr(sys.stderr, 'reconfigure'): sys.stderr.reconfigure(encoding='utf-8', errors='backslashreplace')
 a=argparse.ArgumentParser();a.add_argument('action',choices=['status','inspect','clean']);a.add_argument('file',nargs='?');args=a.parse_args()
 try:print(json.dumps(work(args.action,args.file),ensure_ascii=False))
 except Exception as e:print(json.dumps({'ok':False,'error':str(e)},ensure_ascii=False));raise SystemExit(1)
