[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
if (!(Test-Path -LiteralPath $csc)) { throw 'Windows x64 .NET Framework compiler not found.' }
$out = Join-Path $PSScriptRoot 'out'
[IO.Directory]::CreateDirectory($out) | Out-Null
$exe = Join-Path $out 'FileLanding.exe'
$s = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -File -Filter '*.cs' | Sort-Object Name | Select-Object -ExpandProperty FullName)
& $csc /nologo /optimize+ /target:winexe /platform:x64 /codepage:65001 "/lib:$wpf" "/out:$exe" /r:System.Xaml.dll /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsFormsIntegration.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Web.Extensions.dll @s
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
if ($Test) {
 foreach ($check in '--cleanup-test','--selftest') {
  $qa = Join-Path $out ('qa-' + [guid]::NewGuid().ToString('N'))
  [IO.Directory]::CreateDirectory($qa) | Out-Null
  $job = Start-Process -FilePath $exe -ArgumentList @($check,('"' + $qa + '"')) -WindowStyle Hidden -Wait -PassThru
  if ($job.ExitCode -ne 0) { throw "Synthetic test failed; see $qa" }
  Write-Output "$check passed."
 }
}
Get-FileHash -LiteralPath $exe -Algorithm SHA256
