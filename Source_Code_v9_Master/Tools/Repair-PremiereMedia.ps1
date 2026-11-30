param(
 [Parameter(Mandatory)][string]$Source,
 [Parameter(Mandatory)][string]$ProjectRoot,
 [Parameter(Mandatory)][ValidateSet('ImportFailed','VideoMissing','AudioMissing')][string]$Failure
)
$ErrorActionPreference='Stop'
$src=Get-Item -LiteralPath $Source
$root=Get-Item -LiteralPath $ProjectRoot
$m=(& ffprobe -v error -show_streams -show_format -of json $src.FullName | ConvertFrom-Json)
$v=@($m.streams | Where-Object codec_type -eq video)[0]
$a=@($m.streams | Where-Object codec_type -eq audio)[0]
if(($Failure -eq 'AudioMissing' -and !$a) -or ($Failure -eq 'VideoMissing' -and !$v)){throw 'Requested stream is absent from the original'}
$opts=@()
if($v -and $src.Extension -match '^\.(jpe?g|png|webp|bmp|tiff?)$' -and $v.codec_name -notmatch 'apng' -and (!$v.nb_frames -or $v.nb_frames -eq '1')){
 $ext='.png'; $opts=@('-c:v','png')
}elseif($v){
 $ext='.mp4'; $rate=[long]$v.bit_rate
 if($rate -le 0){$rate=[long]$m.format.bit_rate-[long]$a.bit_rate}
 if($rate -le 0){throw 'Source bitrate unavailable; inspect source before converting'}
 $opts=@('-map','0:v:0','-map','0:a?','-c:v','libx264','-preset','medium','-crf','15','-fps_mode','passthrough','-movflags','+faststart')
 if($a.codec_name -eq 'aac'){$opts+=@('-c:a','copy')}elseif($a){$opts+=@('-c:a','aac');if([long]$a.bit_rate -gt 0){$opts+=@('-b:a',"$($a.bit_rate)")}}
}elseif($a){$ext='.wav';$opts=@('-c:a','pcm_s24le')}else{throw 'No decodable media streams'}
$d=New-Item -Type Directory -Force (Join-Path $root.FullName 'Converted Video')
$out=Join-Path $d.FullName ($src.BaseName+$ext)
if(Test-Path -LiteralPath $out){throw "Destination exists; verify before reusing: $out"}
& ffmpeg -v error -n -i $src.FullName @opts $out
if($LASTEXITCODE){throw 'Conversion failed; inspect partial output before retry'}
& ffprobe -v error -show_entries stream=codec_name,width,height,bit_rate,sample_rate,channels -of json $out
Write-Output $out

