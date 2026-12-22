using SkiaSharp;

namespace TtDisplay;

/// <summary>Base for the designs made of light going round the rim, like lit fans; CPU and liquid in the dark middle.</summary>
abstract class Ringed : Moving
{
    static readonly SKColor Violet = new(150, 75, 245), Orange = new(255, 135, 40);
    protected readonly SKPaint Stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };

    protected SKColor First => Colors?.A ?? Violet;
    protected SKColor Second => Colors?.B ?? Orange;

    protected static SKRect Circle(float r) => new(240 - r, 240 - r, 240 + r, 240 + r);

    protected void Temperatures(SKCanvas c, Readings r, float y)
    {
        Big(c, "CPU °C", 240, y + 141, 28, Mix(First, SKColors.White, .5f));
        Big(c, Num(r.Cpu), 240, y + 252, 124, SKColors.White);
        Big(c, Num(r.Liquid, "0.0"), 240, y + 322, 56, Mix(Second, SKColors.White, .15f));
        Big(c, "LIQUID °C", 240, y + 354, 21, Mix(Second, SKColors.White, .4f));
    }

    public override void Dispose() { Stroke.Dispose(); base.Dispose(); }
}

/// <summary>A lit fan: coloured band inside a bright rim; a stretch of the second colour flows round.</summary>
sealed class Halo : Ringed
{
    Palette? _made;
    SKShader? _band, _rim;

    protected override void Draw(SKCanvas c, Readings r)
    {
        if (_band == null || _made != Colors) Shade();
        var turn = Advance(r.T, 30 + 110 * Heat(r.Cpu)) % 360;          // degrees

        c.Save();
        c.RotateDegrees(turn, 240, 240);
        Stroke.Shader = _band;
        Stroke.Color = SKColors.White.WithAlpha(140); Stroke.StrokeWidth = 56; c.DrawCircle(240, 240, 200, Stroke);
        Stroke.Shader = _rim;
        Stroke.Color = SKColors.White.WithAlpha(55); Stroke.StrokeWidth = 24; c.DrawCircle(240, 240, 228, Stroke);   // glow
        Stroke.Color = SKColors.White; Stroke.StrokeWidth = 10; c.DrawCircle(240, 240, 228, Stroke);
        c.Restore();

        Stroke.Shader = null;

        Temperatures(c, r, 0);
    }

    void Shade()
    {
        _band?.Dispose(); _rim?.Dispose();
        var colors = new SKColor[25];
        for (var i = 0; i < colors.Length; i++)
        {
            var u = Math.Max(0, MathF.Cos(i * MathF.Tau / (colors.Length - 1)));
            colors[i] = Mix(First, Second, u * u);
        }
        var centre = new SKPoint(240, 240);
        _band = SKShader.CreateSweepGradient(centre, colors, null);
        _rim = SKShader.CreateSweepGradient(centre, Array.ConvertAll(colors, x => Mix(x, SKColors.White, .25f)), null);
        _made = Colors;
    }

    public override void Dispose() { _band?.Dispose(); _rim?.Dispose(); base.Dispose(); }
}

/// <summary>Two comets of light chasing each other round the rim, faster when the CPU is hot.</summary>
sealed class Orbit : Ringed
{
    const int Pieces = 50;                                              // of 3 degrees each
    const float Radius = 214;

    protected override void Draw(SKCanvas c, Readings r)
    {
        var turn = Advance(r.T, 60 + 190 * Heat(r.Cpu)) % 360;          // degrees

        Stroke.Color = Mix(SKColors.Black, First, .6f); Stroke.StrokeWidth = 3; Stroke.StrokeCap = SKStrokeCap.Butt;
        c.DrawCircle(240, 240, 186, Stroke);
        Comet(c, turn, First);
        Comet(c, turn + 180, Second);

        Temperatures(c, r, -7);
    }

    void Comet(SKCanvas c, float start, SKColor color)
    {
        Stroke.StrokeCap = SKStrokeCap.Butt;
        Stroke.StrokeCap = SKStrokeCap.Round;
        Stroke.Color = color.WithAlpha(9); Stroke.StrokeWidth = 50;
        for (var from = 45; from <= 145; from += 10)                    // glow, adding up towards the head
            c.DrawArc(Circle(Radius), start + from, 148 - from, false, Stroke);

        for (var i = 0; i < Pieces; i++)                                // tail to head: each piece covers the last
        {
            var u = i / (Pieces - 1f);
            var head = u * u * u * u * u * u;
            Stroke.Color = Mix(SKColors.Black, Mix(color, SKColors.White, head * .8f), .08f + .92f * u);
            Stroke.StrokeWidth = 6 + 30 * u;
            c.DrawArc(Circle(Radius), start + 3 * i, 3, false, Stroke);
        }
    }
}

/// <summary>One thin ring with a single light going round, faster when the CPU is hot.</summary>
sealed class Loop : Ringed
{
    const int Pieces = 30;                                              // of 3 degrees each
    const float Radius = 228;

    protected override void Draw(SKCanvas c, Readings r)
    {
        var turn = Advance(r.T, 40 + 160 * Heat(r.Cpu)) % 360;          // degrees

        Stroke.StrokeCap = SKStrokeCap.Butt; Stroke.Color = First.WithAlpha(50); Stroke.StrokeWidth = 22;
        c.DrawCircle(240, 240, Radius, Stroke);                         // glow
        Stroke.Color = First; Stroke.StrokeWidth = 10;
        c.DrawCircle(240, 240, Radius, Stroke);

        var light = Mix(Second, SKColors.White, .35f);
        Stroke.StrokeCap = SKStrokeCap.Round;
        for (var i = 0; i < Pieces; i++)
        {
            var u = MathF.Sin(MathF.PI * i / (Pieces - 1));             // thin and violet at both ends
            u *= u;
            Stroke.Color = Mix(First, light, u);
            Stroke.StrokeWidth = 10 + 8 * u;
            c.DrawArc(Circle(Radius), turn + 3 * i, 3, false, Stroke);
        }

        Big(c, "CPU °C", 240, 115, 28, Mix(First, SKColors.White, .5f));
        Big(c, Num(r.Cpu), 240, 251, 144, SKColors.White);
        Big(c, Num(r.Liquid, "0.0"), 240, 346, 74, Mix(Second, SKColors.White, .15f));
        Big(c, "LIQUID °C", 240, 388, 22, Mix(Second, SKColors.White, .4f));
    }
}
