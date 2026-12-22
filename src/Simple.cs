using System.Globalization;
using SkiaSharp;

namespace TtDisplay;

record Readings(double? Cpu, double? Liquid, float T);

/// <summary>Base for designs that just draw: owns the surface, the rotation and the JPEG.</summary>
abstract class Drawn : IDesign
{
    readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(480, 480, SKColorType.Bgra8888, SKAlphaType.Premul));
    readonly MemoryStream _jpeg = new(128 * 1024);
    protected readonly SKTypeface Face = SKTypeface.FromFamilyName("Arial");

    protected abstract void Draw(SKCanvas c, Readings r);
    public Palette? Colors { protected get; set; }

    public ReadOnlyMemory<byte> Render(double? cpu, double? liquid, int rotate, float t, int quality)
    {
        var c = _surface.Canvas;
        c.Clear(SKColors.Black);
        c.Save();
        if (rotate != 0) c.RotateDegrees(-rotate, 240, 240);
        Draw(c, new Readings(cpu, liquid, t));
        c.Restore();
        c.Flush();
        _jpeg.SetLength(0);
        using var frame = _surface.PeekPixels();
        frame.Encode(_jpeg, SKEncodedImageFormat.Jpeg, quality);
        return _jpeg.GetBuffer().AsMemory(0, (int)_jpeg.Length);
    }

    protected static string Num(double? v, string format = "0") => v?.ToString(format, CultureInfo.InvariantCulture) ?? "--";

    protected void Text(SKCanvas c, string text, float x, float y, float size, SKColor color, SKTextAlign align = SKTextAlign.Center)
    {
        using var f = new SKFont(Face, size) { Edging = SKFontEdging.Antialias };
        using var p = new SKPaint { Color = color, IsAntialias = true };
        c.DrawText(text, x, y, align, f, p);
    }

    /// <summary>Large number with a small unit, centred together.</summary>
    protected void Value(SKCanvas c, string number, string unit, float cy, float size, SKColor color)
    {
        using var big = new SKFont(Face, size);
        using var small = new SKFont(Face, size * .4f);
        var x = 240 - (big.MeasureText(number) + small.MeasureText(unit)) / 2;
        Text(c, number, x, cy + size * .36f, size, color, SKTextAlign.Left);
        Text(c, unit, x + big.MeasureText(number) + 2, cy + size * .36f, size * .4f, color, SKTextAlign.Left);
    }

    public virtual void Dispose() { _surface.Dispose(); _jpeg.Dispose(); Face.Dispose(); }
}

/// <summary>CPU temperature as a gauge: ring, half circle of ticks, large number; liquid temperature in a box.</summary>
sealed class Gauge : Drawn
{
    static readonly SKColor Ring = new(120, 60, 235), Lit = new(255, 160, 30), Unlit = new(62, 62, 70);
    const double Low = 30, High = 95;                          // ends of the scale in °C

    protected override void Draw(SKCanvas c, Readings r)
    {
        var (ring, lit) = (Colors?.A ?? Ring, Colors?.B ?? Lit);
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, Color = ring, StrokeWidth = 14 };
        c.DrawCircle(240, 240, 229, p);

        const int ticks = 31;
        var share = Math.Clamp(((r.Cpu ?? Low) - Low) / (High - Low), 0, 1);
        p.StrokeWidth = 6;
        for (var i = 0; i < ticks; i++)
        {
            var u = i / (ticks - 1f);
            var (sin, cos) = MathF.SinCos(MathF.PI * (1 + u));  // upper half circle, left to right
            p.Color = u < share ? lit : Unlit;
            c.DrawLine(240 + 148 * cos, 240 + 148 * sin, 240 + 198 * cos, 240 + 198 * sin, p);
        }

        Text(c, Num(r.Cpu), 240, 264, 112, SKColors.White);
        Text(c, "°C", 344, 264, 30, SKColors.White);
        p.Color = ring; p.StrokeWidth = 3;
        c.DrawRoundRect(new SKRect(96, 304, 384, 362), 29, 29, p);
        Text(c, $"Liquid  {Num(r.Liquid, "0.0")} °C", 240, 344, 30, SKColors.White);
        Text(c, "CPU", 240, 429, 42, lit);
    }
}

/// <summary>
/// An animated GIF (%APPDATA%\ttdisplay\background.gif) with CPU and liquid temperature on top.
/// Frames are decoded one at a time, so only one of them is held in memory.
/// </summary>
sealed class GifInfo : Drawn
{
    static readonly SKColor Ink = new(205, 205, 205), Amber = new(255, 170, 40), Blue = new(110, 200, 255);
    readonly SKTypeface _bold = SKTypeface.FromFamilyName("Bahnschrift", SKFontStyle.Bold);
    readonly SKPaint _shadow = new()
    {
        IsAntialias = true, Color = SKColors.Black.WithAlpha(210), Style = SKPaintStyle.StrokeAndFill, StrokeWidth = 6,
        StrokeJoin = SKStrokeJoin.Round, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3),
    };
    readonly SKData? _data;
    readonly SKCodec? _codec;
    readonly SKBitmap? _frame;
    int _shown = -1;

    public GifInfo()
    {
        try
        {
            _data = SKData.CreateCopy(File.ReadAllBytes(Settings.GifFile));
            _codec = SKCodec.Create(_data);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (_codec != null) _frame = new SKBitmap(_codec.Info.Width, _codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
    }

    void Decode(float t)
    {
        var frames = _codec!.FrameInfo;
        var wanted = 0;
        if (frames.Length > 1)
        {
            var total = 0;
            foreach (var f in frames) total += Math.Max(20, f.Duration);
            var ms = (int)(t * 1000.0 % total);
            while (ms >= Math.Max(20, frames[wanted].Duration)) ms -= Math.Max(20, frames[wanted++].Duration);
        }
        if (wanted == _shown) return;
        for (var i = wanted > _shown ? _shown + 1 : 0; i <= wanted; i++)     // each frame builds on the one before
        {
            var prior = i > 0 && frames[i].RequiredFrame >= 0 ? i - 1 : -1;
            _codec.GetPixels(_frame!.Info, _frame.GetPixels(), new SKCodecOptions(i, prior));
        }
        _shown = wanted;
    }

    protected override void Draw(SKCanvas c, Readings r)
    {
        if (_codec == null) Text(c, "no background.gif", 240, 248, 24, Ink);
        else
        {
            if (_codec.FrameCount > 0) Decode(r.T); else _codec.GetPixels(_frame!.Info, _frame.GetPixels());
            _frame!.NotifyPixelsChanged();
            using var pixels = _frame.PeekPixels();
            using var image = SKImage.FromPixels(pixels);
            // 8 % larger than the display: pushes the dark frame many GIFs have out of the round picture
            var side = Math.Min(image.Width, image.Height);   // a wide or tall picture is cropped, not stretched
            var from = SKRect.Create((image.Width - side) / 2f, (image.Height - side) / 2f, side, side);
            c.DrawImage(image, from, new SKRect(-20, -20, 500, 500), new SKSamplingOptions(SKFilterMode.Linear));
        }

        using (var shade = new SKPaint { Color = SKColors.Black.WithAlpha(60) }) c.DrawRect(-20, -20, 520, 520, shade);
        Label(c, "CPU", 76, Amber, false);
        Reading(c, Num(r.Cpu), 204);
        using (var line = new SKPaint { Color = SKColors.White.WithAlpha(130), IsAntialias = true })
            c.DrawRoundRect(new SKRect(150, 236, 330, 240), 2, 2, line);
        Reading(c, Num(r.Liquid, "0.0"), 354);
        Label(c, "LIQUID", 400, Blue, true);
    }

    /// <summary>Large number with a small raised unit, centred together.</summary>
    void Reading(SKCanvas c, string number, float baseline)
    {
        using var big = new SKFont(_bold, 118) { Edging = SKFontEdging.Antialias };
        using var small = new SKFont(_bold, 44) { Edging = SKFontEdging.Antialias };
        var width = big.MeasureText(number);
        var x = 240 - (width + 4 + small.MeasureText("°C")) / 2;
        Outlined(c, number, x, baseline, big, SKColors.White);
        Outlined(c, "°C", x + width + 4, baseline - 46, small, SKColors.White);
    }

    /// <summary>Icon and name, centred together: a thermometer for the CPU, a drop for the liquid.</summary>
    void Label(SKCanvas c, string name, float cy, SKColor color, bool drop)
    {
        using var f = new SKFont(_bold, 34) { Edging = SKFontEdging.Antialias };
        var x = 240 - (34 + f.MeasureText(name)) / 2;
        using var icon = SKPath.ParseSvgPathData(drop
            ? FormattableString.Invariant($"M {x + 10} {cy - 18} L {x + 20} {cy + 3} A 11 11 0 1 1 {x} {cy + 3} Z")
            : FormattableString.Invariant($"M {x + 5} {cy - 13} A 5 5 0 0 1 {x + 15} {cy - 13} L {x + 15} {cy + 1} A 9.5 9.5 0 1 1 {x + 5} {cy + 1} Z"));
        c.DrawPath(icon, _shadow);
        using (var p = new SKPaint { IsAntialias = true, Color = color }) c.DrawPath(icon, p);
        Outlined(c, name, x + 34, cy + 12, f, color);
    }

    /// <summary>Text over a soft dark edge, so it reads over any picture.</summary>
    void Outlined(SKCanvas c, string text, float x, float y, SKFont font, SKColor color)
    {
        c.DrawText(text, x, y, SKTextAlign.Left, font, _shadow);
        using var p = new SKPaint { IsAntialias = true, Color = color };
        c.DrawText(text, x, y, SKTextAlign.Left, font, p);
    }

    public override void Dispose() { _frame?.Dispose(); _codec?.Dispose(); _data?.Dispose(); _bold.Dispose(); _shadow.Dispose(); base.Dispose(); }
}
