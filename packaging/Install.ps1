[CmdletBinding(SupportsShouldProcess)]
param()
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'FileLanding.exe'
if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw 'Extract the entire release ZIP before installing.' }
if (@(Get-Process -Name FileLanding -ErrorAction SilentlyContinue).Count) { throw 'Exit File Landing from the tray, then retry.' }
$root = Join-Path $env:LOCALAPPDATA 'Programs\FileLanding'
$exe = Join-Path $root 'FileLanding.exe'
if (!$PSCmdlet.ShouldProcess($root,'Install File Landing for this Windows user')) { return }
foreach ($dir in @((Split-Path $root),$root)) {
 if (Test-Path -LiteralPath $dir) { if ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'The installation folder is redirected.' } }
}
[IO.Directory]::CreateDirectory($root) | Out-Null
$stage = Join-Path $root ('FileLanding-' + [guid]::NewGuid().ToString('N') + '.new')
Copy-Item -LiteralPath $source -Destination $stage
if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $stage).Hash) { throw 'Copy verification failed.' }
if (Test-Path -LiteralPath $exe) {
 if ((Get-Item -LiteralPath $exe -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'The installation file is redirected.' }
 [IO.File]::Replace($stage,$exe,$null)
} else { [IO.File]::Move($stage,$exe) }
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'File Landing.lnk'))
$link.TargetPath = $exe; $link.WorkingDirectory = $root; $link.IconLocation = "$exe,0"; $link.Save()
Write-Output 'Installed for this Windows user. Open File Landing from the Start menu.'
