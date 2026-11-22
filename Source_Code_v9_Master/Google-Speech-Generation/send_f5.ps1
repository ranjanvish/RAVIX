$w = New-Object -ComObject WScript.Shell
$ret = $w.AppActivate("Brave")
Write-Host "AppActivate Brave: $ret"
if ($ret) {
    Start-Sleep -Milliseconds 300
    $w.SendKeys("{F5}")
    Write-Host "Sent F5 successfully!"
}
