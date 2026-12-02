param([ValidateSet('install','verify','prerequisites','check-update','update')][string]$Action = 'verify')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$statusPath = Join-Path $root 'status.json'
$logPath = Join-Path $root 'manager.log'
$packageVersion = '0.0.0'
$packageFile = Join-Path $root 'node_modules\hyperframes\package.json'
if (Test-Path -LiteralPath $packageFile) { $packageVersion = (Get-Content -LiteralPath $packageFile -Raw | ConvertFrom-Json).version }
if ($packageVersion -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid installed HyperFrames version' }
$script:latestVersion = $packageVersion
$script:updateAvailable = $false
$script:updateChecked = ''
$script:rollbackVersion = ''
$script:verifiedState = $false
if (Test-Path -LiteralPath $statusPath) {
    try { $script:verifiedState = [bool](Get-Content -LiteralPath $statusPath -Raw | ConvertFrom-Json).verified } catch { }
}
$browserExe = Join-Path $root 'browser\chrome-headless-shell.exe'
$cli = Join-Path $root 'node_modules\.bin\hyperframes.cmd'

function Set-Status([bool]$busy, [string]$phase, [string]$message, [bool]$verified = $script:verifiedState) {
    $script:verifiedState = $verified
    $state = [ordered]@{busy=$busy; phase=$phase; message=$message; verified=$verified; updated=(Get-Date).ToString('o'); log=$logPath; installedVersion=$packageVersion; latestVersion=$script:latestVersion; updateAvailable=$script:updateAvailable; updateChecked=$script:updateChecked}
    $json = $state | ConvertTo-Json -Compress
    $temp = $statusPath + '.tmp'
    [IO.File]::WriteAllText($temp,$json,(New-Object Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $temp -Destination $statusPath -Force
}
function Need-Tool([string]$name) {
    if (-not (Get-Command $name -ErrorAction SilentlyContinue)) { throw "$name is missing. Select Install required tools in the HyperFrames tab." }
}
function Run-Checked([string]$label, [scriptblock]$block) {
    Add-Content -LiteralPath $logPath -Value ((Get-Date).ToString('o') + ' ' + $label)
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $block *>> $logPath }
    finally { $ErrorActionPreference = $previousPreference }
    if ($LASTEXITCODE -ne 0) { throw "$label failed (exit $LASTEXITCODE). Open manager.log for details." }
}
function Get-LatestVersion {
    Need-Tool 'npm.cmd'
    $raw = & npm.cmd view hyperframes version --json 2>> $logPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not check the official npm HyperFrames package.' }
    $latest = ([string]$raw).Trim().Trim('"')
    if ($latest -notmatch '^\d+\.\d+\.\d+$') { throw 'npm returned an invalid HyperFrames version.' }
    $script:latestVersion = $latest
    $script:updateAvailable = ([version]$latest -gt [version]$packageVersion)
    $script:updateChecked = (Get-Date).ToString('o')
    return $latest
}

try {
    New-Item -ItemType Directory -Force -Path $root | Out-Null
    Set-Status $true $Action "Starting HyperFrames $Action."
    if ($Action -eq 'prerequisites') {
        Need-Tool 'winget.exe'
        if (-not (Get-Command node.exe -ErrorAction SilentlyContinue)) {
            Set-Status $true 'Node.js' 'Installing Node.js with Windows Package Manager.'
            Run-Checked 'Install Node.js LTS' { winget install -e --id OpenJS.NodeJS.LTS --accept-package-agreements --accept-source-agreements --silent }
        }
        if (-not (Get-Command ffmpeg.exe -ErrorAction SilentlyContinue)) {
            Set-Status $true 'FFmpeg' 'Installing FFmpeg with Windows Package Manager.'
            Run-Checked 'Install FFmpeg' { winget install -e --id Gyan.FFmpeg --accept-package-agreements --accept-source-agreements --silent }
        }
        Set-Status $false 'Complete' 'Required tools are installed. Restart RAVIX if PATH has not refreshed, then select Install / Repair.'
        exit 0
    }

    Need-Tool 'node.exe'
    if ($Action -eq 'check-update') {
        Set-Status $true 'Checking update' 'Checking the official npm release.'
        $latest = Get-LatestVersion
        if ($script:updateAvailable) { Set-Status $false 'Update available' "HyperFrames $latest is available for the RAVIX local engine." }
        else { Set-Status $false 'Up to date' "HyperFrames $packageVersion is current." }
        exit 0
    }
    Need-Tool 'ffmpeg.exe'; Need-Tool 'ffprobe.exe'
    if ($Action -eq 'update') {
        $latest = Get-LatestVersion
        if (-not $script:updateAvailable) { Set-Status $false 'Up to date' "HyperFrames $packageVersion is current."; exit 0 }
        $script:rollbackVersion = $packageVersion
        Set-Status $true 'Installing update' "Installing free npm HyperFrames $latest into RAVIX."
        Run-Checked 'Update HyperFrames package' { npm.cmd install --prefix $root "hyperframes@$latest" gsap@3 --no-audit --no-fund }
        $installed = (Get-Content -LiteralPath $packageFile -Raw | ConvertFrom-Json).version
        if ($installed -ne $latest) { throw 'Installed package version did not match the requested update.' }
        $packageVersion = $installed
    }
    if ($Action -eq 'install') {
        Need-Tool 'npm.cmd'
        if (-not (Test-Path -LiteralPath $packageFile)) { $packageVersion = Get-LatestVersion }
        Set-Status $true 'Package' 'Installing HyperFrames and animation runtime into this folder.'
        Run-Checked 'Install HyperFrames packages' { npm.cmd install --prefix $root "hyperframes@$packageVersion" gsap@3 --no-audit --no-fund }
        if (-not (Test-Path -LiteralPath $browserExe)) {
            Set-Status $true 'Browser' 'Downloading HyperFrames headless browser.'
            Run-Checked 'Ensure headless browser' { & $cli browser ensure }
            $browserOutput = & $cli browser path 2>> $logPath
            $sourceExe = $browserOutput | Where-Object { $_ -match 'chrome-headless-shell\.exe' -and (Test-Path -LiteralPath $_) } | Select-Object -Last 1
            if (-not $sourceExe) { throw 'Could not locate the downloaded headless browser. Open manager.log.' }
            Copy-Item -LiteralPath (Split-Path $sourceExe -Parent) -Destination (Join-Path $root 'browser') -Recurse -Force
        }
    }

    if (-not (Test-Path -LiteralPath $cli)) { throw 'HyperFrames CLI is missing. Select Install / Repair.' }
    if (-not (Test-Path -LiteralPath $browserExe)) { throw 'HyperFrames browser is missing. Select Install / Repair.' }
    $env:HYPERFRAMES_BROWSER_PATH = $browserExe
    Set-Status $true 'Verifying' 'Running a local 9:16 browser render test.'
    $checkDir = Join-Path $root 'checks'
    New-Item -ItemType Directory -Force -Path $checkDir | Out-Null
    $testHtml = '<!doctype html><html><body style="margin:0"><div data-composition-id="check" data-no-timeline="true" data-start="0" data-duration="1" data-width="270" data-height="480" style="width:270px;height:480px;background:#0b3961;color:white;font:36px Arial;padding:30px">HyperFrames</div></body></html>'
    [IO.File]::WriteAllText((Join-Path $checkDir 'index.html'),$testHtml,(New-Object Text.UTF8Encoding($false)))
    $output = Join-Path $checkDir 'render-check.mp4'
    Run-Checked 'Render test' { & $cli render $checkDir --quality draft --workers 1 --output $output }
    $probe = & ffprobe.exe -v error -show_entries stream=width,height -of csv=p=0 $output 2>> $logPath
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $output) -or -not ($probe -match '270,480')) { throw 'Render test did not produce a verified portrait MP4.' }
    [IO.File]::WriteAllText((Join-Path $root 'version.txt'),$packageVersion,(New-Object Text.UTF8Encoding($false)))
    $script:updateAvailable = $false
    $script:rollbackVersion = ''
    $readyMessage = if ($Action -eq 'update') { "HyperFrames $packageVersion installed and render verified. Reopen the project to load the updated Studio." } else { 'HyperFrames, browser, Node.js, FFmpeg and portrait MP4 render verified.' }
    Set-Status $false 'Ready' $readyMessage $true
} catch {
    $message = $_.Exception.Message
    Add-Content -LiteralPath $logPath -Value ((Get-Date).ToString('o') + ' ERROR ' + $message)
    if ($script:rollbackVersion) {
        try {
            Set-Status $true 'Rolling back' "Update failed; restoring HyperFrames $script:rollbackVersion."
            $restore = $script:rollbackVersion
            Run-Checked 'Restore previous HyperFrames package' { npm.cmd install --prefix $root "hyperframes@$restore" gsap@3 --no-audit --no-fund }
            $packageVersion = $restore
            $script:latestVersion = $restore
            $script:updateAvailable = $false
        } catch { $message += ' Automatic package rollback also failed; inspect manager.log.' }
    }
    Set-Status $false 'Failed' $message $false
    exit 1
}
