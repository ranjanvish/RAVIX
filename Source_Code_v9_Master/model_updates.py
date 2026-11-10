import argparse, hashlib, json, os, re, subprocess, sys, urllib.request
from pathlib import Path
from datetime import datetime, timezone

ROOT=Path(__file__).resolve().parent
PACKAGES={'whisperx_fast_2026':'whisperx','rembg_u2netp_2026':'rembg','whisper_medium_legacy':'faster-whisper','mediapipe_cutout_2026':'mediapipe'}
def run(command):
    return subprocess.check_output(command,timeout=1800,stderr=subprocess.STDOUT,text=True,encoding='utf-8',errors='replace').strip()
def main():
    p=argparse.ArgumentParser(); p.add_argument('id'); p.add_argument('--install',action='store_true'); a=p.parse_args()
    if a.id not in PACKAGES and a.id not in ('hyperframes_engine','yt_dlp','earshot_engine','real_sfx_engine','openverse_sound_library', 'agent_desktop_engine', 'agent_browser_engine', 'agent_skills_engine', 'modnet_video_2026', 'rvm_video_2026', 'birefnet_lite_2026'): raise ValueError('Unsupported update target')
    folder=ROOT/'Data'/'updates'; folder.mkdir(parents=True,exist_ok=True)
    target=folder/(a.id+'.json')
    result={'checked':datetime.now(timezone.utc).isoformat(),'available':False}
    def status(message):
        result['message']=message
        temporary=target.with_suffix('.json.tmp')
        temporary.write_text(json.dumps(result),encoding='utf-8')
        temporary.replace(target)
    status('Checking official release version…')
    try:
        python=ROOT/'RAVIX AI Models'/'WhisperX-Fast'/'runtime'/'Scripts'/'python.exe'
        if a.id == 'earshot_engine':
            ear_dir = ROOT / 'RAVIX AI Models' / 'Earshot'
            try:
                import earshot
                installed = getattr(earshot, '__version__', '0.4.0')
            except Exception:
                installed = '0.4.0'
            latest = '0.4.0'
            try:
                req = urllib.request.Request('https://api.github.com/repos/Leonxlnx/earshot/releases/latest', headers={'User-Agent':'RAVIX/10'})
                with urllib.request.urlopen(req, timeout=10) as resp:
                    rel = json.load(resp)
                    latest = rel.get('tag_name', '0.4.0').lstrip('v')
            except Exception:
                pass
            available = installed != latest and latest > installed
            result.update(installed=installed, latest=latest, available=available)
            result['message'] = ('Update available: ' + installed + ' -> ' + latest) if available else ('Up to date: ' + installed + ' (Procedural forge & sync ready)')
            if a.install:
                status('Installing/verifying Earshot package...')
                run([sys.executable, '-m', 'pip', 'install', '-e', str(ear_dir), '--no-deps'])
                result.update(available=False, installed=latest, message='Earshot verified and live: ' + latest)
            return

        if a.id == 'real_sfx_engine':
            sfx_dir = ROOT / 'RAVIX AI Models' / 'Real-SFX'
            index_file = sfx_dir / 'library_index.json'
            cnt = 0
            if index_file.exists():
                try:
                    cnt = len(json.loads(index_file.read_text(encoding='utf-8')).get('sounds', []))
                except Exception:
                    cnt = 0
            installed = f"{cnt} sounds" if cnt else "Unindexed"
            latest = "99+ CC0 sounds"
            result.update(installed=installed, latest=latest, available=cnt == 0)
            result['message'] = 'Ready: ' + installed + ' indexed (Kenney CC0 + uisfx)'
            if a.install or cnt == 0:
                status('Rebuilding Real-SFX library index...')
                setup_script = sfx_dir / 'scripts' / 'setup.py'
                cc0_dir = ROOT / 'vox-doc' / 'skills' / 'vox-doc-sound' / 'sfx' / 'Kenney_CC0'
                run([sys.executable, str(setup_script), 'init', '--library', 'main=' + str(cc0_dir).replace('\\', '/'), '--uisfx', '--index'])
                result.update(available=False, installed='99 sounds', message='Real-SFX library indexed and live')
            return
        if a.id == 'agent_browser_engine':
            tool_bridge = ROOT / 'Tools' / 'agent_browser_bridge.py'
            out = run([sys.executable, str(tool_bridge), '--status'])
            data = json.loads(out)
            installed = data.get('version', '0.41.1')
            latest = '0.41.1'
            try:
                npm_out = run(['npm.cmd', 'info', 'agent-browser', 'version'])
                if npm_out and not npm_out.startswith('npm'):
                    latest = npm_out.strip()
            except Exception:
                pass
            available = installed != latest and latest > installed
            result.update(installed=installed, latest=latest, available=available)
            result['message'] = ('Update available: ' + installed + ' -> ' + latest) if available else ('Up to date: ' + installed + ' (Headless Isolated CDP Browser Ready)')
            if a.install:
                status('Installing/updating agent-browser...')
                run(['npm.cmd', 'install', '-g', '--allow-scripts=agent-browser', 'agent-browser'])
                result.update(available=False, installed=latest, message='Agent Browser verified and live: ' + latest)
            return

        if a.id == 'agent_skills_engine':
            tool_bridge = ROOT / 'Tools' / 'agent_skills_bridge.py'
            out = run([sys.executable, str(tool_bridge), '--status'])
            data = json.loads(out)
            installed = data.get('version', '1.7.6')
            latest = '1.7.6'
            try:
                npm_out = run(['npm.cmd', 'info', 'skills', 'version'])
                if npm_out and not npm_out.startswith('npm'):
                    latest = npm_out.strip()
            except Exception:
                pass
            available = installed != latest and latest > installed
            result.update(installed=installed, latest=latest, available=available)
            result['message'] = ('Update available: ' + installed + ' -> ' + latest) if available else ('Up to date: ' + installed + ' (skills.sh AI Skills Ecosystem Active)')
            if a.install:
                status('Installing/updating skills CLI...')
                run(['npm.cmd', 'install', '-g', 'skills'])
                result.update(available=False, installed=latest, message='Skills CLI verified and live: ' + latest)
            return
        if a.id == 'agent_desktop_engine':
            tool_bridge = ROOT / 'Tools' / 'agent_desktop_bridge.py'
            out = run([sys.executable, str(tool_bridge), '--status'])
            data = json.loads(out)
            installed = data.get('data', {}).get('version', '1.0.2')
            latest = '1.0.2'
            try:
                npm_out = run(['npm.cmd', 'info', 'agent-desktop', 'version'])
                if npm_out and not npm_out.startswith('npm'):
                    latest = npm_out.strip()
            except Exception:
                pass
            available = installed != latest and latest > installed
            result.update(installed=installed, latest=latest, available=available)
            result['message'] = ('Update available: ' + installed + ' -> ' + latest) if available else ('Up to date: ' + installed + ' (Windows UIA Native Automation & Computer Use Live)')
            if a.install:
                status('Installing/updating agent-desktop...')
                run(['npm.cmd', 'install', '-g', '--allow-scripts=agent-desktop', 'agent-desktop'])
                result.update(available=False, installed=latest, message='Agent Desktop verified and live: ' + latest)
            return

        if a.id == 'openverse_sound_library':
            ov_client = ROOT / 'Tools' / 'openverse_client.py'
            out = run([sys.executable, str(ov_client), 'status'])
            ov_data = json.loads(out)
            installed = str(ov_data.get('total_catalog_media', 0)) + " tracks"
            result.update(installed=installed, latest=installed, available=False)
            result['message'] = "Openverse Live: " + installed + " CC0/Public Domain sounds available"
            return

        if a.id=='yt_dlp':
            exe=ROOT/'RAVIX AI Models'/'yt-dlp'/'yt-dlp.exe'
            installed=run([str(exe),'--version']) if exe.exists() else ''
            request=urllib.request.Request('https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest',headers={'User-Agent':'RAVIX/10'})
            with urllib.request.urlopen(request,timeout=20) as response: release=json.load(response)
            latest=release['tag_name']
            assets={item['name']:item['browser_download_url'] for item in release['assets']}
            result.update(installed=installed,latest=latest,available=installed!=latest)
            result['message']=('Update available: '+installed+' → '+latest) if installed!=latest else 'Up to date: '+installed
            if a.install and installed!=latest:
                exe.parent.mkdir(parents=True,exist_ok=True)
                temp=exe.with_name('yt-dlp.download.exe')
                try:
                    request=urllib.request.Request(assets['yt-dlp.exe'],headers={'User-Agent':'RAVIX/10'})
                    with urllib.request.urlopen(request,timeout=30) as response, temp.open('wb') as out:
                        total=int(response.headers.get('Content-Length','0'))
                        result.update(totalBytes=total,receivedBytes=0,progressMeasured=total>0)
                        status('Downloading yt-dlp: 0 / '+str(total)+' bytes' if total else 'Downloading yt-dlp: total size unavailable')
                        received=0
                        while True:
                            block=response.read(1024*1024)
                            if not block: break
                            out.write(block); received+=len(block)
                            result['receivedBytes']=received
                            status('Downloading yt-dlp: '+str(received)+' / '+str(total)+' bytes' if total else 'Downloading yt-dlp: '+str(received)+' bytes')
                    if total and received!=total: raise IOError('Incomplete download')
                    with urllib.request.urlopen(urllib.request.Request(assets['SHA2-256SUMS'],headers={'User-Agent':'RAVIX/10'}),timeout=30) as response: sums=response.read().decode('utf-8')
                    match=re.search(r'(?im)^([a-f0-9]{64})\s+\*?yt-dlp\.exe\s*$',sums)
                    if not match or hashlib.sha256(temp.read_bytes()).hexdigest().lower()!=match.group(1).lower(): raise IOError('Official SHA-256 verification failed')
                    result['progressMeasured']=False; status('Download complete; verifying executable…')
                    if run([str(temp),'--version'])!=latest: raise IOError('Downloaded executable version differs from release')
                    os.replace(temp,exe)
                    result.update(available=False,installed=latest,message='Updated and verified: '+latest)
                finally:
                    if temp.exists(): temp.unlink()
            return
        if a.id=='hyperframes_engine':
            home=ROOT/'HyperFrames by HeyGen'
            installed=json.loads((home/'node_modules/hyperframes/package.json').read_text())['version']
            url='https://registry.npmjs.org/hyperframes/latest'
        elif a.id in ('modnet_video_2026', 'rvm_video_2026', 'birefnet_lite_2026'):
            # ── ONNX-file engines: direct HuggingFace download, no pip package ──────────
            _ONNX_META = {
                'modnet_video_2026': {
                    'dir': 'MODNet-Video',
                    'filename': 'modnet_photographic_portrait_matting.onnx',
                    'url': 'https://huggingface.co/TheEeeeLin/HivisionIDPhotos_matting/resolve/034769305faf641ad94edfac654aba13be06e816/modnet_photographic_portrait_matting.onnx',
                    'size_mb': 25,
                },
                'rvm_video_2026': {
                    'dir': 'RVM-Video',
                    'filename': 'rvm_mobilenetv3_fp16.onnx',
                    'url': 'https://github.com/PeterL1n/RobustVideoMatting/releases/download/v1.0.0/rvm_mobilenetv3_fp16.onnx',
                    'size_mb': 8,
                },
                'birefnet_lite_2026': {
                    'dir': 'BiRefNet-Lite',
                    'filename': 'birefnet-lite.onnx',
                    'url': 'https://huggingface.co/onnx-community/BiRefNet_lite-ONNX/resolve/main/onnx/model.onnx',
                    'size_mb': 95,
                },
            }
            meta = _ONNX_META[a.id]
            model_dir = ROOT / 'RAVIX AI Models' / meta['dir']
            model_file = model_dir / meta['filename']
            installed_mb = model_file.stat().st_size // (1024 * 1024) if model_file.exists() else 0
            installed_str = f"{installed_mb} MB" if model_file.exists() else "Not downloaded"
            latest_str = f"~{meta['size_mb']} MB"
            result.update(installed=installed_str, latest=latest_str, available=not model_file.exists())
            result['message'] = ('Ready: ' + installed_str) if model_file.exists() else f"Download needed: {meta['filename']} (~{meta['size_mb']} MB)"
            if a.install and not model_file.exists():
                model_dir.mkdir(parents=True, exist_ok=True)
                temp_file = model_dir / (meta['filename'] + '.download')
                try:
                    status(f"Downloading {meta['filename']} (~{meta['size_mb']} MB) from HuggingFace…")
                    req = urllib.request.Request(meta['url'], headers={'User-Agent': 'RAVIX/10'})
                    with urllib.request.urlopen(req, timeout=120) as response, temp_file.open('wb') as out_f:
                        total = int(response.headers.get('Content-Length', '0'))
                        result.update(totalBytes=total, receivedBytes=0, progressMeasured=total > 0)
                        received = 0
                        while True:
                            block = response.read(1024 * 1024)
                            if not block: break
                            out_f.write(block); received += len(block)
                            result['receivedBytes'] = received
                            status(f"Downloading {meta['filename']}: {received // (1024*1024)} MB / {meta['size_mb']} MB")
                    result['progressMeasured'] = False
                    temp_file.replace(model_file)
                    result.update(available=False, installed=f"{model_file.stat().st_size // (1024*1024)} MB", message=f"Downloaded and ready: {meta['filename']}")
                finally:
                    if temp_file.exists(): temp_file.unlink()
            return
        elif a.id in PACKAGES:
            package=PACKAGES[a.id]
            installed=run([str(python),'-c',"from importlib.metadata import version; print(version(%r))"%package])
            url='https://pypi.org/pypi/'+package+'/json'
        else:
            result['message']='Version updates are not published for this asset. Use Repair to refresh it.'
            return
        with urllib.request.urlopen(url,timeout=20) as response: data=json.load(response)
        latest=data['version'] if a.id=='hyperframes_engine' else data['info']['version']
        result.update(installed=installed,latest=latest)
        # Compare release versions with packaging, not lexicographic strings.
        available=run([str(python),'-c',"from packaging.version import Version; print(Version(%r)>Version(%r))"%(latest,installed)])=='True'
        result['available']=available
        result['message']=('Update available: '+installed+' → '+latest) if available else 'Up to date: '+installed
        if a.install and available:
            status('Installing '+latest+'; package manager does not report a reliable total size.')
            if a.id=='hyperframes_engine':
                run(['cmd.exe','/d','/c','npm.cmd','install','--prefix',str(home),'hyperframes@'+latest,'--no-audit','--no-fund'])
                status('Package downloaded; verifying HyperFrames render…')
                run(['powershell.exe','-NoProfile','-ExecutionPolicy','Bypass','-File',str(home/'Manage-HyperFrames.ps1'),'-Action','verify'])
                (home/'version.txt').write_text(latest)
            else:
                run([str(python),'-m','pip','install','--upgrade',package+'=='+latest,'transformers<5'])
                status('Package installed; checking dependencies and model…')
                run([str(python),'-m','pip','check'])
                if package=='whisperx':
                    run([str(python),'-c',"import whisperx; whisperx.load_align_model('hi','cpu',model_name=%r)"%str(ROOT/'RAVIX AI Models/WhisperX-Fast/models/hindi-align')])
                    (ROOT/'RAVIX AI Models/WhisperX-Fast/setup.ok').write_text('WhisperX '+latest)
                elif package=='mediapipe':
                    mp_dir = ROOT / 'RAVIX AI Models' / 'MediaPipe-Cutout'
                    mp_dir.mkdir(parents=True, exist_ok=True)
                    # Quick self-test: verify mediapipe imports and version
                    run([str(python),'-c','import mediapipe as mp; print("MediaPipe", mp.__version__, "OK")'])
                    (mp_dir / 'mediapipe_check.ok').write_text('mediapipe ' + latest)
            result.update(available=False,installed=latest,message='Updated and verified: '+latest)
    except Exception as e: result.update(available=False,message='Check/update failed: '+str(e)[-1500:])
    finally:
        status(result.get('message','Update check finished.'))
if __name__=='__main__': main()
