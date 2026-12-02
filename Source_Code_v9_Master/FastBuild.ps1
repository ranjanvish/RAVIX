param(
    [string]$InstallRoot = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\RAVIX'),
    [string]$SourceRoot,
    [string]$ChromeSource,
    [string]$Version,
    [switch]$ValidateOnly,
    [switch]$CompileOnly,
    [string]$BuildOutput,
    [switch]$AllowSameVersion
)
$ErrorActionPreference = 'Stop'
$watch = [Diagnostics.Stopwatch]::StartNew()
if (-not $SourceRoot) {
    $sourcePointer = Join-Path $PSScriptRoot 'master-source.txt'
    if (Test-Path -LiteralPath $sourcePointer) { $SourceRoot = ([IO.File]::ReadAllText($sourcePointer)).Trim() }
    elseif (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'RAVIX.cs')) { $SourceRoot = $PSScriptRoot }
    elseif (Test-Path -LiteralPath (Join-Path (Split-Path $PSScriptRoot -Parent) 'Source_Code_v9_Master\RAVIX.cs')) { $SourceRoot = Join-Path (Split-Path $PSScriptRoot -Parent) 'Source_Code_v9_Master' }
    else { $SourceRoot = Join-Path $PSScriptRoot 'Flow Auto 2026\Source_Code_v9_Master' }
}
if (-not $ChromeSource) { $ChromeSource = Join-Path (Split-Path $SourceRoot -Parent) 'Chrome_Extension' }
$InstallRoot = [IO.Path]::GetFullPath($InstallRoot).TrimEnd('\')
$SourceRoot = [IO.Path]::GetFullPath($SourceRoot).TrimEnd('\')
$ChromeSource = [IO.Path]::GetFullPath($ChromeSource).TrimEnd('\')
$exe = Join-Path $InstallRoot 'RAVIX.exe'
$stage = if ($CompileOnly) { Join-Path $SourceRoot 'RAVIX_test_staging.exe' } else { Join-Path $InstallRoot 'RAVIX_staging.exe' }
$old = Join-Path $InstallRoot 'RAVIX_rollback.tmp'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files = @('RAVIX.cs','HubServer.cs','AiEngineManager.cs','PremiereEngine.cs',
    'PremiereInstantSyncBridge.cs','PremiereBrainEncyclopedia.cs','PremiereSequenceAwareCalloutDispatcher.cs',
    'PremiereCepAutoDeployer.cs','PortableDeployer.cs','SelfHealingEngine.cs','WindowsAppIntegrator.cs',
    'VersionManager.cs','FlowHudAndZipBridge.cs','ProductionCoordinator.cs','AssemblyInfo.cs') +
    @(Get-ChildItem -LiteralPath (Join-Path $SourceRoot 'src') -Filter 'Ravix*.cs' -File | ForEach-Object { Join-Path 'src' $_.Name }) +
    @('Tesseract\RavixTesseract.cs','PremiereTimelineWorkflow\RavixPremiereTimelineWorkflow.cs')
$required = @($csc,(Join-Path $SourceRoot 'ravix.ico'),(Join-Path $SourceRoot 'ravix-dashboard.html'),
    (Join-Path $SourceRoot 'webview2\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $SourceRoot 'webview2\Microsoft.Web.WebView2.WinForms.dll'),
    (Join-Path $SourceRoot 'webview2\WebView2Loader.dll'),
    (Join-Path $SourceRoot 'engine_src\video-tools.zip'),(Join-Path $SourceRoot 'model_setup.py'),
    (Join-Path $ChromeSource 'manifest.json')) + @($files | ForEach-Object { Join-Path $SourceRoot $_ })
if (-not $CompileOnly) { $required += $exe }
foreach ($file in $required) { if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing build input: $file" } }
$installedVersion = if ($CompileOnly) { (Get-Content -LiteralPath (Join-Path $SourceRoot 'hub-version.txt') -Raw).Trim() } else { (Get-Content -LiteralPath (Join-Path $InstallRoot 'hub-version.txt') -Raw).Trim() }
if ($installedVersion -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid installed version: $installedVersion" }
if (-not $Version) {
    $parts = $installedVersion.Split('.')
    $Version = '{0}.{1}.{2}' -f $parts[0],$parts[1],([int]$parts[2]+1)
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid target version: $Version" }
if ([version]$Version -lt [version]$installedVersion -or ([version]$Version -eq [version]$installedVersion -and -not $AllowSameVersion)) { throw "Target $Version must be newer than installed $installedVersion (or use -AllowSameVersion for a same-version repair)" }
$uiGuard = Join-Path $InstallRoot 'ui-registry\verify-ui-invariants.js'
if (-not $CompileOnly -and (Test-Path -LiteralPath $uiGuard)) {
    & node $uiGuard
    if ($LASTEXITCODE -ne 0) { throw "FastBuild Aborted: UI Invariant Guard detected a layout/component regression." }
}
if ($ValidateOnly) { Write-Output "VALID|Installed=$installedVersion|Next=$Version|Source=$SourceRoot|Install=$InstallRoot"; exit 0 }
if (Test-Path -LiteralPath $stage) { throw "Previous staging binary exists; inspect first: $stage" }
if (Test-Path -LiteralPath $old) { throw "Previous rollback binary exists; inspect first: $old" }
$temp = Join-Path $env:TEMP ('FlowRVBuild-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$metadata = @{}
$swapped = $false
try {
    $assembly = Join-Path $temp 'AssemblyInfo.cs'
    $four = "$Version.0"
    [IO.File]::WriteAllText($assembly, "using System.Reflection;`r`n[assembly: AssemblyVersion(`"$four`")]`r`n[assembly: AssemblyFileVersion(`"$four`")]`r`n")
    $chromeTemp = Join-Path $temp 'extension'
    Copy-Item -LiteralPath $ChromeSource -Destination $chromeTemp -Recurse
    $manifest = Join-Path $chromeTemp 'manifest.json'
    $manifestText = [IO.File]::ReadAllText($manifest)
    $manifestText = [regex]::Replace($manifestText,'"version"\s*:\s*"[^"]+"',('"version": "' + $Version + '"'),1)
    [IO.File]::WriteAllText($manifest,$manifestText)
    $zip = Join-Path $temp 'extension.zip'
    Compress-Archive -Path (Join-Path $chromeTemp '*') -DestinationPath $zip -CompressionLevel Optimal
    $args = @('/nologo','/target:winexe','/optimize+','/main:RAVIX.MainForm',
        ('/win32icon:' + (Join-Path $SourceRoot 'ravix.ico')),('/out:' + $stage),
        '/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll',
        '/reference:System.Web.Extensions.dll','/reference:System.IO.Compression.dll',
        ('/reference:' + (Join-Path $SourceRoot 'webview2\Microsoft.Web.WebView2.Core.dll')),
        ('/reference:' + (Join-Path $SourceRoot 'webview2\Microsoft.Web.WebView2.WinForms.dll')),
        ('/resource:' + (Join-Path $SourceRoot 'engine_src\video-tools.zip') + ',RAVIX.VideoTools'),
        ('/resource:' + $zip + ',RAVIX.Extension'),
        ('/resource:' + (Join-Path $SourceRoot 'model_setup.py') + ',RAVIX.ModelSetup'),
        ('/resource:' + (Join-Path $SourceRoot 'ravix-dashboard.html') + ',RAVIX.Dashboard'))
    $args += @($files | Where-Object { $_ -ne 'AssemblyInfo.cs' } | ForEach-Object { Join-Path $SourceRoot $_ })
    $args += $assembly
    & $csc @args
    $compileExit = $LASTEXITCODE
    Write-Output "CSC_EXIT_CODE=$compileExit"
    if ($compileExit -ne 0 -or -not (Test-Path -LiteralPath $stage)) { throw "Compilation failed; installed EXE was not changed (exit $compileExit)" }
    if ($CompileOnly) {
        if (-not $BuildOutput) { throw 'CompileOnly requires -BuildOutput so the result survives staging cleanup.' }
        $BuildOutput = [IO.Path]::GetFullPath($BuildOutput)
        New-Item -ItemType Directory -Path (Split-Path $BuildOutput -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $stage -Destination $BuildOutput
        Write-Output "COMPILE_ONLY_OK|Version=$Version|Output=$BuildOutput"; return
    }
    $metadataPaths = @((Join-Path $InstallRoot 'hub-version.txt'),(Join-Path $InstallRoot 'hub-build-stamp.txt'),
        (Join-Path $InstallRoot 'version.json'),(Join-Path $InstallRoot 'extension\manifest.json'),
        (Join-Path $InstallRoot 'cep_panel\CSXS\manifest.xml'))
    foreach ($path in $metadataPaths) { if (Test-Path -LiteralPath $path) { $metadata[$path] = [IO.File]::ReadAllBytes($path) } }
    $running = @(Get-CimInstance Win32_Process -Filter "Name='RAVIX.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.Equals($exe,[StringComparison]::OrdinalIgnoreCase) -and
            $_.CommandLine -notmatch '(?i)--(?:mcp-host|host|mcp|stdio|headless)(?:\s|$)' })
    foreach ($item in $running) {
        $p = Get-Process -Id $item.ProcessId -ErrorAction SilentlyContinue
        if ($p) { $null = $p.CloseMainWindow(); if (-not $p.WaitForExit(2000)) { Stop-Process -Id $p.Id -Force } }
    }
    Move-Item -LiteralPath $exe -Destination $old
    $swapped = $true
    Move-Item -LiteralPath $stage -Destination $exe
    foreach ($dependency in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll')) {
        try {
            Copy-Item -LiteralPath (Join-Path $SourceRoot ('webview2\' + $dependency)) -Destination (Join-Path $InstallRoot $dependency) -Force
        } catch {
            Write-Warning "Could not overwrite $dependency (in use), keeping existing file."
        }
    }
    if (Test-Path -LiteralPath (Join-Path $SourceRoot 'workflow-ui.html')) {
        Copy-Item -LiteralPath (Join-Path $SourceRoot 'workflow-ui.html') -Destination (Join-Path $InstallRoot 'workflow-ui.html') -Force
    }
    if (Test-Path -LiteralPath (Join-Path $SourceRoot 'agent-chat.html')) {
        Copy-Item -LiteralPath (Join-Path $SourceRoot 'agent-chat.html') -Destination (Join-Path $InstallRoot 'agent-chat.html') -Force
    }
    if (Test-Path -LiteralPath (Join-Path $SourceRoot 'vox_style_banner.png')) {
        Copy-Item -LiteralPath (Join-Path $SourceRoot 'vox_style_banner.png') -Destination (Join-Path $InstallRoot 'vox_style_banner.png') -Force
    }
    $stamp = Get-Date -Format o
    [IO.File]::WriteAllText((Join-Path $InstallRoot 'hub-version.txt'),$Version)
    [IO.File]::WriteAllText((Join-Path $InstallRoot 'hub-build-stamp.txt'),$stamp)
    $jsxPath = Join-Path $InstallRoot 'cep_panel\jsx\premiere_god_v7.jsx'
    $hashStream = [IO.File]::OpenRead($jsxPath)
    try { $jsxHash = ([BitConverter]::ToString(([Security.Cryptography.SHA256]::Create()).ComputeHash($hashStream))).Replace('-','') }
    finally { $hashStream.Dispose() }
    $versionInfo = [ordered]@{version=$Version;buildTimestamp=$stamp;jsxSha256=$jsxHash;canonicalInstallPath=$InstallRoot}
    $versionInfo | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $InstallRoot 'version.json') -Encoding UTF8
    [IO.File]::WriteAllText((Join-Path $InstallRoot 'extension\manifest.json'),$manifestText)
    $cepManifest = Join-Path $InstallRoot 'cep_panel\CSXS\manifest.xml'
    $xml = [IO.File]::ReadAllText($cepManifest)
    $xml = [regex]::Replace($xml,'ExtensionBundleVersion="[^"]+"','ExtensionBundleVersion="' + $Version + '"')
    $xml = [regex]::Replace($xml,'(<ExtensionList>\s*<Extension[^>]*Version=")[^"]+"','${1}' + $Version + '"')
    [IO.File]::WriteAllText($cepManifest,$xml)
    $sourceVersion = Join-Path $SourceRoot 'hub-version.txt'
    [IO.File]::WriteAllText($sourceVersion,$Version)
    [IO.File]::WriteAllText((Join-Path $SourceRoot 'AssemblyInfo.cs'),[IO.File]::ReadAllText($assembly))
    Copy-Item -LiteralPath $zip -Destination (Join-Path $SourceRoot 'engine_src\extension.zip') -Force
    [IO.File]::WriteAllText((Join-Path $ChromeSource 'manifest.json'),$manifestText)
    $uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RAVIX'
    New-ItemProperty -Path $uninstall -Name DisplayVersion -Value $Version -PropertyType String -Force | Out-Null
    Start-Process -FilePath $exe -ArgumentList '--daemon' -WorkingDirectory $InstallRoot -WindowStyle Hidden | Out-Null
    Start-Process -FilePath $exe -ArgumentList '--ui' -WorkingDirectory $InstallRoot -WindowStyle Hidden | Out-Null
    $healthy = $false
    for ($i=0; $i -lt 30; $i++) {
        try {
            $status = Invoke-RestMethod -Uri 'http://127.0.0.1:17841/status' -TimeoutSec 2
            if ($status.hubVersion -eq $Version) { $healthy = $true; break }
        } catch {}
        Start-Sleep -Milliseconds 400
    }
    if (-not $healthy) { throw "New app did not report hub version $Version" }
    foreach ($uri in @('/premiere_self_test','/premiere_brain?topic=all','/diag_text')) {
        $r = Invoke-WebRequest -UseBasicParsing -Uri ('http://127.0.0.1:17841' + $uri) -TimeoutSec 30
        Write-Output "HTTP_$uri=$($r.StatusCode)"
        if ($r.StatusCode -ne 200) { throw "Health check failed: $uri" }
    }
    try {
        $reload = Invoke-RestMethod -Uri 'http://127.0.0.1:17841/premiere_reload_jsx' -Method Post -TimeoutSec 10
        if ($reload.ok -and $reload.result -and $reload.result.ok) { Write-Output 'PREMIERE_RELOAD=OK' }
        else { Write-Warning "Premiere reload deferred: $($reload.status)" }
    } catch { Write-Warning "Premiere reload deferred: $($_.Exception.Message)" }
    try { Remove-Item -LiteralPath $old -Force -ErrorAction Stop }
    catch {
        # A connected stdio host can still map the retired executable. Keep its
        # transport alive; archive that binary until the agent naturally exits.
        $retiredDir = Join-Path $InstallRoot 'backups'
        New-Item -ItemType Directory -Path $retiredDir -Force | Out-Null
        $retired = Join-Path $retiredDir ('RAVIX-retired-' + [guid]::NewGuid().ToString('N') + '.tmp')
        Move-Item -LiteralPath $old -Destination $retired
        Write-Output 'MCP_CONNECTIONS_PRESERVED=TRUE'
    }
    Write-Output "BUILD_OK|Version=$Version|Exe=$exe|ElapsedSeconds=$([math]::Round($watch.Elapsed.TotalSeconds,2))"
} catch {
    $failure = $_
    if ($swapped) {
        @(Get-CimInstance Win32_Process -Filter "Name='RAVIX.exe'" | Where-Object { $_.ExecutablePath -ieq $exe }) |
            ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
        Start-Sleep -Milliseconds 500
        if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe -Force -ErrorAction Stop }
        Move-Item -LiteralPath $old -Destination $exe
        foreach ($path in $metadata.Keys) { [IO.File]::WriteAllBytes($path,$metadata[$path]) }
        Start-Process -FilePath $exe -ArgumentList '--daemon' -WorkingDirectory $InstallRoot -WindowStyle Hidden | Out-Null
        Write-Warning 'Installed EXE and metadata restored from rollback.'
    }
    throw $failure
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Force }
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}

