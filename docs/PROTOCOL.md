# USB protocol of the 2.1" display

Only what this tool needs. Worked out by observing what TT RGB Plus writes to the device, and verified on one cooler
(Thermaltake TH360 V2 Ultra EX ARGB). Nothing here is official.

## Device
- USB `264A:233C`, product string "2.1 inch Round TFT LCD Display Module-B". Panel: 480x480, round.
- Two vendor-defined HID interfaces (usage page 0xFF06), no report IDs, no feature reports:

  | Interface | Input report | Output report | Use |
  |-----------|--------------|---------------|-----|
  | MI_00 | 440 B | 440 B | commands, liquid temperature |
  | MI_01 | 16 B | 1024 B | picture; answers `08 81 00 ..` for accepted frames |

`264A:232B` ("LEDFanBox TT") is a different device, not the display.

## Commands (MI_00)
441-byte writes: `00 CMD 01 00 80 [argument]` (the first byte is the report id 0).

Start-up: `85` (serial), `87` (firmware), `FF` (reset: the device re-enumerates, reopen the handles), `84`, `1B 08`
(stream mode), `84`, `81`, `12 <percent>` (brightness). Without `1B 08` the display ignores pictures.
`12 <percent>` is sent again about every second as a keep-alive.

## Liquid temperature
Send `82`; the 440-byte reply starts `82 01 00 80 lo hi`. Temperature in °C = `(lo | hi << 8) / 100`.
No driver and no admin rights are needed. The CPU temperature is not on the device; the PC has to measure it.

## Picture (MI_01)
A 480x480 baseline JPEG (about 25 KB) per frame, in 1025-byte writes: `00 | 00 08 | u16le | 80 or 00 | 1020 bytes`.

- First packet: the u16 is the total number of packets, flag `80`.
- Following packets: the u16 is the packet index, flag `00`.
- The last packet is padded with zeros.

## Care
Only write the commands listed here. Never flash firmware. Only one program may write to the display: TT RGB Plus
must not run at the same time.
