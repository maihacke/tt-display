# Run elevated. Installs the logon task "ttdisplay" and disables TT RGB Plus autostart.
$root = Split-Path $PSScriptRoot
New-Item -ItemType Directory -Force "$root\work" | Out-Null
$log = "$root\work\install.log"
Start-Transcript -Path $log -Force | Out-Null

if (-not (Test-Path "$root\dist\ttdisplay.exe")) { "dist\ttdisplay.exe is missing - run tools\build.ps1 first"; Stop-Transcript | Out-Null; exit 1 }

# 1. stop a running ttdisplay and any TT RGB Plus instance
Stop-ScheduledTask -TaskName "ttdisplay" -ErrorAction SilentlyContinue
Get-Process ttdisplay -ErrorAction SilentlyContinue | Stop-Process -Force
Get-Process | Where-Object { $_.ProcessName -match '^TTRGBPlus|^TTRGBPLUSGUI' } |
    ForEach-Object { "stop TT pid $($_.Id) $($_.ProcessName)"; Stop-Process -Id $_.Id -Force }

# 2. disable TT RGB Plus autostart (scheduled tasks, Run keys, startup folders, services)
Get-ScheduledTask | ForEach-Object { $t = $_
    if ($t.Actions | Where-Object { "$($_.Execute) $($_.Arguments)" -match 'TT RGB|TTRGB|Start_TTRGB' }) {
        "disable task $($t.TaskPath)$($t.TaskName)"; Disable-ScheduledTask -TaskName $t.TaskName -TaskPath $t.TaskPath | Out-Null } }
foreach ($k in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run','HKLM:\Software\Microsoft\Windows\CurrentVersion\Run','HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run') {
    $p = Get-ItemProperty $k -ErrorAction SilentlyContinue
    $p.PSObject.Properties | Where-Object { "$($_.Value)" -match 'TT RGB|TTRGB' } | ForEach-Object { "remove Run value $k $($_.Name)"; Remove-ItemProperty -Path $k -Name $_.Name } }
Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup","$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp" -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match 'TT|RGB' } | ForEach-Object { "startup item: $($_.FullName)" }
Get-CimInstance Win32_Service | Where-Object { $_.PathName -match 'TT RGB|TTRGB' } | ForEach-Object { "disable service $($_.Name)"; Set-Service -Name $_.Name -StartupType Disabled }

# 3. logon task
$user = "$env:COMPUTERNAME\$env:USERNAME"
$act = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$root\tools\run_task.ps1`"" -WorkingDirectory $root
$trg = New-ScheduledTaskTrigger -AtLogOn -User $user
$set = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -RestartCount 5 -RestartInterval (New-TimeSpan -Minutes 1)
$prn = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
Register-ScheduledTask -TaskName "ttdisplay" -Action $act -Trigger $trg -Settings $set -Principal $prn -Force | Out-Null
"registered task ttdisplay"
& "$PSScriptRoot\shortcut.ps1"
Start-ScheduledTask -TaskName "ttdisplay"
"started task"
Stop-Transcript | Out-Null
