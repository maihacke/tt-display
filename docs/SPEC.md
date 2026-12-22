# Spec

Each requirement has a check. Status: ok / open / untested.

| # | Requirement | Check | Status |
|---|---|---|---|
| S1 | Animated background, CPU and liquid temperature, large digits, purple/orange | look at the display; `ttdisplay.exe --preview x.jpg` | ok |
| S2 | Starts at logon without a prompt | log off / on | untested |
| S3 | Display goes dark on sleep and shutdown, returns after wake-up | do it | untested |
| S4 | Runs without TT RGB Plus next to OpenRGB and FanControl | normal use | ok |
| S5 | Light on resources: < 50 MB RAM, < 3 % total CPU | Task Manager | ok (23-36 MB) |
| S6 | Smooth under load: with all cores busy, >= 19 fps and no gap > 120 ms | `tools\loadtest.ps1 -Priority High`, only after changes to the communication with the display | ok (synthetic load; in a real game untested) |
| S7 | Temperature changes only the animation speed, the picture never jumps | `python tools\jumptest.py`: both numbers about equal | ok |
| S8 | The config dialog (`ttdisplay.exe --config`) previews each design; a chosen one (kept with OK, undone with Cancel) is shown within 2 s, without a restart, and kept after a restart | choose in the dialog, check the log and the display | ok (dialog and log) |
| S9 | The config dialog turns autostart on and off | toggle, confirm UAC, look at the task, log off / on | untested |
| S10 | The dialog shows whether the display is running; Stop darkens it and ends the tool without a prompt, Start brings it back | press both, look at the display and the log | ok (state and log); darkening not seen |
| S11 | Designs "gauge", "dial", "arcs", "bars" (CPU temperature, liquid small) and "gif" (animated `%APPDATA%\ttdisplay\background.gif` with CPU and liquid temperature) | preview files of `tools\qa.ps1`; look at the display; S5 while the GIF runs | ok (previews, 32 MB with GIF; GIF seen on the display) |
| S12 | The version (SemVer) is shown in the config dialog, in the first log line and by `--version` | look | ok |
| S13 | `setup.ps1` installs into Program Files, updates in place (settings and autostart choice kept) and uninstalls | run each on the PC | install and update ok on one PC; uninstall untested |
| S14 | Designs reactor, aquarium, synthwave, warp, pulse, christmas, halo, orbit, loop show CPU and liquid temperature, speed follows CPU heat without jumps; S5 holds with each | previews of `tools\qa.ps1` (mocked temperatures); render time and memory in the log; look at the display | previews, 20 fps and memory ok; jumps not measured |
| S15 | "Choose GIF..." takes over a GIF, preview and display show it without a restart | choose a file | ok (dialog); not checked on the display |
| S16 | A colour variant applies to every design but the GIF (no picker there), at once, undone by Cancel | previews of all combinations; choose in the dialog | ok (previews, dialog) |
| S17 | An unplugged display, or one missing at start, is waited for; the picture returns by itself when it is connected | unplug for 30 s, plug in again; look at the log and the display | ok at start-up (waited, connected, recovered one failed write); unplugging while running untested |
| S18 | Every design names the unit in the labels ("CPU °C", "LIQUID °C"); the numbers are bare | previews of `tools\qa.ps1` | ok |
| S19 | The installed settings window offers a newer GitHub release with a button and installs it after a question; the display process never goes online | open the settings with an older version installed, click, confirm | check, download and checksum tested against GitHub; install through the button untested |

The log line every 5 s is the measuring instrument: `fps`, `acks/s` (frames the display accepted), `max gap`.

## Backlog
- "Follow OpenRGB" colour variant: take the LED colours from the SDK server of OpenRGB on this PC (port 6742, read only;
  the user has to start that server). Not built.
