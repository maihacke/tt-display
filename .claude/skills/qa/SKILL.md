---
name: qa
description: Verify a ttdisplay change before it counts as done, and after deploying it.
---
1. `.\tools\qa.ps1` (build, render, no-jump test). Changed the frame loop or drawing: deploy, then `.\tools\qa.ps1 -Load`.
2. Drawing changed: look at `work\qa-preview-*.jpg`.
3. Run the manual checks in `docs/SPEC.md` that the change can affect, and set their status.
4. Report: what passed, what failed (with output), what was not tested. Only the user can confirm the real display.
