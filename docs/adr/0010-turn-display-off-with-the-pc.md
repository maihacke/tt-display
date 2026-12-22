# 0010 Backlight off when the PC sleeps or shuts down

Date: 2026-12-20 - Status: accepted

**Context:** The display stays powered and would keep showing the last frame. Console events do not reach processes that load user32.
**Decision:** Set brightness to 0 on exit, suspend (powrprof callback) and logoff/shutdown (hidden window); reset the device after wake-up.
**Consequences:** Not yet verified on real sleep or shutdown, see SPEC S3. Killing the task leaves the last frame.
