# Spec S6: keeps every core busy while the "ttdisplay" task runs and judges the log. Needs no admin.
param([int]$Seconds = 40, [string]$Priority = 'Normal')     # games often run AboveNormal or High
Set-Location (Split-Path $PSScriptRoot)
# the installed tool and the one run from dist\ log to different places: take the one being written
$log = 'work\ttdisplay.log', "$env:LOCALAPPDATA\ttdisplay\ttdisplay.log" | Where-Object { Test-Path $_ } |
    Sort-Object { (Get-Item $_).LastWriteTime } | Select-Object -Last 1
$before = @(Get-Content $log).Count
$burners = 1..[Environment]::ProcessorCount | ForEach-Object {
    Start-Process powershell -ArgumentList '-NoProfile -Command "$end=(Get-Date).AddMinutes(5); while((Get-Date) -lt $end){ for($i=0;$i -lt 100000;$i++){} }"' -WindowStyle Hidden -PassThru }
$burners | ForEach-Object { $_.PriorityClass = $Priority }
try { Start-Sleep $Seconds } finally { $burners | Stop-Process -Force -ErrorAction SilentlyContinue }
Start-Sleep 6
$lines = @(Get-Content $log | Select-Object -Skip ($before + 1))     # skip the line spanning the start
$lines
$fps = $lines | ForEach-Object { if ($_ -match '([\d.]+) fps') { [double]$matches[1] } } | Measure-Object -Minimum
$gap = $lines | ForEach-Object { if ($_ -match 'max gap (\d+)') { [int]$matches[1] } } | Measure-Object -Maximum
"min fps $($fps.Minimum), max gap $($gap.Maximum) ms -> $(if ($fps.Minimum -ge 19 -and $gap.Maximum -le 120) {'PASS'} else {'FAIL'})"
