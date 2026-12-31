# Builds Stook into dist\Stook. Uses the C# compiler that is already part of Windows, so nothing has to be installed.
param([string]$To = 'dist\Stook') # another folder makes a copy for testing
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
. .\tools\files.ps1
$out = Join-Path $PSScriptRoot $To
if (Get-Process -Name Stook -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$out\Stook.exe" }) { throw 'Stook is open. Quit it from the tray first.' }
$bin = Join-Path $out 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
Copy-Item -Path 'parts\*.dll' -Destination $bin -Force
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 '/win32icon:src\stook.ico' "/out:$out\Stook.exe" "/r:$(($refs + $window) -join ',')" $sources 'src\Shell.cs'
if ($LASTEXITCODE -ne 0) { throw 'The build failed. See the lines above.' }
foreach ($d in 'ui','licences') { $t = Join-Path $out $d; if (Test-Path -LiteralPath $t) { Remove-Item -LiteralPath $t -Recurse -Force }; Copy-Item -Path $d -Destination $t -Recurse }
Write-Host "Built: $out\Stook.exe"
