# Installs, updates or removes TT Display. Works from the release zip (app\ next to this script) and from the repo (dist\).
#   setup.ps1             install, or update what is installed
#   setup.ps1 uninstall   remove (settings and GIF stay; add -Purge to delete them too)
param(
    [ValidateSet('install', 'uninstall')][string]$Action = 'install',
    [switch]$Purge,
    [switch]$Elevated,      # set by the script itself: never ask for admin rights a second time
    # filled in before elevating, so that they belong to the user even if another account confirms the prompt
    [string]$User = "$env:USERDOMAIN\$env:USERNAME",
    [string]$Programs = [Environment]::GetFolderPath('Programs'),
    [string]$Config = "$env:APPDATA\ttdisplay",
    [string]$Data = "$env:LOCALAPPDATA\ttdisplay",
    [string]$Transcript = "$env:TEMP\ttdisplay-setup.log"
)
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:ProgramW6432 'ttdisplay'
$uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ttdisplay'

# the built-in role, not the group name: that one is translated ("Administratoren" on German Windows)
$me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
$admin = $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin -and $Elevated) {
    "TT Display: FAILED: still no admin rights after asking for them" | Set-Content $Transcript
    exit 1
}
if (-not $admin) {
    $a = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" $Action -Elevated -User `"$User`" -Programs `"$Programs`" -Config `"$Config`" -Data `"$Data`" -Transcript `"$Transcript`""
    if ($Purge) { $a += ' -Purge' }
    Remove-Item $Transcript -ErrorAction SilentlyContinue
    Start-Process powershell.exe -ArgumentList $a -Verb RunAs -Wait
    $said = if (Test-Path $Transcript) { @(Get-Content $Transcript | Where-Object { $_ -match '^TT Display:' }) }
            else { @('TT Display: nothing was done (not confirmed?)') }
    $said
    # started with a right-click the window closes at once: keep it open when there is something to read
    if ($said -match 'note:|FAILED|nothing was done') { Read-Host 'Press Enter to close' | Out-Null }
    return
}

Start-Transcript -Path $Transcript -Force | Out-Null
function Say($text) { Write-Output "TT Display: $text" }
function Stop-Tool {
    # ask first, so the display goes dark properly; then make sure
    if (Test-Path $Config) { New-Item -ItemType File -Force "$Config\stop" | Out-Null; Start-Sleep 3 }
    Stop-ScheduledTask -TaskName ttdisplay -ErrorAction SilentlyContinue
    Get-Process ttdisplay -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item "$Config\stop" -ErrorAction SilentlyContinue
    Start-Sleep 1
}

try {
    if ($Action -eq 'uninstall') {
        Stop-Tool
        Unregister-ScheduledTask -TaskName ttdisplay -Confirm:$false -ErrorAction SilentlyContinue
        Remove-Item "$Programs\TT Display Settings.lnk", "$Programs\ttdisplay settings.lnk", $uninstallKey -Recurse -Force -ErrorAction SilentlyContinue
        Set-Location $env:SystemRoot
        if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
        if ($Purge) { Remove-Item $Config, $Data -Recurse -Force -ErrorAction SilentlyContinue }
        Say 'removed'
        return
    }

    $source = "$PSScriptRoot\app", "$PSScriptRoot\..\dist" | Where-Object { Test-Path "$_\ttdisplay.exe" } | Select-Object -First 1
    if (-not $source) { throw 'ttdisplay.exe not found (in a repo: run tools\build.ps1 first)' }
    $new = (Get-Item "$source\ttdisplay.exe").VersionInfo.ProductVersion
    $old = if (Test-Path "$dest\ttdisplay.exe") { (Get-Item "$dest\ttdisplay.exe").VersionInfo.ProductVersion }
    Say $(if ($old) { "updating $old -> $new" } else { "installing $new" })

    $task = Get-ScheduledTask -TaskName ttdisplay -ErrorAction SilentlyContinue
    $autostart = if ($task) { [bool]$task.Triggers[0].Enabled } else { $true }     # keep the user's choice
    Stop-Tool

    New-Item -ItemType Directory -Force $dest | Out-Null
    Copy-Item "$source\*" $dest -Recurse -Force
    if ($PSCommandPath -ne "$dest\setup.ps1") { Copy-Item $PSCommandPath "$dest\setup.ps1" -Force }

    $act = New-ScheduledTaskAction -Execute "$dest\ttdisplay.exe" -Argument "--log `"$Data\ttdisplay.log`"" -WorkingDirectory $dest
    $trg = New-ScheduledTaskTrigger -AtLogOn -User $User
    $trg.Enabled = $autostart
    $set = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -RestartCount 5 -RestartInterval (New-TimeSpan -Minutes 1)
    $prn = New-ScheduledTaskPrincipal -UserId $User -LogonType Interactive -RunLevel Highest
    Register-ScheduledTask -TaskName ttdisplay -Action $act -Trigger $trg -Settings $set -Principal $prn -Force | Out-Null

    $s = (New-Object -ComObject WScript.Shell).CreateShortcut("$Programs\TT Display Settings.lnk")
    $s.TargetPath = "$dest\ttdisplay.exe"; $s.Arguments = '--config'; $s.WorkingDirectory = $dest; $s.WindowStyle = 7
    Remove-Item "$Programs\ttdisplay settings.lnk" -ErrorAction SilentlyContinue   # name used before 0.1.0
    $s.Save()

    New-Item $uninstallKey -Force | Out-Null
    $values = @{
        DisplayName = 'TT Display'; DisplayVersion = $new; InstallLocation = $dest; DisplayIcon = "$dest\ttdisplay.exe"
        UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dest\setup.ps1`" uninstall"
    }
    $values.GetEnumerator() | ForEach-Object { Set-ItemProperty $uninstallKey $_.Key $_.Value }
    Set-ItemProperty $uninstallKey NoModify 1 -Type DWord
    Set-ItemProperty $uninstallKey NoRepair 1 -Type DWord

    Start-ScheduledTask -TaskName ttdisplay
    Say "installed to $dest and started (start at logon: $(if ($autostart) { 'on' } else { 'off' }))"
    if (-not (Get-Service PawnIO -ErrorAction SilentlyContinue)) { Say 'note: PawnIO driver not found, the CPU temperature will show "--"' }
    if (Get-Process TTRGBPlus -ErrorAction SilentlyContinue) { Say 'note: TT RGB Plus is running and writes to the display too' }
}
catch { Say "FAILED: $($_.Exception.Message)"; exit 1 }
finally { Stop-Transcript | Out-Null }
