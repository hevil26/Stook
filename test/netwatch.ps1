# Runs a separate copy of Stook and notes every connection it opens, and whether Edge's sign-in part is loaded.
# Example: powershell -ExecutionPolicy Bypass -File test\netwatch.ps1 -Name a -Seconds 60
param([string]$Name = 'check', [string]$Source = '', [string]$Pdf = '', [int]$Seconds = 60)
$root = Split-Path -Parent $PSScriptRoot; if (-not $Source) { $Source = "$root\dist\Stook" }
$app = "$root\test\t\run-$Name"
if (Test-Path -LiteralPath $app) { Remove-Item -LiteralPath $app -Recurse -Force }
robocopy $Source $app /E /XD Data /NFL /NDL /NJH /NJS /NP | Out-Null
$t0 = Get-Date
if ($Pdf) { $p = Start-Process "$app\Stook.exe" -ArgumentList "`"$Pdf`"" -PassThru } else { $p = Start-Process "$app\Stook.exe" -PassThru }
$seen = @{}; $ids = @($p.Id); $k = 0; $auth = $false; $looks = 0
while (((Get-Date) - $t0).TotalSeconds -lt $Seconds) {
  if ($k++ % 6 -eq 0) {
    $all = Get-CimInstance Win32_Process | Select-Object ProcessId, ParentProcessId
    do { $n = $ids.Count; $ids += @($all | Where-Object { $ids -contains $_.ParentProcessId -and $ids -notcontains $_.ProcessId } | ForEach-Object ProcessId) } while ($ids.Count -gt $n)
    if (-not $auth) { foreach ($i in $ids) { try { if ((Get-Process -Id $i -ErrorAction Stop).Modules.ModuleName -contains 'oneauth.dll') { $auth = $true; "[$Name] {0,5:N1}s sign-in part loaded in pid {1}" -f ((Get-Date) - $t0).TotalSeconds, $i } } catch { } } }
  }
  $looks++
  Get-NetTCPConnection -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess -and $_.RemotePort -ne 0 } | ForEach-Object {
    $a = "$($_.RemoteAddress):$($_.RemotePort)"; if (-not $seen[$a]) { $seen[$a] = 1; "[$Name] {0,5:N1}s pid {1} -> {2}" -f ((Get-Date) - $t0).TotalSeconds, $_.OwningProcess, $a } }
  Start-Sleep -Milliseconds 400
}
$p.Refresh(); $alive = -not $p.HasExited
"[$Name] RESULT: connections $($seen.Count), sign-in part loaded: $auth, processes $($ids.Count), looks $looks, still running at the end: $alive"
if ($alive) { Stop-Process -Id $p.Id }
