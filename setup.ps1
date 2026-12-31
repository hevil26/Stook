# Makes the one file to give to people: dist\Stook-Setup.exe. It holds a fresh build, with nobody's settings in it.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
. .\tools\files.ps1
$pack = Join-Path $tmp 'pack'; $zip = Join-Path $tmp 'stook.zip'
foreach ($p in $pack, $zip) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }
.\build.ps1 -To 'test\t\tmp\pack'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::Open($zip, 'Create') # one by one, because Windows PowerShell can write \ in the names, which other programs misread
try { Get-ChildItem -LiteralPath $pack -Recurse -File | ForEach-Object { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $_.FullName, $_.FullName.Substring($pack.Length + 1).Replace('\', '/'), 'Optimal') } } finally { $z.Dispose() }
New-Item -ItemType Directory -Force -Path 'dist' | Out-Null
& $csc /nologo /target:winexe /optimize+ /codepage:65001 '/win32icon:src\stook.ico' '/out:dist\Stook-Setup.exe' "/resource:$zip,stook.zip" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll 'src\Setup.cs'
if ($LASTEXITCODE -ne 0) { throw 'The setup did not build.' }
Write-Host "Built: $PSScriptRoot\dist\Stook-Setup.exe"
