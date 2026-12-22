using HidSharp;

namespace TtDisplay;

/// <summary>Thermaltake 2.1" round LCD, USB 264A:233C. MI_00 = control (441 B), MI_01 = JPEG stream (1025 B).</summary>
sealed class Display : IDisposable
{
    HidStream _ctl = null!, _out = null!, _ack = null!;   // _ack: second handle to read the per-frame replies
    readonly object _lock = new();

    public Display() => Open();

    void Open()
    {
        HidStream? ctl = null, output = null, ack = null;
        foreach (var d in DeviceList.Local.GetHidDevices(0x264A, 0x233C))
        {
            var s = d.Open();
            if (d.DevicePath.Contains("mi_01", StringComparison.OrdinalIgnoreCase)) { output = s; ack = d.Open(); ack.ReadTimeout = 500; }
            else ctl = s;
        }
        if (ctl == null || output == null) throw new IOException("display 264A:233C (both HID interfaces) not found");
        ctl.ReadTimeout = 200;
        (_ctl, _out, _ack) = (ctl, output, ack!);
    }

    /// <summary>00 CMD 01 00 80 [arg]; returns the input report (byte 0 = report id) or null.</summary>
    public byte[]? Command(byte cmd, byte? arg = null)
    {
        var req = new byte[441];
        req[1] = cmd; req[2] = 1; req[4] = 0x80;
        if (arg is { } a) req[5] = a;
        lock (_lock)
        {
            try { _ctl.Write(req); return _ctl.Read(); }
            catch (Exception e) when (e is IOException or TimeoutException or ObjectDisposedException) { return null; }
        }
    }

    /// <summary>Start-up sequence captured from TT RGB Plus (0xFF resets and re-enumerates the device).</summary>
    public void StartStream(int brightness)
    {
        Command(0x85); Command(0x87); Command(0xFF);
        Reopen();
        Command(0x84); Command(0x1B, 0x08); Command(0x84); Command(0x81);
        SetBrightness(brightness);
    }

    public void Reopen()
    {
        lock (_lock)
        {
            Dispose();
            for (var i = 0; i < 30; i++)
            {
                Thread.Sleep(300);
                try { Open(); return; } catch (IOException) { }
            }
            throw new IOException("display did not come back");
        }
    }

    public void SetBrightness(int pct) => Command(0x12, (byte)Math.Clamp(pct, 0, 100));

    public double? LiquidTemp()
    {
        lock (_lock)
        {
            var r = Command(0x82);
            for (var i = 0; i < 5 && r != null; i++)
            {
                if (r.Length > 6 && r[1] == 0x82 && r[2] == 0x01) return (r[5] | r[6] << 8) / 100.0;
                try { r = _ctl.Read(); } catch (Exception e) when (e is IOException or TimeoutException) { r = null; }
            }
            return null;
        }
    }

    /// <summary>Waits for one input report of the image interface (08 81 = frame accepted).</summary>
    public bool ReadAck()
    {
        try { var r = _ack.Read(); return r.Length > 2 && r[1] == 0x08 && r[2] == 0x81; }
        catch (Exception e) when (e is IOException or TimeoutException or ObjectDisposedException) { Thread.Sleep(20); return false; }
    }

    readonly byte[] _pkt = new byte[1025];

    public void SendJpeg(ReadOnlySpan<byte> jpeg)
    {
        const int payload = 1020;
        var n = (jpeg.Length + payload - 1) / payload;
        for (var i = 0; i < n; i++)
        {
            Array.Clear(_pkt);
            var index = i == 0 ? n : i;
            _pkt[1] = 0x08; _pkt[2] = (byte)index; _pkt[3] = (byte)(index >> 8); _pkt[4] = (byte)(i == 0 ? 0x80 : 0);
            jpeg.Slice(i * payload, Math.Min(payload, jpeg.Length - i * payload)).CopyTo(_pkt.AsSpan(5));
            _out.Write(_pkt);
        }
    }

    public void Dispose() { _ctl?.Dispose(); _out?.Dispose(); _ack?.Dispose(); }
}
