---
name: qa
description: Verify a ttdisplay change before it counts as done, and after deploying it.
---
1. `.\tools\qa.ps1` (build, render, no-jump test). Changed the communication with the display (`Display.cs`, sending in
   the frame loop): deploy, then `.\tools\qa.ps1 -Load`. It keeps every core busy, so not for anything else.
2. Drawing changed: look at `work\qa-preview-*.jpg`. To see a design with other temperatures, mock the values; do not
   heat up the PC.
3. Run the manual checks in `docs/SPEC.md` that the change can affect, and set their status.
4. Report: what passed, what failed (with output), what was not tested. Only the user can confirm the real display.
