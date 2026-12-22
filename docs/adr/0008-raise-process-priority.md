# 0008 Run at high process priority

Date: 2026-12-21 - Status: accepted

**Context:** The display jumped under load. Task Scheduler starts the tool below normal priority. AboveNormal was
not enough: with all cores busy at high priority it fell to 0.4 fps with gaps of 5 s (one frame took 2.5 s).
**Decision:** Process priority High, frame loop thread Highest. Log fps, accepted frames, longest gap, render and
send time every 5 s. Check with `tools/loadtest.ps1 -Priority High`.
**Consequences:** Same load: 20 fps, 64 ms. The tool preempts other programs, acceptable at about 3 % total CPU;
it must never busy-wait. Not Realtime.
