"""RAVIX private Tesseract adapter. Standard-library only; media metadata uses FFprobe."""
import argparse, hashlib, json, math, os, shutil, subprocess, sys
from fractions import Fraction
from pathlib import Path
import timed_labels

def read(p):
    return json.loads(Path(p).read_text(encoding='utf-8-sig'))

def write(p, value):
    Path(p).write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding='utf-8')

def run(argv):
    result = subprocess.run([str(x) for x in argv], capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=1800)
    if result.returncode:
        raise RuntimeError(result.stderr[-8000:] or result.stdout[-8000:])
    try: return json.loads(result.stdout)
    except ValueError: return result.stdout

def number(value):
    n=float(value)
    if not math.isfinite(n): raise ValueError('Non-finite number')
    return n

def probe(path):
    return run(['ffprobe','-v','error','-show_streams','-show_format','-of','json',path])

def validate(m):
    w,h=int(m.get('width',1080)),int(m.get('height',1920))
    if (w,h) not in [(1080,1920),(1920,1080),(1080,1080),(1080,1350),(810,1080),(1350,1080)]:
        raise ValueError('Unsupported canvas for this adapter')
    fps=int(m.get('fps',30))
    if fps!=number(m.get('fps',30)): raise ValueError('fps must be an integer')
    if m.get('resolution','1080p') not in ['720p','1080p','4k']: raise ValueError('Unsupported resolution')
    if fps<1 or fps>120: raise ValueError('fps must be 1..120')
    end=0
    scenes=m.get('scenes',[])
    if not scenes or len(scenes)>100: raise ValueError('Supply 1..100 scenes')
    for scene in scenes:
        p=Path(scene['file'])
        if not p.is_absolute() or not p.is_file(): raise ValueError('Missing absolute scene file: '+str(p))
        if int(scene['startFrame'])!=end: raise ValueError('Scene gap/overlap; startFrame must follow previous endFrame')
        if int(scene['startFrame'])!=number(scene['startFrame']) or int(scene['endFrame'])!=number(scene['endFrame']): raise ValueError('Scene frames must be integers')
        end=int(scene['endFrame'])
        if end<=int(scene['startFrame']): raise ValueError('Scene must have positive length')
        if p.suffix.lower() not in ['.png','.jpg','.jpeg','.webp','.mp4','.mov','.m4v']: raise ValueError('Unsupported media suffix')
        if scene.get('effects'): raise ValueError('Manifest effects are not silently approximated. Use native project actions after building.')
    for audio in m.get('audio',[]):
        if not Path(audio['file']).is_absolute() or not Path(audio['file']).is_file(): raise ValueError('Missing absolute audio file')
        if number(audio.get('start',0))<0 or number(audio.get('gain',1))<0: raise ValueError('Invalid audio start/gain')
    captions=m.get('captions',[])
    if captions:
        if not Path(m.get('fontFile','')).is_file(): raise ValueError('Captions require a local fontFile')
        for c in captions:
            if not c.get('text') or not (0<=number(c['start'])<number(c['end'])<=end/fps+.001): raise ValueError('Invalid caption timing/text')
    out=Path(m['outputDirectory'])
    if not out.is_absolute(): raise ValueError('outputDirectory must be absolute')
    timed_labels.validate(m,w,h,end/fps)
    return w,h,fps,end/fps

def playback(start,duration,offset=0):
    return {'type':'windowed','inputRange':{'start':start,'duration':duration},'mapping':{'type':'linear','input':{'start':0,'duration':duration},'output':{'start':0,'duration':duration}},'inputOffsetMs':offset}

def transform(x=0,y=0,ax=0,ay=0):
    return {'anchorPoint':[ax,ay],'position':[x,y],'scale':[100,100],'rotation':0,'opacity':100}

def build(m, engine):
    w,h,fps,duration=validate(m)
    out=Path(m['outputDirectory']);out.mkdir(parents=True,exist_ok=True)
    project=out/'project.tsrct'
    if project.exists(): raise ValueError('Output project exists. Revise through project actions or use a new revision directory.')
    cli=lambda *args:run([engine,*args])
    cli('project','create','--project',project)
    layers=[];actions=[];native_scenes=[]
    for idx,scene in enumerate(m['scenes'],1):
        source=Path(scene['file']);asset='scene-'+str(idx);metadata=probe(source)
        start=round(scene['startFrame']/fps*1000);length=round((scene['endFrame']-scene['startFrame'])/fps*1000)
        is_video=source.suffix.lower() in ['.mp4','.mov','.m4v']
        if is_video: imported=cli('project','import-video','--project',project,'--file',source,'--asset-id',asset)
        else: cli('project','import-asset','--project',project,'--file',source,'--asset-id',asset,'--kind','image')
        layer={'type':'Video' if is_video else 'Image','id':idx,'name':scene.get('name','Scene '+str(idx)), 'transform':transform(w/2,h/2,w/2,h/2), 'source':{'assetId':asset,'fit':scene.get('fit','cover'),'sourceRect':{'x':0,'y':0,'width':w,'height':h}}}
        if is_video:
            intrinsic=number(imported['durationMs']);offset=round(number(scene.get('sourceStart',0))*1000)
            if offset<0 or offset+length>intrinsic+1: raise ValueError('Clip too short for scene; retime explicitly before import')
            layer.update(playback=playback(start,length,offset),sourceRange={'start':offset,'duration':length},sourceIntrinsicDuration=intrinsic,volume=number(scene.get('sourceAudioGain',0)))
        else: layer['activeRange']={'start':start,'duration':length}
        layers.append(layer)
        zoom=number(scene.get('zoomEnd',1.0))
        if zoom<1 or zoom>2: raise ValueError('zoomEnd must be 1..2')
        if zoom!=1:
            if is_video: raise ValueError('Manifest zoom currently supports still images only; use native group animation for video')
            for axis in ('X','Y'):
                actions.append({'type':'setFxPropertyKeyframes','compositionId':'main','property':{'layerId':idx,'propertyType':'scale'+axis},'keyframes':[{'id':'zoom-'+str(idx)+axis+'-a','layerTime':0,'value':{'type':'float','value':100},'easing':{'type':'linear'}},{'id':'zoom-'+str(idx)+axis+'-b','layerTime':max(1,length-1),'value':{'type':'float','value':100*zoom},'easing':{'type':'linear'}}]})
        stream=next(s for s in metadata['streams'] if s['codec_type']=='video')
        fill=max(w/int(stream['width']),h/int(stream['height']))*100
        native_scenes.append({'file':str(source),'startFrame':scene['startFrame'],'endFrame':scene['endFrame'],'zoomStart':fill,'zoomEnd':fill*zoom,'saturation':100,'contrast':0})
    for idx,audio in enumerate(m.get('audio',[]),1001):
        asset='audio-'+str(idx);p=Path(audio['file']);meta=probe(p)
        intrinsic=number(meta['format']['duration'])*1000;start=round(number(audio.get('start',0))*1000);offset=round(number(audio.get('sourceStart',0))*1000)
        length=round(number(audio.get('duration',min(duration-start/1000,(intrinsic-offset)/1000)))*1000)
        if offset<0 or length<=0 or offset+length>intrinsic+2 or start+length>duration*1000+2: raise ValueError('Audio range exceeds source/project')
        cli('project','import-asset','--project',project,'--file',p,'--asset-id',asset,'--kind','audio')
        layers.append({'type':'Audio','id':idx,'name':audio.get('name','Audio '+str(idx)),'source':{'assetId':asset},'playback':playback(start,length,offset),'sourceRange':{'start':offset,'duration':length},'sourceIntrinsicDuration':intrinsic,'volume':number(audio.get('gain',1)),'captionsEnabled':False})
    docfile=out/'editable.json';cli('project','checkout','--project',project,'--output',docfile);doc=read(docfile)
    doc['dimensions']={'width':w,'height':h};doc['duration']=duration;doc['composition']['layers']=layers;write(docfile,doc)
    cli('project','commit','--project',project,'--file',docfile)
    if m.get('captions'):
        font=cli('project','import-font','--project',project,'--file',m['fontFile'])
        family=m.get('fontFamily') or font.get('fontFamily');style=m.get('fontStyle') or font.get('fontStyle')
        if not family: raise ValueError('Font import returned no family; inspect log')
        actions.extend(timed_labels.actions(m,w,h,family,style))
    if actions:
        actionfile=out/'actions.json';write(actionfile,actions);cli('project','apply','--project',project,'--actions',actionfile)
    preview=out/'preview.png';video=out/'final.mp4'
    cli('preview','--project',project,'--time',str(min(1,duration/2)),'--output',preview)
    cli('export','--project',project,'--resolution',m.get('resolution','1080p'),'--fps',str(fps),'--output',video)
    meta=probe(video);vs=next(s for s in meta['streams'] if s['codec_type']=='video')
    if abs(number(meta['format']['duration'])-duration)>max(.2,2/fps): raise ValueError('Final duration verification failed')
    if abs(float(Fraction(vs['avg_frame_rate']))-fps)>.001: raise ValueError('Final frame rate verification failed')
    if abs(vs['width']/vs['height']-w/h)>.005: raise ValueError('Final aspect ratio verification failed')
    if m.get('audio') and not any(s['codec_type']=='audio' for s in meta['streams']): raise ValueError('Final audio stream missing')
    write(out/'source-manifest.json',m)
    # A compatibility report is deliberately not an automatic Premiere edit.
    report={'ok':True,'project':str(project),'video':str(video),'preview':str(preview),'dimensions':[vs['width'],vs['height']],'duration':meta['format']['duration'],'premiere':{'workflow':'premiere_same_edit_timeline','requires_plan':True,'all_scenes_are_images':all(Path(s['file']).suffix.lower() not in ['.mp4','.mov','.m4v'] for s in m['scenes']),'scene_mapping':native_scenes,'limitations':['Caption styling is not reliably scripted in Premiere.','Additional audio tracks, video clips and advanced Tesseract effects require explicit bridge support.','Do not claim exact reconstruction or apply automatically.']}}
    write(out/'result.json',report);return report

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('action',choices=['plan','build']);p.add_argument('--manifest',required=True);p.add_argument('--engine',required=True);a=p.parse_args()
    try:
        m=timed_labels.prepare(read(a.manifest));dimensions=validate(m)
        print(json.dumps({'ok':True,'canvas':dimensions[:2],'fps':dimensions[2],'duration':dimensions[3],'scenes':len(m['scenes']),'output_exists':Path(m['outputDirectory'],'project.tsrct').exists()} if a.action=='plan' else build(m,a.engine),ensure_ascii=False))
    except Exception as e:
        print(json.dumps({'ok':False,'error':str(e)},ensure_ascii=False),file=sys.stderr);sys.exit(1)
