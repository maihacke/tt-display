# Start menu entry for the settings dialog (current user, no admin rights needed).
$root = Split-Path $PSScriptRoot
$s = (New-Object -ComObject WScript.Shell).CreateShortcut("$([Environment]::GetFolderPath('Programs'))\TT Display Settings.lnk")
$s.TargetPath = "$root\dist\ttdisplay.exe"
$s.Arguments = '--config'
$s.WorkingDirectory = $root
$s.WindowStyle = 7          # minimized: the console closes itself at once
$s.Save()
Remove-Item "$([Environment]::GetFolderPath('Programs'))\ttdisplay settings.lnk" -ErrorAction SilentlyContinue   # old name
"shortcut: $($s.FullName)"
