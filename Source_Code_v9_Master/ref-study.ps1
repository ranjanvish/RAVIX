# ref-study.ps1 — download a reference video and extract frames/subtitles for STYLE STUDY.
# Uses RAVIX-bundled yt-dlp and FFmpeg. Usage: powershell -File ref-study.ps1 <url>
param(
  [Parameter(Mandatory=$true)][string]$Url,
  [string]$Root = "$env:USERPROFILE\Documents\RAVIX Outputs\references"
)
$ErrorActionPreference = "Stop"
$yt = Join-Path $PSScriptRoot 'RAVIX AI Models\yt-dlp\yt-dlp.exe'
$ff = Join-Path $PSScriptRoot 'RAVIX AI Models\WhisperX-Fast\runtime\Scripts\ffmpeg.exe'
if (-not (Test-Path -LiteralPath $ff)) { $ff = (Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source }
if (-not (Test-Path -LiteralPath $yt)) { throw "RAVIX yt-dlp missing: $yt" }
if (-not (Test-Path -LiteralPath $ff)) { throw "RAVIX FFmpeg missing: $ff" }
$env:PATH = (Split-Path -Parent $ff) + [IO.Path]::PathSeparator + $env:PATH
$id = (& $yt --get-id $Url).Trim()
if ($id -notmatch '^[A-Za-z0-9_-]{3,128}$') { throw "Invalid reference ID returned by yt-dlp" }
$dir = Join-Path $Root $id
New-Item -ItemType Directory -Force -Path "$dir\frames" | Out-Null

& $yt -f "bv*[height<=720]+ba/b[height<=720]" --merge-output-format mp4 `
  --write-info-json --write-auto-subs --write-subs --sub-langs "en.*,hi.*" --convert-subs srt `
  -o "$dir\video.%(ext)s" $Url
if ($LASTEXITCODE -ne 0) { Write-Error "yt-dlp failed (update it: yt-dlp -U)"; exit 2 }

$video = Join-Path $dir "video.mp4"
# frames at scene changes
& $ff -y -i $video -vf "select='gt(scene,0.3)',scale=640:-1" -fps_mode vfr "$dir\frames\scene_%04d.jpg"
# fallback: 1 frame per 3 seconds if too few scene frames
if ((Get-ChildItem "$dir\frames" -Filter *.jpg).Count -lt 5) {
  & $ff -y -i $video -vf "fps=1/3,scale=640:-1" "$dir\frames\t_%04d.jpg"
}
Rename-Item -Path "$dir\video.info.json" -NewName "info.json" -ErrorAction SilentlyContinue
Write-Output "OK: $dir"
