[CmdletBinding(SupportsShouldProcess,ConfirmImpact='Medium')]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'Programs\FileLanding'
$exe = Join-Path $root 'FileLanding.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { return }
if (@(Get-Process -Name FileLanding -ErrorAction SilentlyContinue | Where-Object Path -eq $exe).Count) { throw 'Exit File Landing from the tray, then retry.' }
foreach ($p in @((Split-Path $root),$root,$exe)) {
 if ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Installation path is redirected.' }
}
if (!$PSCmdlet.ShouldProcess($exe,'Remove File Landing application and its matching shortcut')) { return }
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'File Landing.lnk'
if (Test-Path -LiteralPath $menu -PathType Leaf) {
 $link = (New-Object -ComObject WScript.Shell).CreateShortcut($menu)
 if ($link.TargetPath -eq $exe) { Remove-Item -LiteralPath $menu }
}
Remove-Item -LiteralPath $exe
Write-Output 'Removed the app. Kept original files and preferences.'
