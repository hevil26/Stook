# Builds a copy of the app in test\t\app, with the window test beside it. Give it pairs: saved page, PDF to make.
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Pairs)
$ErrorActionPreference = 'Stop'; $root = Split-Path -Parent $PSScriptRoot; Set-Location -LiteralPath $root
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -To 'test\t\app' | Out-Null; if ($LASTEXITCODE -ne 0) { throw 'The app did not build.' }
$app = "$root\test\t\app"; . .\tools\files.ps1
& $csc /nologo /target:exe /platform:x64 /codepage:65001 /main:Stook.WindowTest "/out:$app\WindowTest.exe" "/r:$(($refs + $window) -join ',')" $sources src\Shell.cs test\WindowTest.cs
if ($LASTEXITCODE -ne 0) { throw 'The window test did not build.' }
if ($Pairs) { & "$app\WindowTest.exe" @Pairs; "window test exit $LASTEXITCODE" }
