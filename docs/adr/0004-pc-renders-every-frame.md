# 0004 The PC renders and streams every frame

Date: 2026-12-20 - Status: accepted

**Context:** The display shows JPEG frames sent by the host; CPU temperature is not known to the device.
**Decision:** Compose background, numbers and titles on the PC and stream 480x480 JPEGs at 20 fps.
**Consequences:** Any design is possible. The tool must run all the time, and a late frame is visible as a jump.
