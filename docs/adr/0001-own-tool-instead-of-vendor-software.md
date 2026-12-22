# 0001 Own tool over HID instead of TT RGB Plus

Date: 2026-12-20 - Status: accepted

**Context:** TT RGB Plus is buggy and interferes with OpenRGB. The display protocol is undocumented.
**Decision:** Speak the captured HID protocol ourselves and render every frame on the PC (`docs/PROTOCOL.md`).
**Consequences:** Full control over the picture. Only this device is supported; vendor firmware changes could break it.
