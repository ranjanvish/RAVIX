param([string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'Programs\RAVIX'), [switch]$FilesOnly)
$ErrorActionPreference = 'Stop'
$InstallRoot = [IO.Path]::GetFullPath($InstallRoot)
$payload = Join-Path $PSScriptRoot 'app'
$manifest = Get-Content (Join-Path $PSScriptRoot 'payload-manifest.json') -Raw | ConvertFrom-Json
foreach ($entry in $manifest.files) {
    $path = Join-Path $payload $entry.path
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { $hash = [BitConverter]::ToString($hasher.ComputeHash([IO.File]::ReadAllBytes($path))).Replace('-', '').ToLowerInvariant() }
    finally { $hasher.Dispose() }
    if ($hash -ine $entry.sha256) { throw "Payload checksum mismatch: $($entry.path)" }
}
# Refuse live upgrades instead of killing the user's agent or creative sessions.
$busy = @(Get-Process -Name RAVIX,RAVIX.McpHost -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($InstallRoot + '\', [StringComparison]::OrdinalIgnoreCase) })
if ($busy.Count) { throw 'Close RAVIX and connected agent sessions before installing.' }
$cep = Join-Path $env:APPDATA 'Adobe\CEP\extensions\RAVIXStudio'
$cepTarget = Join-Path $InstallRoot 'cep_panel'
if (-not $FilesOnly -and (Test-Path -LiteralPath $cep)) {
    $item = Get-Item -LiteralPath $cep -Force
    if ($item.LinkType -ne 'Junction' -or [IO.Path]::GetFullPath([string]$item.Target).TrimEnd('\') -ine $cepTarget.TrimEnd('\')) {
        throw "Existing Premiere extension uses another location: $cep. Preserve it and resolve the location before installing."
    }
}
foreach ($entry in $manifest.files) {
    $destination = [IO.Path]::GetFullPath((Join-Path $InstallRoot $entry.path))
    if (-not $destination.StartsWith($InstallRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid payload path' }
    if ((Test-Path -LiteralPath $destination) -and ((Get-Item -LiteralPath $destination -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Linked destination: $destination" }
    # Do not write through an existing installation's junctions or symlinks.
    $parent = Split-Path $destination -Parent
    while ($parent.Length -ge $InstallRoot.Length) {
        if (Test-Path -LiteralPath $parent) {
            if ((Get-Item -LiteralPath $parent -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked installation path requires manual migration: $parent" }
        }
        $parent = Split-Path $parent -Parent
    }
}
New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
foreach ($entry in $manifest.files) {
    $destination = Join-Path $InstallRoot $entry.path
    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $payload $entry.path) -Destination $destination -Force
}
if (-not $FilesOnly) {
    if (-not (Test-Path -LiteralPath $cep)) {
        New-Item -ItemType Directory -Path (Split-Path $cep -Parent) -Force | Out-Null
        New-Item -ItemType Junction -Path $cep -Target $cepTarget | Out-Null
    }
    8..16 | ForEach-Object {
        $key = "HKCU:\Software\Adobe\CSXS.$_"
        New-Item -Path $key -Force | Out-Null
        New-ItemProperty -Path $key -Name PlayerDebugMode -PropertyType String -Value '1' -Force | Out-Null
    }
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'RAVIX.lnk'))
    $link.TargetPath = Join-Path $InstallRoot 'RAVIX.exe'; $link.WorkingDirectory = $InstallRoot; $link.Arguments = '--ui'; $link.Save()
}
Write-Output "INSTALL_OK|Version=$($manifest.version)|Root=$InstallRoot|FilesOnly=$FilesOnly"
