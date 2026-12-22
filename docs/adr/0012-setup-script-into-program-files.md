# 0012 Install with a PowerShell script into Program Files

Date: 2026-12-22 - Status: accepted

**Context:** The elevated task ran files from a folder the user account can write to. Install, update and removal
were wanted, without a new build tool.
**Decision:** `tools/setup.ps1` copies to `Program Files\ttdisplay`, registers the task to start the exe directly
(`--log`), adds a Start menu entry and an "installed apps" entry. Running it again updates. `tools/package.ps1`
makes the release zip. No MSI, Inno Setup or WiX.
**Consequences:** Nothing elevated runs from a user-writable folder. Unsigned script: Windows may warn on another
PC. `install_task.ps1` stays as the developer setup; only one of the two owns the task at a time.
