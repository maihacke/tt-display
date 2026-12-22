# 0006 Autostart through an elevated logon task

Date: 2026-12-20 - Status: accepted

**Context:** CPU temperature needs admin rights; a UAC prompt at every logon is not acceptable.
**Decision:** Scheduled task 'ttdisplay', highest privileges, hidden PowerShell wrapper that writes work/ttdisplay.log. No Windows service.
**Consequences:** Simple to install and remove. Runs only while logged on. Tasks start with low priority, see 0008. Folder must not move.
