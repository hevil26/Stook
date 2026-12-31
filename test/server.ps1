# Builds the test server into test\out. It serves the same engine and screens to an ordinary browser, on this PC only.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
. .\tools\files.ps1
New-Item -ItemType Directory -Force -Path 'test\out' | Out-Null
Copy-Item 'parts\pdfium.dll','parts\qpdf30.dll','parts\msvcp140-*.dll','parts\vcruntime140*.dll' 'test\out' -Force
& $csc /nologo /platform:x64 /codepage:65001 '/out:test\out\Server.exe' "/r:$($refs -join ',')" $sources 'test\Server.cs'
if ($LASTEXITCODE -ne 0) { throw 'The test server did not build.' }
