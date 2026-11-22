import argparse,json,subprocess,sys,os,tempfile,time,uuid
from pathlib import Path

def probe(p):
 q=subprocess.run(['ffprobe.exe','-v','error','-show_streams','-show_format','-of','json',str(p)],capture_output=True,text=True,check=True);return json.loads(q.stdout)
def main():
 ap=argparse.ArgumentParser();ap.add_argument('source');ap.add_argument('mbps',type=float);a=ap.parse_args();src=Path(a.source).resolve()
 if not src.is_file() or not 0.1<=a.mbps<=200:raise ValueError('Select an existing video and a bitrate from 0.1 to 200 Mbps')
 info=probe(src);videos=[x for x in info['streams'] if x.get('codec_type')=='video'];audio=[x for x in info['streams'] if x.get('codec_type')=='audio']
 if not videos:raise ValueError('Input has no video stream')
 rate=str(round(a.mbps*1000))+'k';outdir=Path(os.environ.get('RAVIX_OUTPUT_FOLDER') or Path.home()/'Downloads');outdir.mkdir(exist_ok=True);temp=outdir/('.ravix-video-'+uuid.uuid4().hex+'.mp4');start=time.perf_counter()
 try:
  with tempfile.TemporaryDirectory(prefix='ravix-pass-') as tmp:
   passlog=str(Path(tmp)/'encode');common=['ffmpeg.exe','-hide_banner','-loglevel','error','-i',str(src),'-map','0:v:0','-c:v','libx264','-preset','medium','-b:v',rate,'-passlogfile',passlog]
   subprocess.run(common+['-pass','1','-an','-f','null',os.devnull],check=True)
   cmd=common+['-pass','2','-map','0:a?','-c:a','copy','-movflags','+faststart','-y',str(temp)]
   subprocess.run(cmd,check=True)
  out=probe(temp);v=next(x for x in out['streams'] if x['codec_type']=='video')
  if v['width']!=videos[0]['width'] or v['height']!=videos[0]['height']:raise RuntimeError('Output resolution does not match source')
  if len([x for x in out['streams'] if x['codec_type']=='audio'])!=len(audio):raise RuntimeError('Audio streams do not match')
  for i in range(1,1000000):
   dest=outdir/(src.stem+'-'+format(a.mbps,'g')+'Mbps ('+str(i)+').mp4')
   try:os.link(temp,dest);break
   except FileExistsError:continue
  print(json.dumps({'ok':True,'output':str(dest),'target_video_mbps':a.mbps,'actual_video_mbps':round(int(v.get('bit_rate',0))/1000000,3),'duration':out['format'].get('duration'),'resolution':[v['width'],v['height']],'seconds':round(time.perf_counter()-start,2)},ensure_ascii=False))
 finally:
  if temp.exists():temp.unlink()
if __name__=='__main__':
 try:main()
 except Exception as e:print(json.dumps({'ok':False,'error':str(e)}));sys.exit(1)
