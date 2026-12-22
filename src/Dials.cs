using SkiaSharp;

namespace TtDisplay;

/// <summary>Base for the designs with a CPU scale from 30 to 95 °C, shaded from cool to hot.</summary>
abstract class Scaled : Drawn
{
    protected static readonly SKColor Night = new(8, 10, 14), Dim = new(38, 44, 52), Grey = new(140, 150, 160);
    static readonly SKColor Blue = new(60, 140, 255);
    protected readonly SKPaint Fill = new() { IsAntialias = true };
    protected readonly SKPaint Stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };

    protected SKColor Liquid => Colors?.A ?? Blue;

    protected static float Share(double? v, double low, double high) =>
        (float)Math.Clamp(((v ?? low) - low) / (high - low), 0, 1);

    protected static float CpuShare(double? cpu) => Share(cpu, 30, 95);
    protected static float LiquidShare(double? liquid) => Share(liquid, 20, 50);

    protected SKColor Heat(float u)
    {
        var (cool, warm, hot) = Colors is { } p ? (p.A, p.B, p.Hot) : (new SKColor(0, 215, 195), new(255, 175, 40), new(255, 60, 60));
        var (a, b, t) = u < .5f ? (cool, warm, u * 2) : (warm, hot, u * 2 - 1);
        return new((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t));
    }

    /// <summary>A point r from the centre; 0 degrees is to the right, angles run clockwise.</summary>
    protected static SKPoint At(float r, float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180);
        return new(240 + r * cos, 240 + r * sin);
    }

    public override void Dispose() { Fill.Dispose(); Stroke.Dispose(); base.Dispose(); }
}

/// <summary>Three-quarter dial with a pointer.</summary>
sealed class Dial : Scaled
{
    protected override void Draw(SKCanvas c, Readings r)
    {
        c.Clear(Night);
        var share = CpuShare(r.Cpu);
        Stroke.StrokeWidth = 9; Stroke.StrokeCap = SKStrokeCap.Butt;
        for (var i = 0; i < 45; i++)
        {
            var u = i / 44f;
            Stroke.Color = u <= share ? Heat(u) : Dim;
            c.DrawLine(At(i % 11 == 0 ? 170 : 184, 135 + 270 * u), At(222, 135 + 270 * u), Stroke);
        }
        var a = 135 + 270 * share;
        using (var shape = new SKPathBuilder())
        {
            shape.MoveTo(At(166, a)); shape.LineTo(At(108, a - 4)); shape.LineTo(At(108, a + 4)); shape.Close();
            using var pointer = shape.Detach();
            Fill.Color = SKColors.White;
            c.DrawPath(pointer, Fill);
        }
        Text(c, Num(r.Cpu) + "°", 240, 266, 112, SKColors.White);
        Text(c, "CPU", 240, 312, 28, Grey);
        Text(c, Num(r.Liquid, "0.0") + "°", 240, 406, 40, Liquid);
        Text(c, "liquid", 240, 436, 20, Grey);
    }
}

/// <summary>Outer arc for the CPU, inner arc for the liquid.</summary>
sealed class Arcs : Scaled
{
    protected override void Draw(SKCanvas c, Readings r)
    {
        c.Clear(Night);
        var share = CpuShare(r.Cpu);
        Arc(c, 207, 30, 270, Dim);
        Arc(c, 171, 18, 270, Dim);
        for (var i = 0; i < 80 * share; i++)                      // short pieces make the colour run along the arc
        {
            var u = i / 80f;
            Stroke.Color = Heat(u); Stroke.StrokeWidth = 30; Stroke.StrokeCap = SKStrokeCap.Butt;
            c.DrawArc(Circle(207), 135 + 270 * u, 270 * Math.Min(1.5f / 80, share - u), false, Stroke);
        }
        Dot(c, 135, Heat(0));
        Dot(c, 135 + 270 * share, Heat(share));
        Arc(c, 171, 18, 270 * LiquidShare(r.Liquid), Liquid);
        Text(c, Num(r.Cpu), 240, 252, 132, SKColors.White);
        Text(c, "CPU  °C", 240, 294, 26, Grey);
        Text(c, Num(r.Liquid, "0.0") + "°", 240, 366, 44, Liquid);
        Text(c, "LIQUID", 240, 436, 22, Grey);
    }

    static SKRect Circle(float r) => new(240 - r, 240 - r, 240 + r, 240 + r);

    void Arc(SKCanvas c, float r, float width, float sweep, SKColor color)
    {
        Stroke.Color = color; Stroke.StrokeWidth = width; Stroke.StrokeCap = SKStrokeCap.Round;
        c.DrawArc(Circle(r), 135, sweep, false, Stroke);
    }

    void Dot(SKCanvas c, float degrees, SKColor color)
    {
        Fill.Color = color;
        c.DrawCircle(At(207, degrees), 15, Fill);
    }
}

/// <summary>Bars rising with the CPU temperature, a thin bar for the liquid.</summary>
sealed class Bars : Scaled
{
    protected override void Draw(SKCanvas c, Readings r)
    {
        c.Clear(Night);
        var share = CpuShare(r.Cpu);
        for (var i = 0; i < 26; i++)
        {
            var u = i / 25f;
            var x = 64 + i * 13.6f;
            Fill.Color = u <= share ? Heat(u) : Dim;
            c.DrawRoundRect(new SKRect(x, 178 - 18 - 88 * MathF.Pow(u, 1.7f), x + 9, 178), 4, 4, Fill);
        }
        Text(c, Num(r.Cpu) + "°", 240, 305, 124, SKColors.White);
        Text(c, "CPU", 240, 348, 28, Grey);
        Fill.Color = Dim;
        c.DrawRoundRect(new SKRect(120, 366, 360, 378), 6, 6, Fill);
        Fill.Color = Liquid;
        c.DrawRoundRect(new SKRect(120, 366, 120 + 240 * LiquidShare(r.Liquid), 378), 6, 6, Fill);
        Text(c, $"liquid {Num(r.Liquid, "0.0")}°", 240, 423, 32, Liquid);
    }
}
