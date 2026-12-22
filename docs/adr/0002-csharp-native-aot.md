# 0002 C# with Native AOT

Date: 2026-12-21 - Status: accepted

**Context:** An earlier script prototype needed its own runtime and much memory. CPU temperature needs LibreHardwareMonitor (.NET).
**Decision:** C#, Native AOT, SkiaSharp, HidSharp. Rust would have needed a second .NET helper process.
**Consequences:** 28 MB RAM, no runtime to install. Building needs the .NET SDK and C++ build tools; the
libraries raise AOT warnings, so sensor reading must be checked after library updates.
