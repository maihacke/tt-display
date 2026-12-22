# TT Display

Drives the 2.1" round display of the Thermaltake TH360 V2 Ultra EX ARGB water cooler (USB `264A:233C`) without TT RGB Plus:
animated designs, CPU and liquid temperature, display goes dark when the PC is switched off.
Uses about 25-40 MB of RAM and 2 % CPU (on a 16-thread processor).

![The designs, shown round as on the cooler](docs/designs.png)

A fifteenth design shows your own GIF behind the temperatures.

Every design except the GIF one also comes in colour variants: its own colours (design default), purple and orange,
purple only, ocean blue, ember red and toxic green. Choose one in "TT Display Settings".

## Tested hardware
| | |
|---|---|
| Cooler | Thermaltake TH360 V2 Ultra EX ARGB (2.1" round LCD) |
| Display | USB `264A:233C`, "2.1 inch Round TFT LCD Display Module-B", 480 x 480, round |
| System | Windows 11 Pro, x64 |

Nothing else has been tested. Other coolers, including other Thermaltake LCD models, will probably not work.

## Requirements
- Windows 11, x64
- The [PawnIO driver](https://pawnio.eu), installed separately, for the CPU temperature
- TT RGB Plus closed (both programs write to the same display)
- OpenRGB (for RGB lighting) and FanControl can run at the same time

Running it needs no .NET installation.

## Install
1. **Install PawnIO** from [pawnio.eu](https://pawnio.eu). TT Display does not include it. Without this driver
   everything else works, but the CPU temperature shows `--`.
2. **Close TT RGB Plus** and switch off its automatic start.
3. **Download** `ttdisplay-<version>.zip` from the [latest release](https://github.com/maihacke/tt-display/releases/latest)
   and unzip it.
4. **Run the setup:** open the unzipped folder in Explorer, type `powershell` into the address bar, press Enter and run

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\setup.ps1
   ```

   Windows asks for admin rights; confirm. The setup installs into Program Files, starts the tool and starts it again
   at every logon. Read its last lines: it says if PawnIO is missing or TT RGB Plus is still running.
5. **Choose a design** in the Start menu under "TT Display Settings".

The program is not signed, so Windows may warn about it.

| Problem | What to do |
|---|---|
| CPU temperature shows `--` | Install PawnIO, then run the setup again |
| The picture flickers or does not change | Close TT RGB Plus |

**Update:** when a newer release exists, "TT Display Settings" shows an update button that downloads and installs it.
Or run the `setup.ps1` of the new version yourself. Your settings stay.
**Uninstall:** Windows Settings, "Installed apps", TT Display (or `setup.ps1 uninstall`).

## Settings
Start menu, "TT Display Settings" (or `ttdisplay.exe --config`):
- choose a design (shows on the cooler at once; OK keeps it, Cancel goes back), with preview: silk, CPU temperature gauge, needle dial, twin arcs, rising bars, animated GIF, reactor, aquarium, synthwave, warp, pulse, Christmas, halo, orbit, loop
- colour variant for every design but the GIF: design default (silk: purple and
  orange), purple and orange, purple only, ocean blue, ember red or toxic green
- Start / Stop
- start at logon on or off
- the version number, and an update button when a newer release exists

The GIF design shows your own GIF behind the temperatures: "Choose GIF..." in the settings window copies it to
`%APPDATA%\ttdisplay\background.gif` (up to 20 MB and 1080 x 1080). No GIF is included.

## Command line
`--rotate 180` (0/90/180/270, depending on how the cooler is mounted), `--fps 20`, `--brightness 100`,
`--quality 80`, `--design silk|gauge|dial|arcs|bars|gif|reactor|aquarium|synthwave|warp|pulse|christmas|halo|orbit|loop`, `--no-cpu`, `--seconds N`, `--log file`,
`--colors original|purple|violet|ocean|ember|green`,
`--preview image.jpg` (renders a sample picture without the display), `--version`, `--config`.

Run as administrator, otherwise the CPU temperature is missing. Ctrl+C ends the tool and darkens the display.

## Build from source
Needs the .NET 10 SDK and the Visual Studio C++ build tools.

    powershell -ExecutionPolicy Bypass -File tools\build.ps1      # -> dist\
    powershell -ExecutionPolicy Bypass -File tools\qa.ps1         # automated checks
    powershell -ExecutionPolicy Bypass -File tools\package.ps1    # release zip

Stop a running tool before building (`Stop-ScheduledTask ttdisplay`).

Developer setup (the task runs `dist\` from the project folder, do not move it afterwards): in an administrator
PowerShell run `tools\install_task.ps1`. It also closes TT RGB Plus and disables its autostart. Options for this
setup are in `tools\run_task.ps1`, output in `work\ttdisplay.log`.

## License
MIT, see [LICENSE](LICENSE). Third-party components: [THIRD-PARTY.md](THIRD-PARTY.md), texts in `licenses/`.

## Project
| Path | Content |
|---|---|
| `docs/SPEC.md`, `docs/DESIGN.md`, `docs/adr/` | requirements, structure, decisions |
| `docs/PROTOCOL.md` | notes on the USB protocol |
| `AGENTS.md` | working rules for coding agents |
| `src/Designs.cs`, `src/Silk.cs`, `src/Simple.cs`, `src/Creative.cs`, `src/Christmas.cs`, `src/Dials.cs`, `src/Rings.cs`, `src/Palette.cs` | the designs |

Do not flash the firmware from the vendor package; the tool does not need it.

This is an independent hobby project, not affiliated with or endorsed by Thermaltake. "Thermaltake" and "TT RGB Plus" are names or trademarks of their owners. Use at your own risk: the software is provided "as is", without warranty of any kind, and the authors are not liable
for damage to hardware or data, as far as the law allows.
