# 0007 CPU temperature via LibreHardwareMonitor and PawnIO

Date: 2026-12-21 - Status: accepted

**Context:** Windows offers no API for the Ryzen core temperature; it needs a kernel driver.
**Decision:** Use LibreHardwareMonitorLib with the PawnIO driver. The old WinRing0 driver (known vulnerabilities) was removed.
**Consequences:** Needs admin and PawnIO installed. No driver of our own to maintain.
