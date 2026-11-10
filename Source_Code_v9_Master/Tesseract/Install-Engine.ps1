$ErrorActionPreference='Stop'
# RAVIX can inherit PowerShell 7's module search path. Restore Windows modules
# for the Windows PowerShell installer and its child process.
$env:PSModulePath=(Join-Path $PSHOME 'Modules')+';'+$env:PSModulePath
$ProgressPreference='SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$archiveName='tesseract-0.4.0-windows-x86_64.zip'
$expected='a5673f2a246e72ca108e5fd852a4c5c109a24763653216e9b8e88757817fcdf6'
$downloads=Join-Path $PSScriptRoot 'downloads'
New-Item -ItemType Directory -Path $downloads -Force | Out-Null
$archive=Join-Path $downloads $archiveName
if(!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) {
    Write-Output 'Downloading official Windows engine 0.4.0 (about 113 MB)...'
    $pending=$archive+'.partial'
    Invoke-WebRequest -UseBasicParsing -Uri ('https://github.com/mirage-hq/Tesseract/releases/download/v0.4.0/'+$archiveName) -OutFile $pending -TimeoutSec 900
    if((Get-FileHash -LiteralPath $pending -Algorithm SHA256).Hash -ne $expected){throw 'Download checksum mismatch; engine was not installed.'}
    Move-Item -LiteralPath $pending -Destination $archive -Force
}
Write-Output 'Archive SHA-256 verified. Installing into RAVIX/Tesseract...'
$stage=Join-Path $PSScriptRoot ('staging-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $stage 'unpacked')
$bundle=Join-Path $stage 'unpacked\tesseract-0.4.0-windows-x86_64'
$prefix=Join-Path $stage 'Engine'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $bundle 'install.ps1') -Prefix $prefix
if($LASTEXITCODE -ne 0){throw 'Official installer failed. Inspect staging files; existing engine remains available.'}
$target=Join-Path $PSScriptRoot 'Engine'
$previous=Join-Path $PSScriptRoot ('Engine-previous-'+[guid]::NewGuid().ToString('N'))
$hadPrevious=Test-Path -LiteralPath $target
if($hadPrevious){Move-Item -LiteralPath $target -Destination $previous}
try {Move-Item -LiteralPath $prefix -Destination $target}
catch {if($hadPrevious){Move-Item -LiteralPath $previous -Destination $target};throw}
& (Join-Path $target 'public-cli\0.4.0-x86_64\bin\tsrct.exe') telemetry disable
if($LASTEXITCODE -ne 0){Write-Warning 'Telemetry preference could not be saved; inspect tsrct telemetry status.'}
Write-Output 'Engine installed. RAVIX will now run a real preview and video encode check.'
# Keep prior engine/staging for diagnosis. Never remove project data.
