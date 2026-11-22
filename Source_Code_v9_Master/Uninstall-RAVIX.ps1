$ErrorActionPreference = 'Stop'
$expected = [IO.Path]::GetFullPath((Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\RAVIX')).TrimEnd('\')
$target = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')
if (-not $target.Equals($expected, [StringComparison]::OrdinalIgnoreCase)) {
  throw "Uninstaller must run from the installed app folder: $expected"
}
$exe = Join-Path $target 'RAVIX.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Installed application is missing.' }
$registration = Start-Process -FilePath $exe -ArgumentList '--uninstall' -WorkingDirectory $target -WindowStyle Hidden -Wait -PassThru
if ($registration.ExitCode -ne 0) { throw "Registration removal exited $($registration.ExitCode)" }
$running = Get-CimInstance Win32_Process | Where-Object {
  $_.ExecutablePath -and ([IO.Path]::GetFullPath($_.ExecutablePath)).StartsWith($target + '\', [StringComparison]::OrdinalIgnoreCase)
}
foreach ($process in $running) { Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue }
# Wait for processes to fully release file handles (retry loop)
$retries = 0
while ($retries -lt 5) {
  Start-Sleep -Milliseconds 500
  try {
    Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction Stop
    break
  } catch {
    $retries++
    if ($retries -ge 5) { throw "Could not remove $target after 5 attempts: $_" }
  }
}
Write-Output 'RAVIX uninstalled.'
