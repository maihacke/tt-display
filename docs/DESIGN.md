# Design

One page. Why something is so: `docs/adr/`. What it must do: `docs/SPEC.md`. USB details: `docs/PROTOCOL.md`.

    sensor thread (1 s):  liquid temp (display, HID) + CPU temp (CpuSensor) + brightness keep-alive
    frame loop (20 fps):  design.Render -> JPEG -> Display.SendJpeg -> log line every 5 s
    ack thread:           counts the frames the display accepted
    events:               PowerWatcher / SessionWatcher -> backlight off, reset after wake-up

| File (`src/`) | Job |
|---|---|
| `Program.cs` | options, threads, frame loop, log |
| `Display.cs` | the only code that talks to the device |
| `Designs.cs`, `Silk.cs`, `Simple.cs`, `Creative.cs`, `Christmas.cs`, `Dials.cs`, `Rings.cs` | `IDesign`, the list of designs; the only code that draws |
| `Palette.cs` | colour variants |
| `Settings.cs`, `ConfigDialog.cs` | chosen design and colours (files), `--config` dialog, autostart switch |
| `Update.cs` | newer release on GitHub: check, download, start its setup (settings window only) |
| `CpuSensor.cs` | CPU temperature |
| `PowerWatcher.cs`, `SessionWatcher.cs` | sleep, logoff, shutdown |

Rules: a new look implements `IDesign` and gets a line in `Designs.cs`, not code in `Program.cs`. Nothing in the frame loop may block or wait on sensors.
