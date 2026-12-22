# Launched by the "ttdisplay" scheduled task (elevated, hidden). Output goes to work\ttdisplay.log
# Options for the autostart (--rotate, --fps, --brightness, ...) go on the last line.
Set-Location (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force work | Out-Null
.\dist\ttdisplay.exe *> work\ttdisplay.log
