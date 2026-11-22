"""Shared project intake, reference contract and portable delivery package."""
from pathlib import Path
import hashlib,json,shutil,zipfile,xml.etree.ElementTree as ET,re,uuid,subprocess,os
ROLES={'script','scene_breakdown','voiceover','clip','image','character_reference','style_reference','music','sfx','brand','project_source','premiere_project','visual_prompt'}
VIDEO={'.mp4','.mov','.mkv','.webm','.avi','.mxf','.m4v'}
IMAGES={'.png','.jpg','.jpeg','.webp','.bmp','.gif','.tif','.tiff','.avif','.heic','.heif'}

def sha(p):
 with open(p,'rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()

def read_text(path):
 p=Path(path)
 if p.suffix.lower()=='.docx':
  with zipfile.ZipFile(p) as z:
   root=ET.fromstring(z.read('word/document.xml'))
  return '\n'.join(''.join(x.itertext()) for x in root.findall('.//{http://schemas.openxmlformats.org/wordprocessingml/2006/main}p'))
 if p.suffix.lower() not in {'.txt','.md','.json','.csv','.srt'}:raise ValueError('Use TXT, DOCX, Markdown or JSON for text inputs')
 return p.read_text(encoding='utf-8-sig')

def scenes(text):
 if text.lstrip().startswith('['):return json.loads(text)
 result=[]
 for line in text.splitlines():
  if not line.strip():continue
  if line.strip().lower() in ('scene breakdown:','scene breakdown'):continue
  match=re.match(r'^\s*Scene\s+(\d+)\s*:\s*(.+)$',line,re.I)
  if match:
   result.append({'id':match[1],'text':match[2].strip(),'visual':''});continue
  parts=line.split('|',2)
  if len(parts)<2:raise ValueError('Scene breakdown: use number | exact spoken words | visual description, or a JSON array')
  result.append({'id':parts[0].strip(),'text':parts[1].strip(),'visual':parts[2].strip() if len(parts)>2 else ''})
 return result

def validate_references(records):
 refs=[x for x in records if x.get('role')=='style_reference']
 unique={str(Path(x['path']).resolve()).casefold() for x in refs}
 if len(unique)>10:raise ValueError('Maximum 10 reference images/videos combined')
 if any(Path(x['path']).suffix.lower() not in VIDEO|{'.png','.jpg','.jpeg','.webp','.bmp'} for x in refs):raise ValueError('Style references must be image or video files')

def intake(req,folder):
 q=dict(req); data=q.get('data') or {}; opts=data.get('project',{})
 records=list(data.get('materials',[])); mode=opts.get('storage','link')
 if mode not in ('link','copy'):raise ValueError('storage must be link or copy')
 for path in q.get('clips',[]):records.append({'role':'clip','path':path})
 if q.get('audio'):records.append({'role':'voiceover','path':q['audio']})
 folder=Path(folder); folder.mkdir(parents=True,exist_ok=True)
 expanded=[]
 for rec in records:
  rec=dict(rec);role=rec.get('role');p=Path(rec.get('path','')).expanduser()
  if role not in ROLES:raise ValueError('Unknown attachment role: '+str(role))
  if not p.is_absolute():raise ValueError('Attachment requires an accessible absolute file path')
  p=p.resolve(strict=True)
  if role=='premiere_project' and (not p.is_file() or p.suffix.lower()!='.prproj'):raise ValueError('Premiere project must be an existing .prproj file')
  if p.is_dir():
   if role not in ('clip','image','style_reference','character_reference','brand','project_source','music','sfx','script','voiceover'):raise ValueError('This slot requires one file')
   files=sorted(p.rglob('*') if rec.get('recursive',False) else p.iterdir())
   extensions={'clip':VIDEO,'image':IMAGES,'character_reference':IMAGES,'script':{'.txt','.md','.docx','.json','.csv','.srt'},'voiceover':{'.wav','.mp3','.m4a','.aac','.ogg','.flac','.wma','.opus','.aif','.aiff'}}
   files=[x for x in files if x.is_file() and not x.is_symlink() and (role not in extensions or x.suffix.lower() in extensions[role])]
   if not files:raise ValueError('No compatible files in '+str(p))
   expanded.extend(dict(rec,path=str(x)) for x in files)
  else:expanded.append(dict(rec,path=str(p)))
 validate_references(expanded)
 result=[];seen=set()
 for rec in expanded:
  p=Path(rec['path']);key=(rec['role'],str(p).casefold())
  if key in seen:continue
  seen.add(key);h=sha(p)
  if mode=='copy':
   dest=folder/'materials'/rec['role']/(h[:16]+'-'+p.name);dest.parent.mkdir(parents=True,exist_ok=True)
   if not dest.exists():shutil.copy2(p,dest)
   if sha(dest)!=h:raise ValueError('Source changed while copying: '+str(p))
  else:dest=p
  result.append(dict(rec,path=str(dest),original_path=str(p),sha256=h,size=p.stat().st_size))
 for role in ('voiceover','script','scene_breakdown'):
  items=[x for x in result if x['role']==role]
  if len(items)>1 and role=='voiceover':
   normalized=[]
   for i,item in enumerate(items):
    dst=folder/f'narration-part-{i:04}.wav'
    subprocess.run(['ffmpeg','-v','error','-y','-i',item['path'],'-map','0:a:0','-vn','-ar','48000','-ac','1','-c:a','pcm_s16le',str(dst)],check=True)
    normalized.append(dst)
   listing=folder/'narration-parts.txt';listing.write_text(''.join("file '"+p.name+"'\n" for p in normalized),encoding='utf-8')
   joined=folder/'combined-narration.wav'
   subprocess.run(['ffmpeg','-v','error','-y','-f','concat','-safe','0','-i',str(listing),'-c','copy',str(joined)],check=True)
   q['audio']=str(joined);continue
  if len(items)>1:raise ValueError('Use one '+role+' file; choose the intended version first')
  if items:
   p=items[0]['path']
   if role=='voiceover':q['audio']=p
   elif role=='script':
    t=read_text(p)
    if q.get('script','').strip() and q['script'].strip()!=t.strip():raise ValueError('Pasted script differs from attached script; choose one')
    q['script']=t
   else:
    parsed=scenes(read_text(p))
    if q.get('scenes') and q['scenes']!=parsed:raise ValueError('Two different scene breakdowns supplied')
    q['scenes']=parsed
 premiere_projects=[x for x in result if x['role']=='premiere_project']
 if len(premiere_projects)>1:raise ValueError('Attach one target Premiere project')
 if premiere_projects:opts=dict(opts,premiere_project=premiere_projects[0]['original_path'])
 prompts=[read_text(x['path']) for x in result if x['role']=='visual_prompt']
 opts=dict(opts,visual_prompt='\n\n'.join(filter(None,[opts.get('visual_prompt',''),*prompts])))
 q['clips']=[x['path'] for x in result if x['role']=='clip']
 output=opts.get('output_folder','')
 if not output:
  settings=Path(os.environ.get('LOCALAPPDATA',''))/'RAVIX'/'output-folder.txt'
  try:
   if settings.is_file():
    saved=settings.read_text(encoding='utf-8-sig').strip()
    if saved and Path(saved).is_absolute() and Path(saved).is_dir():output=saved
  except OSError:pass
 if output and not Path(output).is_absolute():raise ValueError('Output folder must be an absolute path')
 q['_materials']=result;q['_project']=dict(opts,storage=mode,output_folder=str(Path(output).resolve()) if output else str(folder/'deliverables'))
 return q

def validate_materials(s):
 for m in s.get('materials',[]):
  p=Path(m['path'])
  if not p.is_file():raise ValueError('Missing '+m['role']+': '+str(p))
  if sha(p)!=m['sha256']:raise ValueError('Attachment changed: '+str(p)+'; create a new project revision')

def blueprint(s,data):
 plan=data.get('blueprint')
 if not isinstance(plan,dict) or not str(plan.get('summary','')).strip():raise ValueError('Style blueprint summary required')
 refs=[x for x in s.get('materials',[]) if x['role']=='style_reference']
 inspected=plan.get('inspected_references',[])
 if refs and not all(any(x.get('path')==r['path'] and x.get('observations') for x in inspected) for r in refs):raise ValueError('Document observations for every style reference; do not claim unseen media was inspected')
 if not plan.get('tools') or not plan.get('sample_path'):raise ValueError('Blueprint needs actual tool plan and a rendered sample_path')
 sample=Path(plan['sample_path']).resolve(strict=True)
 if not sample.is_file() or sample.suffix.lower() not in {'.png','.jpg','.jpeg','.webp','.mp4','.webm'}:raise ValueError('Sample must be a PNG/JPG/WebP image or MP4/WebM video')
 s['style_blueprint']=dict(plan,sample_path=str(sample),sample_hash=sha(sample));s['stage']='style_review';s['status']='needs_review'

def srt_time(t):
 ms=round(t*1000);h,ms=divmod(ms,3600000);m,ms=divmod(ms,60000);sec,ms=divmod(ms,1000)
 return f'{h:02}:{m:02}:{sec:02},{ms:03}'

def export_package(s):
 if s['stage']!='complete':raise ValueError('Review the final preview before export')
 validate_materials(s)
 for p,h in s.get('handoff_hashes',{}).items():
  if sha(p)!=h:raise ValueError('Rendered media changed; render and review again')
 if s.get('review_output_hash') and sha(s['output'])!=s['review_output_hash']:raise ValueError('Reviewed output changed')
 root=Path(s.get('project',{}).get('output_folder') or Path(s['output']).parent/'deliverables')
 root.mkdir(parents=True,exist_ok=True)
 # Keep Premiere interchange media paths ASCII-safe; Devanagari combining
 # marks otherwise fragment folder names when sanitized character by character.
 slug_source=str(s.get('records',{}).get('delivery_slug') or s['name'])
 name=re.sub(r'[^A-Za-z0-9_-]+','-',slug_source).strip('-')[:60] or 'Video'
 version=1
 while True:
  target=root/(name if version==1 else name+' '+str(version))
  try:
   target.mkdir()
   break
  except FileExistsError:
   version+=1
 media=target/'Media';media.mkdir()
 video=target/(target.name+'.mp4');shutil.copy2(s['output'],video)
 copied=[];editability=[]
 for i,scene in enumerate(s['scenes']):
  asset=s['assets'][str(scene['id'])];src=Path(s['fitted_clips'][i]);kind='rendered scene: editable cut, position and duration; internal effects are baked'
  if asset.get('still'):kind='fitted still scene; original image is supplied in Source-materials for native reconstruction'
  dst=media/(f'Scene-{i+1:04}'+src.suffix.lower());shutil.copy2(src,dst);copied.append(dst)
  editability.append({'scene_id':scene['id'],'representation':kind,'source':asset['path'],'timeline_file':str(dst)})
 audio=media/'Narration.wav';shutil.copy2(s['handoff_audio'],audio)
 words=s.get('words',[])
 if not words:

  raise ValueError('No aligned words available for caption export; alignment must complete before export')

 (target/'Captions.srt').write_text('\n\n'.join(f"{i+1}\n{srt_time(w['start'])} --> {srt_time(w['end'])}\n{w['word']}" for i,w in enumerate(words))+'\n',encoding='utf-8')
 (target/'Words.json').write_text(json.dumps(words,ensure_ascii=False,indent=2),encoding='utf-8')
 # FCP 7 XML is an interchange option; the verified active-sequence bridge remains preferred.
 fps=s['fps'];tb=round(fps);ntsc=abs(fps-tb*1000/1001)<0.001
 if abs(fps-tb)>0.00001 and not ntsc:raise ValueError('Premiere XML requires integer or standard NTSC frame rate')
 def add(parent,tag,text=None):
  e=ET.SubElement(parent,tag)
  if text is not None:e.text=str(text)
  return e
 def rate(parent):
  r=add(parent,'rate');add(r,'timebase',tb);add(r,'ntsc','TRUE' if ntsc else 'FALSE')
 x=ET.Element('xmeml',version='5');seq=add(x,'sequence');add(seq,'name',s['name']);add(seq,'duration',s['scenes'][-1]['end_frame']);rate(seq)
 m=add(seq,'media');v=add(m,'video');fmt=add(add(v,'format'),'samplecharacteristics');rate(fmt);add(fmt,'width',s['size'][0]);add(fmt,'height',s['size'][1]);add(fmt,'pixelaspectratio','square');add(fmt,'fielddominance','none');vt=add(v,'track');at=add(add(m,'audio'),'track')
 def clip(track,path,start,end,index,audio=False):
  c=add(track,'clipitem');c.set('id','clip-'+str(index));add(c,'name',path.name);add(c,'enabled','TRUE');rate(c)
  for tag,val in [('start',start),('end',end),('in',0),('out',end-start),('duration',end-start)]:add(c,tag,val)
  f=add(c,'file');f.set('id','file-'+str(index));add(f,'name',path.name);add(f,'pathurl',path.as_uri());rate(f);add(f,'duration',end-start)
  fm=add(f,'media');stream=add(fm,'audio' if audio else 'video');sc=add(stream,'samplecharacteristics')
  if audio:add(sc,'samplerate',48000);add(sc,'depth',16);add(stream,'channelcount',1)
  else:rate(sc);add(sc,'width',s['size'][0]);add(sc,'height',s['size'][1])
  source=add(c,'sourcetrack');add(source,'mediatype','audio' if audio else 'video');add(source,'trackindex',1)
 for i,(scene,path) in enumerate(zip(s['scenes'],copied)):clip(vt,path,scene['start_frame'],scene['end_frame'],i)
 clip(at,audio,0,s['scenes'][-1]['end_frame'],'audio',True)
 for i,stem in enumerate(s.get('audio_stems',[])):
  dst=media/f'Soundtrack-{i+1:03}.wav';shutil.copy2(stem,dst)
  track=add(m.find('audio'),'track');clip(track,dst,0,s['scenes'][-1]['end_frame'],'sound-'+str(i),True)
 ET.indent(x);ET.ElementTree(x).write(target/'Premiere.xml',encoding='utf-8',xml_declaration=True)
 sources=target/'Source-materials';sources.mkdir()
 for i,asset in enumerate(s['assets'].values()):
  p=Path(asset['path']);shutil.copy2(p,sources/(f'scene-source-{i:04}-'+p.name))
 for i,rec in enumerate(s.get('materials',[])):
  if rec['role'] in ('music','sfx','brand','project_source','image','voiceover','script','scene_breakdown','character_reference','style_reference'):
   p=Path(rec['path']);shutil.copy2(p,sources/(f'{i:04}-'+p.name))
 if s.get('style_blueprint'):
  (target/'Style-blueprint.json').write_text(json.dumps(s['style_blueprint'],ensure_ascii=False,indent=2),encoding='utf-8')
 import reference_director
 reference_director.export_sources(s,target)
 (target/'Editability.json').write_text(json.dumps(editability,ensure_ascii=False,indent=2),encoding='utf-8')
 (target/'Project.json').write_text(json.dumps(s,ensure_ascii=False,indent=2),encoding='utf-8')
 (target/'README.txt').write_text('The named MP4 is the reviewed master. Premiere.xml is an optional interchange timeline with separate scene media and narration. Import Captions.srt separately for editable captions. Source-materials are supporting inputs, not automatically applied effects. Rendered scene animation remains visible but internal animation is baked. For placement into the active original sequence, ask the RAVIX agent for premiere_plan then premiere_apply. XML import compatibility and visual scale must be checked in your Premiere version.\n',encoding='utf-8')
 s['delivery']={'folder':str(target),'video':str(video),'premiere_xml':str(target/'Premiere.xml'),'captions':str(target/'Captions.srt'),'editability':str(target/'Editability.json')}
 return s['delivery']
