# What every build needs: the program's own files, and the parts of Windows it uses. Used by build.ps1, test\server.ps1 and test\window.ps1.
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) { throw "The C# compiler is missing: $csc" }
$sources = 'Engine', 'Make', 'Pictures', 'Layout', 'Convert', 'Office', 'Stamp', 'Fields', 'Scan', 'Api' | ForEach-Object { "src\$_.cs" }
$refs = 'System', 'System.Core', 'System.Drawing', 'System.Web.Extensions', 'Microsoft.CSharp', 'System.IO.Compression', 'System.Security', 'System.Runtime.WindowsRuntime' | ForEach-Object { "$_.dll" }
$refs += Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Runtime" -Recurse -Filter System.Runtime.dll | Select-Object -First 1 | ForEach-Object FullName
$refs += 'Foundation', 'Media', 'Graphics', 'Globalization', 'Storage' | ForEach-Object { "$env:WINDIR\System32\WinMetadata\Windows.$_.winmd" }
$window = 'System.Windows.Forms.dll', 'parts\Microsoft.Web.WebView2.Core.dll', 'parts\Microsoft.Web.WebView2.WinForms.dll' # only the real window needs these
$tmp = Join-Path (Split-Path -Parent $PSScriptRoot) 'test\t\tmp'; New-Item -ItemType Directory -Force -Path $tmp | Out-Null; $env:TEMP = $env:TMP = $tmp # the compiler's own temporary files stay in this folder too
