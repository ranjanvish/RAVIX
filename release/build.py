"""Build the Windows release from this checkout, without an existing RAVIX install.
Requires Python 3.10+, Git, Windows PowerShell and the Windows .NET Framework compiler.
"""
from pathlib import Path
import hashlib, json, shutil, subprocess, zipfile

ROOT = Path(__file__).resolve().parents[1]
CORE = ROOT / 'Source_Code_v9_Master'
VERSION = (CORE / 'hub-version.txt').read_text().strip()
OUT = ROOT / 'dist' / VERSION

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def zip_files(path, files):
    with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for name, src in sorted(files):
            info = zipfile.ZipInfo(name.replace('\\', '/'), (2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, src.read_bytes())

def main():
    if OUT.exists():
        raise SystemExit(f'Output exists; use a fresh checkout or move the previous output: {OUT}')
    OUT.mkdir(parents=True)
    files = [p for p in subprocess.check_output(['git', '-C', str(ROOT), 'ls-files', '-z']).decode().split('\0') if p and (ROOT/p).is_file()]
    # Resource is rebuilt from tracked sources, never from a developer's installation.
    video = CORE/'engine_src'/'video-tools.zip'
    zip_files(video, [(p.split('/VideoTools/',1)[1], ROOT/p) for p in files if '/VideoTools/' in p])
    exe = OUT/'RAVIX.exe'
    subprocess.run(['powershell.exe','-NoProfile','-ExecutionPolicy','Bypass','-File',str(CORE/'FastBuild.ps1'),'-SourceRoot',str(CORE),'-ChromeSource',str(ROOT/'Chrome_Extension'),'-InstallRoot',str(OUT/'unused-install'),'-Version',VERSION,'-AllowSameVersion','-CompileOnly','-BuildOutput',str(exe)],check=True)
    package = OUT/'package'; app = package/'app'; app.mkdir(parents=True)
    excluded = ('Data/', 'engine_src/', 'webview2/')
    for rel in files:
        target = None
        if rel.startswith('Source_Code_v9_Master/'):
            name=rel.split('/',1)[1]
            if name.startswith(excluded) or '.bak' in name or name.endswith('.tsbuildinfo'): continue
            target=app/name
        elif rel.startswith('Chrome_Extension/') and '.bak' not in rel:
            target=app/'extension'/rel.split('/',1)[1]
        elif rel.startswith('CEP_Extension_v9/'):
            target=app/'cep_panel'/rel.split('/',1)[1]
        if target:
            target.parent.mkdir(parents=True,exist_ok=True); shutil.copy2(ROOT/rel,target)
    for name in ('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll'):
        shutil.copy2(CORE/'webview2'/name,app/name)
    shutil.copy2(exe,app/'RAVIX.exe')
    # Stable stdio executable uses the same reviewed source and embedded resources.
    shutil.copy2(exe,app/'RAVIX.McpHost.exe')
    shutil.copy2(ROOT/'release'/'GETTING_STARTED.txt',app/'GETTING_STARTED.txt')
    shutil.copy2(ROOT/'release'/'Install.ps1',package/'Install.ps1')
    (app/'hub-build-stamp.txt').write_text('2026-12-02 release build\n')
    (app/'version.json').write_text(json.dumps({'version':VERSION,'source_commit':subprocess.check_output(['git','-C',str(ROOT),'rev-parse','HEAD']).decode().strip()},indent=2))
    manifest={'version':VERSION,'files':[{'path':p.relative_to(app).as_posix(),'sha256':sha(p),'bytes':p.stat().st_size} for p in sorted(app.rglob('*')) if p.is_file()]}
    (package/'payload-manifest.json').write_text(json.dumps(manifest,indent=2))
    payload=OUT/'payload.zip'
    zip_files(payload,[(p.relative_to(package).as_posix(),p) for p in package.rglob('*') if p.is_file()])
    installer=OUT/f'RAVIX-Setup-v{VERSION}.exe'
    subprocess.run([r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe','/nologo','/target:winexe','/optimize+','/reference:System.Windows.Forms.dll','/reference:System.IO.Compression.dll',f'/win32icon:{CORE / "ravix.ico"}',f'/resource:{payload},RAVIX.Payload',f'/out:{installer}',str(ROOT/'release'/'Setup.cs')],check=True)
    (OUT/'SHA256SUMS.txt').write_text(f'{sha(installer)}  {installer.name}\n')
    print(json.dumps({'installer':str(installer),'sha256':sha(installer),'payload_files':len(manifest['files'])}))

if __name__=='__main__': main()
