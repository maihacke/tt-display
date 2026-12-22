# 0011 Config dialog on demand instead of a tray icon or service

Date: 2026-12-22 - Status: accepted

**Context:** Design and autostart should be changeable without editing files; memory and CPU use must stay low.
**Decision:** `ttdisplay.exe --config` shows a small Win32 window with a static, round preview and exits
(a task dialog cannot show a picture; no UI library). It writes the design name to
`%APPDATA%\ttdisplay\design.txt`; the running tool reads it once a second. Autostart = the logon trigger of the task on
or off (UAC prompt). Start = run that task; Stop = a request file the running tool polls, so no elevation. No tray icon, service or IPC. Designs are compiled in (`IDesign`).
**Consequences:** Nothing extra runs. The preview shows sample values and does not move. Any program of this user can stop the display
(harmless). The elevated tool only accepts a known design name from the user-writable file. The GIF of the "gif" design
is decoded by Skia from the same folder.
