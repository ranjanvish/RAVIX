"""Local RAVIX HyperFrames project/agent bridge. JSON in, JSON out."""
import hashlib,json,os,re,shutil,subprocess,sys,time,uuid
from pathlib import Path
from contextlib import contextmanager

ROOT=Path(os.environ.get('RAVIX_HF_DATA',str(Path(__file__).resolve().parent/'Data'/'hyperframes')))
ROOT.mkdir(parents=True,exist_ok=True)
def read(p,default=None):
    return json.loads(p.read_text(encoding='utf-8')) if p.exists() else default
def save(p,obj):
    p.parent.mkdir(parents=True,exist_ok=True)
    tmp=p.with_name(p.name+'.'+uuid.uuid4().hex+'.tmp');tmp.write_text(json.dumps(obj,ensure_ascii=False,indent=2),encoding='utf-8');os.replace(tmp,p)
@contextmanager
def lock(name='bridge'):
    import msvcrt
    with (ROOT/(name+'.lock')).open('a+b') as f:
        f.seek(0);f.write(b'0');f.flush();f.seek(0)
        deadline=time.time()+1800
        while True:
            try:msvcrt.locking(f.fileno(),msvcrt.LK_NBLCK,1);break
            except OSError:
                if time.time()>deadline:raise TimeoutError('Another project operation is still active')
                time.sleep(.2)
        try:yield
        finally:f.seek(0);msvcrt.locking(f.fileno(),msvcrt.LK_UNLCK,1)
def identifier(v):
    if not re.fullmatch('[a-f0-9]{32}',str(v)):raise ValueError('Invalid project or job ID')
    return str(v)
def project(pid):
    p=read(ROOT/'projects'/(identifier(pid)+'.json'))
    if not p:raise ValueError('Project not registered')
    return p
def safe(p,rel):
    root=Path(p['path']).resolve();target=(root/rel).resolve()
    if target==root or root not in target.parents:raise ValueError('Path must stay inside project')
    current=root
    for part in target.relative_to(root).parts:
        current=current/part
        if current.exists() and current.is_symlink():raise ValueError('Linked paths are not editable')
    return target
def runtime():
    c=read(ROOT/'config.json',{})
    cli=Path(c.get('cli',str(Path(__file__).resolve().parent/'HyperFrames by HeyGen/node_modules/hyperframes/bin/hyperframes.mjs')))
    node=c.get('node') or shutil.which('node')
    return node,cli
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None
def report_json(output):
    decoder=json.JSONDecoder()
    for m in re.finditer(r'\{',output):
        try:
            value,_=decoder.raw_decode(output[m.start():])
            if isinstance(value,dict) and 'ok' in value:return value
        except ValueError:pass
    raise ValueError('CLI returned no structured check report')
def execute(args,cwd,timeout=1800):
    node,cli=runtime()
    if not node or not cli.is_file():raise ValueError('Configure an installed HyperFrames CLI first')
    r=subprocess.run([node,str(cli),*args],cwd=cwd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,encoding='utf-8',errors='replace',timeout=timeout,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    if r.returncode:raise ValueError(r.stdout[-16000:])
    return r.stdout
def mutate(q):
    a=q['action'];d=q.get('data',{})
    if a=='save_library':
        value=d.get('brands',[])
        if not isinstance(value,list) or len(json.dumps(value))>100000:raise ValueError('Invalid brand library')
        save(ROOT/'brand-library.json',value);return {'brands':value}
    if a=='catalog':
        query=str(d.get('query','captions'))[:160]
        category=str(d.get('category','')).lower()
        if category in ('inspirations','captions'):
            pack=Path.home()/'Documents'/'Codex'/'2026-10-28'/'c'/'outputs'/'HyperFrames-data-pack'
            if category=='inspirations':
                manifest=json.loads((pack/'inspirations'/'manifests'/'moments-v5-manifest.json').read_text(encoding='utf-8'))
                media='https://static.heygen.ai/hyperframes-oss/desktop/moments/v5/'
                items=[{'id':x['id'],'title':x.get('name',x['id']),'description':x.get('why',''),'path':str(pack/'inspirations'/'v5'/'bundles'/(x['id']+'.bundle.tar.gz')),'poster':media+x['still'],'clip':media+x['clip'],'author':x.get('x_author_name') or x.get('author_handle',''),'views':x.get('x_views',0),'duration':x.get('duration_s',0),'type':'HyperFrames inspiration'} for x in manifest]
            else:
                index=json.loads((pack/'captions'/'caption-index.json').read_text(encoding='utf-8'))
                items=[{'id':x['id'],'title':x.get('title',x['id']),'description':x.get('source','Caption style'),'path':str(pack/x['file']),'type':'Caption style'} for x in index]
            items=[x for x in items if Path(x['path']).is_file() and (not query or query.casefold() in (x['id']+' '+x['title']+' '+x['description']).casefold())]
            return {'output':json.dumps({'items':items},ensure_ascii=False),'count':len(items)}
        output=execute(['catalog','--query',query,'--json'],str(ROOT),60)
        return {'output':output}
    if a=='catalog_preview':
        category=str(d.get('category','')).lower();identity=str(d.get('id',''))
        if category!='captions' or not identity.startswith('caption-'):raise ValueError('Unknown caption preview')
        pack=Path.home()/'Documents'/'Codex'/'2026-10-28'/'c'/'outputs'/'HyperFrames-data-pack'
        index=json.loads((pack/'captions'/'caption-index.json').read_text(encoding='utf-8'))
        item=next((x for x in index if x['id']==identity),None)
        if not item:raise ValueError('Caption not found')
        path=(pack/item['file']).resolve()
        if not path.is_relative_to(pack.resolve()) or not path.is_file():raise ValueError('Caption file missing')
        raw=path.read_text(encoding='utf-8')
        html=json.loads(raw)['html'] if path.suffix.lower()=='.json' else raw
        # Chromium srcdoc can decode this template's non-ASCII JS regex as
        # Latin-1, making the character ranges invalid before boot runs.
        html=re.sub(r'A-Za-z[^\]]+',lambda m:''.join(('\\u%04X'%ord(c)) if ord(c)>127 else c for c in m.group()),html,count=1)
        # Standalone caption templates build a paused timeline at time zero. Seek
        # past the entrance animation so the catalog preview shows a real frame.
        seek='<script>(function(){let n=0;const timer=setInterval(function(){const tl=Object.values(window.__timelines||{})[0];if(tl){tl.render(1.2,true,true);clearInterval(timer);}if(++n>100)clearInterval(timer);},100);})();</script>'
        html=html.replace('</body>',seek+'</body>')
        return {'id':identity,'title':item.get('title',identity),'html':html}
    if a=='configure':
        cli=Path(d['cli']).resolve();node=Path(d.get('node') or shutil.which('node') or '')
        if not cli.is_file() or cli.name!='hyperframes.mjs' or not node.is_file():raise ValueError('Expected installed hyperframes.mjs and node executable')
        save(ROOT/'config.json',{'cli':str(cli),'node':str(node)});return {'configured':True}
    if a in ('create','register'):
        if a=='create' and not d.get('path'):
            path=(ROOT/'user-projects'/uuid.uuid4().hex).resolve()
        else:
            path=Path(d['path']).resolve()
        if a=='create':
            if path.exists():raise ValueError('New project folder must not exist')
            path.parent.mkdir(parents=True,exist_ok=True);execute(['init',str(path)],str(path.parent),120)
        if not (path/'index.html').is_file():raise ValueError('Project needs index.html')
        for file in (ROOT/'projects').glob('*.json') if (ROOT/'projects').exists() else []:
            existing=read(file)
            if Path(existing['path']).resolve()==path:
                if d.get('name'):existing['name']=d['name'];save(file,existing)
                return existing
        p={'id':uuid.uuid4().hex,'name':d.get('name') or path.name,'path':str(path),'created_at':time.time(),'workflow_run_id':d.get('workflow_run_id')}
        save(ROOT/'projects'/(p['id']+'.json'),p);return p
    p=project(q['project_id']);folder=Path(p['path'])
    if a=='metadata':
        for key in ('name','folder','archived','brief','brand','brand_profile','skills','formats','storyboard','materials'):
            if key in d:p[key]=d[key]
        p['updated_at']=time.time();save(ROOT/'projects'/(p['id']+'.json'),p)
        return p
    if a=='write_file':
        target=safe(p,d['path'])
        if target.suffix.lower() not in ('.html','.css','.js','.json','.md','.svg'):raise ValueError('Only editable project source files are supported')
        if 'expected_sha256' not in d or digest(target)!=d['expected_sha256']:raise ValueError('File changed; read_file again before editing')
        content=d['content']
        if len(content.encode())>4_000_000:raise ValueError('Source file too large')
        target.parent.mkdir(parents=True,exist_ok=True);temp=target.with_name(target.name+'.tmp');temp.write_text(content,encoding='utf-8');os.replace(temp,target)
        return {'path':str(target),'sha256':digest(target)}
    if a=='import_asset':
        source=Path(d['source']).resolve();target=safe(p,'assets/'+d['name'])
        allowed={'.png','.jpg','.jpeg','.webp','.svg','.mp4','.mov','.webm','.wav','.mp3','.m4a','.ogg','.ttf','.woff','.woff2'}
        if source.suffix.lower() not in allowed or not source.is_file():raise ValueError('Unsupported media/font asset')
        if target.exists():raise ValueError('Asset already exists; use a unique name')
        target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target);return {'path':str(target),'sha256':digest(target)}
    if a=='preview' and p.get('preview_url'):
        from urllib.request import urlopen
        from urllib.parse import urlparse
        cached=p['preview_url']
        if urlparse(cached).hostname in ('localhost','127.0.0.1'):
            try:
                with urlopen(cached,timeout=2) as response:
                    if response.status==200:return {'preview_url':cached,'reused':True}
            except Exception:pass
    commands={'check':['check',str(folder),'--json'],'timeline':['timeline',str(folder),'--json'],'snapshot':['snapshot',str(folder),'--review'],'preview':['preview',str(folder),'--background','--no-open'],'stop_preview':['preview',str(folder),'--stop'],'render':['render',str(folder),'-o',str(folder/'renders'/('ravix-'+q['_job_id']+'.mp4'))],'history':['history',str(folder)],'desktop_open':['open',str(folder),'--json']}
    if a not in commands:raise ValueError('Unknown action')
    if a=='desktop_open' and not (Path(os.environ.get('LOCALAPPDATA',''))/'Programs'/'HyperFrames'/'HyperFrames.exe').is_file():raise ValueError('HyperFrames desktop app is not installed')
    if a=='render':
        check=report_json(execute(['check',str(folder),'--json'],str(folder)))
        if check.get('ok') is not True:raise ValueError('Fix video check errors before rendering')
    output=execute(commands[a],str(folder))
    result={'output':output[-40000:]}
    if a in ('check','timeline'):
        try:result['report']=report_json(output)
        except ValueError:pass
        if a=='check' and result.get('report',{}).get('ok') is False:raise ValueError(output[-30000:])
    if a=='preview':
        urls=re.findall(r'http://(?:localhost|127\.0\.0\.1):\d+[^\s\x1b]*',output)
        if not urls:raise ValueError('Preview started but URL missing; inspect operation output')
        p['preview_url']=urls[0];result['preview_url']=urls[0]
    if a=='stop_preview':p.pop('preview_url',None)
    if a=='render':
        file=folder/'renders'/('ravix-'+q['_job_id']+'.mp4')
        if not file.is_file() or file.stat().st_size==0:raise ValueError('Render produced no video')
        p['render_path']=str(file);p['review_status']='awaiting_visual_audio_review';result['render_path']=str(file)
    p['last_action']=a;p['updated_at']=time.time();save(ROOT/'projects'/(p['id']+'.json'),p)
    return result
def handle(q):
    a=q.get('action','guide')
    if a=='library':return {'brands':read(ROOT/'brand-library.json',[])}
    if a=='guide':return {'actions':['status','configure','list','create','register','files','read_file','write_file','import_asset','timeline','history','check','snapshot','preview','stop_preview','render','desktop_open','job'],'contract':'Mutations require request_id. Same request_id + identical payload returns same job. Poll job_id; do not resubmit uncertain operations. project_id selects registered project. desktop_open launches the original installed HyperFrames desktop app on this project. configure data={cli:absolute hyperframes.mjs,node:absolute node.exe}; register/create data={path,name,workflow_run_id?}. read_file data={path}; write_file data={path,content,expected_sha256} where expected_sha256 comes from read_file, or null for a new file. import_asset data={source:absolute,name:relative destination under assets}. No arbitrary shell commands. Before render inspect check, snapshot and narration; rendering is not review approval. Existing Flow generates media; this engine composes it. Keep editable source; Premiere baked motion must be disclosed.'}
    if a=='status':
        node,cli=runtime();return {'ready':bool(node and cli.is_file()),'node':node,'cli':str(cli)}
    if a=='list':return {'projects':[read(p) for p in sorted((ROOT/'projects').glob('*.json'))] if (ROOT/'projects').exists() else []}
    if a=='job':
        j=read(ROOT/'jobs'/(identifier(q['job_id'])+'.json'))
        if not j:raise ValueError('Unknown job')
        if j['status'] in ('queued','running') and time.time()-j['updated_at']>3600:j['status']='interrupted';j['message']='Inspect output before retrying'
        return j
    if a in ('files','read_file'):
        p=project(q['project_id']);d=q.get('data',{})
        if a=='files':return {'project':p,'files':[str(f.relative_to(p['path'])) for f in Path(p['path']).rglob('*') if f.is_file() and not any(x in f.parts for x in ('node_modules','.git','.hyperframes'))][:2000]}
        f=safe(p,d['path'])
        if f.suffix.lower() not in ('.html','.css','.js','.json','.md','.svg'):raise ValueError('Not a source text file')
        if f.exists() and f.stat().st_size>4_000_000:raise ValueError('File too large')
        return {'path':d['path'],'content':f.read_text(encoding='utf-8') if f.exists() else None,'sha256':digest(f)}
    if a not in ('save_library','catalog','catalog_preview','metadata','configure','create','register','write_file','import_asset','timeline','history','check','snapshot','preview','stop_preview','render','desktop_open'):raise ValueError('Unknown action')
    rid=q.get('request_id','')
    if not re.fullmatch('[A-Za-z0-9_-]{8,160}',rid):raise ValueError('Unique request_id required')
    key=hashlib.sha256(rid.encode()).hexdigest();payload=hashlib.sha256(json.dumps(q,sort_keys=True).encode()).hexdigest()
    with lock():
        receipt=ROOT/'receipts'/(key+'.json');old=read(receipt)
        if old:
            if old['payload_hash']!=payload:raise ValueError('Request ID reused with different payload')
            return {'job_id':old['job_id'],'status':'existing'}
        jid=uuid.uuid4().hex;q['_job_id']=jid
        save(ROOT/'requests'/(jid+'.json'),q);save(ROOT/'jobs'/(jid+'.json'),{'job_id':jid,'status':'queued','action':a,'updated_at':time.time()});save(receipt,{'job_id':jid,'payload_hash':payload})
        try:
            with (ROOT/'jobs'/(jid+'.log')).open('wb') as log:subprocess.Popen([sys.executable,'-X','utf8',__file__,'--worker',jid],stdin=subprocess.DEVNULL,stdout=log,stderr=log,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        except Exception as e:save(ROOT/'jobs'/(jid+'.json'),{'job_id':jid,'status':'failed','error':str(e),'updated_at':time.time()});raise
    return {'job_id':jid,'status':'queued'}
def main():
    if sys.argv[1]=='--worker':
        jid=identifier(sys.argv[2]);q=read(ROOT/'requests'/(jid+'.json'));j={'job_id':jid,'status':'running','action':q['action'],'updated_at':time.time()};save(ROOT/'jobs'/(jid+'.json'),j)
        try:
            with lock('operation-'+q.get('project_id','registry')):j['result']=mutate(q)
            j['status']='completed'
        except Exception as e:j.update(status='failed',error=str(e))
        j['updated_at']=time.time();save(ROOT/'jobs'/(jid+'.json'),j)
    else:
        try:print(json.dumps({'ok':True,'result':handle(read(Path(sys.argv[1])))},ensure_ascii=False))
        except Exception as e:print(json.dumps({'ok':False,'error':str(e)},ensure_ascii=False))
if __name__=='__main__':main()
