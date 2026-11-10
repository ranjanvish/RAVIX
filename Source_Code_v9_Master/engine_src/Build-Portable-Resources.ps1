param(
    [string]$Version,
    [switch]$ValidateOnly,
    [string]$SourceRoot,
    [string]$ChromeSource,
    [string]$CepSource,
    [switch]$RequirePremierePanel,
    [string]$Root,
    [string]$ResourceDir
)
$ErrorActionPreference = 'Stop'
$fast = Join-Path $env:LOCALAPPDATA 'Programs\RAVIX\FastBuild.cmd'
if (-not (Test-Path -LiteralPath $fast -PathType Leaf)) {
    throw "Legacy build blocked: canonical FastBuild.cmd is missing at $fast"
}
$forward = @()
if ($Version) { $forward += @('-Version', $Version) }
if ($ValidateOnly) { $forward += '-ValidateOnly' }
if ($SourceRoot) { $forward += @('-SourceRoot', $SourceRoot) }
if ($ChromeSource) { $forward += @('-ChromeSource', $ChromeSource) }
Write-Output 'LEGACY_BUILD_REDIRECTED_TO_FASTBUILD'
& $fast @forward
if ($LASTEXITCODE -ne 0) { throw "FastBuild.cmd failed with exit code $LASTEXITCODE" }
if ($RequirePremierePanel -and -not $ValidateOnly) {
    $test = Invoke-RestMethod 'http://127.0.0.1:17841/premiere_self_test' -TimeoutSec 10
    if (-not $test.checks.'7_panelConnected' -or -not $test.checks.'8_eyeObserved') {
        throw 'FastBuild succeeded, but the live Premiere panel is disconnected.'
    }
}
