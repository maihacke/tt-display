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
    static readonly SKColor Ink = new(235, 235, 235), Accent = new(255, 160, 30);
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

        using (var shade = new SKPaint { Color = SKColors.Black.WithAlpha(90) }) c.DrawRect(-20, -20, 520, 520, shade);
        Label(c, "CPU", 169, false);
        Reading(c, Num(r.Cpu), 225);
        using (var line = new SKPaint { Color = Ink.WithAlpha(120), StrokeWidth = 2 }) c.DrawLine(160, 242, 320, 242, line);
        Reading(c, Num(r.Liquid, "0.0"), 302);
        Label(c, "LIQUID", 330, true);
    }

    /// <summary>Number with a small unit, centred together, with a shadow so it reads over any picture.</summary>
    void Reading(SKCanvas c, string number, float baseline)
    {
        using var big = new SKFont(Face, 56);
        using var small = new SKFont(Face, 23);
        var width = big.MeasureText(number);
        var x = 240 - (width + 3 + small.MeasureText("°C")) / 2;
        foreach (var (d, color) in new[] { (2f, SKColors.Black.WithAlpha(150)), (0f, Ink) })
        {
            Text(c, number, x + d, baseline + d, 56, color, SKTextAlign.Left);
            Text(c, "°C", x + width + 3 + d, baseline + d, 23, color, SKTextAlign.Left);
        }
    }

    /// <summary>Icon and name, centred together: a thermometer for the CPU, a drop for the liquid.</summary>
    void Label(SKCanvas c, string name, float cy, bool drop)
    {
        using var f = new SKFont(Face, 22);
        var x = 240 - (22 + f.MeasureText(name)) / 2;
        using var p = new SKPaint { IsAntialias = true, Color = Accent };
        if (drop)
        {
            using var shape = SKPath.ParseSvgPathData(FormattableString.Invariant(
                $"M {x + 7} {cy - 12} L {x + 15} {cy + 3} A 9 9 0 1 1 {x - 1} {cy + 3} Z"));
            c.DrawPath(shape, p);
        }
        else
        {
            c.DrawCircle(x + 7, cy + 6, 7, p);
            c.DrawRoundRect(new SKRect(x + 3, cy - 13, x + 11, cy + 6), 4, 4, p);
        }
        Text(c, name, x + 24, cy + 10, 22, SKColors.Black.WithAlpha(170), SKTextAlign.Left);
        Text(c, name, x + 22, cy + 8, 22, Accent, SKTextAlign.Left);
    }

    public override void Dispose() { _frame?.Dispose(); _codec?.Dispose(); _data?.Dispose(); base.Dispose(); }
}
