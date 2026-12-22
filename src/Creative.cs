using SkiaSharp;

namespace TtDisplay;

/// <summary>Base for moving designs: movement is summed per frame (see spec S7) and text stays readable on anything.</summary>
abstract class Moving : Drawn
{
    protected readonly SKTypeface Digits = SKTypeface.FromFamilyName("Bahnschrift", SKFontStyle.Bold);
    float _lastT;
    double _phase;

    /// <summary>Position of the animation; heat changes how fast it grows, never where it is.</summary>
    protected float Advance(float t, float speed)
    {
        _phase += (t - _lastT) * speed;
        _lastT = t;
        return (float)_phase;
    }

    protected static float Heat(double? cpu) => cpu is { } v ? (float)Math.Clamp((v - 45) / 45, 0, 1) : 0;

    protected static SKColor Mix(SKColor a, SKColor b, float u)
    {
        u = Math.Clamp(u, 0, 1);
        return new SKColor((byte)(a.Red + (b.Red - a.Red) * u), (byte)(a.Green + (b.Green - a.Green) * u), (byte)(a.Blue + (b.Blue - a.Blue) * u));
    }

    /// <summary>Three stops, so that the middle stays vivid instead of turning grey.</summary>
    protected static SKColor Mix(SKColor a, SKColor b, SKColor c, float u) => u < .5f ? Mix(a, b, u * 2) : Mix(b, c, u * 2 - 1);

    /// <summary>0..1, the same for the same number: particles need no stored state.</summary>
    protected static float Rand(int i, int salt)
    {
        var x = MathF.Sin(i * 127.1f + salt * 311.7f) * 43758.547f;
        return x - MathF.Floor(x);
    }

    protected void Big(SKCanvas c, string text, float x, float y, float size, SKColor color, SKTextAlign align = SKTextAlign.Center)
    {
        using var f = new SKFont(Digits, size) { Edging = SKFontEdging.Antialias };
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(4, size * .09f), StrokeJoin = SKStrokeJoin.Round, Color = new SKColor(0, 0, 0, 170) };
        c.DrawText(text, x, y, align, f, p);
        p.Style = SKPaintStyle.Fill; p.Color = color;
        c.DrawText(text, x, y, align, f, p);
    }

    public override void Dispose() { Digits.Dispose(); base.Dispose(); }
}

/// <summary>Counter-rotating segment rings; the two bright arcs show CPU (outer) and liquid (inner).</summary>
sealed class Reactor : Moving
{
    static readonly SKColor Cool = new(0, 210, 255), Hot = new(255, 90, 40), Liquid = new(170, 90, 255);

    protected override void Draw(SKCanvas c, Readings r)
    {
        var heat = Heat(r.Cpu);
        var a = Advance(r.T, 18 + 90 * heat);                 // degrees
        var main = Colors is { } own ? Mix(own.A, own.Hot, heat) : Mix(Cool, new SKColor(255, 210, 40), Hot, heat);
        var fluid = Colors?.B ?? Liquid;
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke };
        void Arcs(float radius, float width, int count, float sweep, float turn, SKColor color)
        {
            p.StrokeWidth = width; p.Color = color;
            var box = new SKRect(240 - radius, 240 - radius, 240 + radius, 240 + radius);
            for (var i = 0; i < count; i++) c.DrawArc(box, turn + i * 360f / count, sweep, false, p);
        }
        void Level(float radius, double share, SKColor color)
        {
            var box = new SKRect(240 - radius, 240 - radius, 240 + radius, 240 + radius);
            p.StrokeCap = SKStrokeCap.Round;
            p.StrokeWidth = 26; p.Color = color.WithAlpha(45); c.DrawArc(box, 135, 270, false, p);
            var sweep = (float)(270 * Math.Clamp(share, .01, 1));
            p.StrokeWidth = 34; p.Color = color.WithAlpha(50); c.DrawArc(box, 135, sweep, false, p);   // glow
            p.StrokeWidth = 18; p.Color = color; c.DrawArc(box, 135, sweep, false, p);
            p.StrokeCap = SKStrokeCap.Butt;
        }

        Arcs(232, 5, 36, 4, a * .4f, main.WithAlpha(120));
        Level(207, ((r.Cpu ?? 30) - 30) / 65, main);
        Arcs(180, 4, 3, 70, -a, main.WithAlpha(150));
        Level(156, ((r.Liquid ?? 25) - 25) / 25, fluid);
        Arcs(128, 7, 24, 6, a * .7f, fluid.WithAlpha(110));
        using (var core = new SKPaint { IsAntialias = true, Shader = SKShader.CreateRadialGradient(new SKPoint(240, 240), 118,
                   [main.WithAlpha((byte)(70 + 40 * MathF.Sin(r.T * (2 + 4 * heat)))), main.WithAlpha(0)], SKShaderTileMode.Clamp) })
            c.DrawCircle(240, 240, 118, core);

        Big(c, "CPU", 240, 178, 28, main);
        Big(c, Num(r.Cpu) + "°", 252, 262, 100, SKColors.White);
        Big(c, Num(r.Liquid, "0.0") + "°", 240, 325, 44, fluid);
        Big(c, "LIQUID", 240, 438, 24, fluid);
    }
}

/// <summary>A tank: the water stands higher the warmer the liquid, bubbles rise faster the hotter the CPU.</summary>
sealed class Aquarium : Moving
{
    static readonly SKColor Calm = new(20, 130, 220), Warm = new(235, 60, 110);

    protected override void Draw(SKCanvas c, Readings r)
    {
        var liquid = (float)(r.Liquid ?? 30);
        var level = 390 - 190 * Math.Clamp((liquid - 25) / 20, 0, 1);       // y of the surface
        var water = Mix(Colors?.A ?? Calm, Colors?.Hot ?? Warm, (liquid - 32) / 12);
        var rise = Advance(r.T, .12f + .5f * Heat(r.Cpu));

        using var p = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, 480),
            [new SKColor(6, 8, 28), new SKColor(24, 16, 58)], SKShaderTileMode.Clamp) };
        c.DrawRect(0, 0, 480, 480, p);
        p.Shader = null;

        void Wave(float offset, float height, float speed, SKColor color)
        {
            using var path = new SKPathBuilder();
            path.MoveTo(0, 480);
            for (var x = 0; x <= 480; x += 12)
                path.LineTo(x, level + offset + height * MathF.Sin(x * .022f + r.T * speed) + height * .5f * MathF.Sin(x * .047f - r.T * speed * 1.4f));
            path.LineTo(480, 480);
            path.Close();
            using var shape = path.Detach();
            p.Color = color;
            c.DrawPath(shape, p);
        }
        Wave(-6, 12, 1.3f, water.WithAlpha(90));
        Wave(4, 9, -1.8f, water.WithAlpha(200));

        for (var i = 0; i < 26; i++)
        {
            var u = (Rand(i, 1) + rise * (.6f + Rand(i, 2))) % 1;
            var y = 480 - u * (480 - level - 14);
            var x = 40 + 400 * Rand(i, 3) + 8 * MathF.Sin(r.T * 2 + i);
            var size = 3 + 9 * Rand(i, 4) * Rand(i, 4);
            p.Color = SKColors.White.WithAlpha(150); p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 2;
            c.DrawCircle(x, y, size, p);
            p.Style = SKPaintStyle.Fill;
        }

        // a little fish, swimming back and forth below the surface
        var swim = rise * .9f % 2;
        var dir = swim < 1 ? 1f : -1f;
        var fx = 80 + 320 * (swim < 1 ? swim : 2 - swim);
        var fy = Math.Max(level + 34, 418) + 6 * MathF.Sin(r.T * 3);
        p.Color = Colors?.B ?? new SKColor(255, 150, 40);
        c.DrawOval(fx, fy, 24, 14, p);
        using (var tail = new SKPathBuilder())
        {
            tail.MoveTo(fx - 18 * dir, fy);
            tail.LineTo(fx - 40 * dir, fy - 14 - 3 * MathF.Sin(r.T * 9));
            tail.LineTo(fx - 40 * dir, fy + 14 + 3 * MathF.Sin(r.T * 9));
            tail.Close();
            using var shape = tail.Detach();
            c.DrawPath(shape, p);
        }
        p.Color = SKColors.White; c.DrawCircle(fx + 12 * dir, fy - 4, 4, p);
        p.Color = SKColors.Black; c.DrawCircle(fx + 13 * dir, fy - 4, 2, p);

        Big(c, "CPU", 240, 74, 30, Colors?.B ?? new SKColor(150, 190, 255));
        Big(c, Num(r.Cpu) + "°", 250, 180, 118, SKColors.White);
        Big(c, Num(r.Liquid, "0.0") + "°", 244, 325, 82, SKColors.White);
        Big(c, "LIQUID", 240, 362, 24, new SKColor(215, 235, 255));
    }
}

/// <summary>Retro sunset over a neon grid that rushes faster when the CPU gets hot.</summary>
sealed class Synthwave : Moving
{
    static readonly SKColor Pink = new(255, 50, 170), Cyan = new(60, 230, 255);
    const float Horizon = 262;

    protected override void Draw(SKCanvas c, Readings r)
    {
        var run = Advance(r.T, .5f + 2.5f * Heat(r.Cpu));
        var pink = Colors?.A ?? Pink;
        var cyan = Colors?.B ?? Cyan;
        var sky = Colors is { } own ? Mix(SKColors.Black, own.A, .35f) : new SKColor(90, 12, 90);
        using var p = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, Horizon),
            [new SKColor(12, 4, 40), sky], SKShaderTileMode.Clamp) };
        c.DrawRect(0, 0, 480, Horizon, p);
        p.Shader = null;
        p.Color = SKColors.White.WithAlpha(150);
        for (var i = 0; i < 40; i++) c.DrawCircle(480 * Rand(i, 5), 170 * Rand(i, 6), .8f + Rand(i, 7) + .6f * MathF.Sin(r.T * 2 + i), p);

        p.Color = SKColors.White;                             // opaque: the stars' alpha would fade the sun
        p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 80), new SKPoint(0, Horizon), [Colors?.B ?? new SKColor(255, 225, 80), pink], SKShaderTileMode.Clamp);
        c.Save();
        c.ClipRect(new SKRect(0, 0, 480, Horizon));
        c.DrawCircle(240, 215, 128, p);
        c.Restore();
        p.Shader = null;
        p.Color = Mix(SKColors.Black, sky, .8f);               // the stripes of the sun
        for (var i = 0; i < 6; i++)
        {
            var y = 190 + ((i + run * .25f) % 6) * 12;
            c.DrawRect(100, y, 280, 1 + (y - 190) / 11, p);
        }

        p.Color = new SKColor(14, 2, 30);
        c.DrawRect(0, Horizon, 480, 480 - Horizon, p);
        p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 2; p.Color = pink.WithAlpha(190);
        for (var i = -9; i <= 9; i++) c.DrawLine(240 + i * 14, Horizon, 240 + i * 105, 480, p);
        for (var i = 0; i < 9; i++)
        {
            var u = (i + run % 1) / 9;
            var y = Horizon + (480 - Horizon) * u * u;
            c.DrawLine(0, y, 480, y, p);
        }
        p.Color = cyan; p.StrokeWidth = 3;
        c.DrawLine(0, Horizon, 480, Horizon, p);

        Big(c, "CPU", 240, 72, 28, cyan);
        Big(c, Num(r.Cpu) + "°", 250, 196, 132, SKColors.White);
        Big(c, Num(r.Liquid, "0.0") + "°", 244, 390, 80, cyan);
        Big(c, "LIQUID", 240, 428, 24, SKColors.White);
    }
}

/// <summary>Flight through stars; the hotter the CPU, the faster and longer the streaks.</summary>
sealed class Warp : Moving
{
    static readonly SKColor Blue = new(130, 180, 255), Violet = new(190, 110, 255), Orange = new(255, 150, 60);

    protected override void Draw(SKCanvas c, Readings r)
    {
        var heat = Heat(r.Cpu);
        var fly = Advance(r.T, .22f + 1.1f * heat);
        var blue = Colors?.A ?? Blue;
        var violet = Colors?.B ?? Violet;
        var orange = Colors?.Hot ?? Orange;
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round };
        for (var i = 0; i < 220; i++)
        {
            var u = (Rand(i, 1) + fly * (.5f + Rand(i, 2) * .5f)) % 1;
            var angle = Rand(i, 3) * MathF.Tau;
            var (cos, sin) = (MathF.Cos(angle), MathF.Sin(angle));
            var far = 26 + 260 * u * u;
            var tail = far - (3 + (18 + 60 * heat) * u * u);
            var color = i % 9 == 0 ? orange : i % 4 == 0 ? violet : blue;
            p.Color = color.WithAlpha((byte)(40 + 215 * u));
            p.StrokeWidth = 1 + 3 * u;
            c.DrawLine(240 + tail * cos, 240 + tail * sin, 240 + far * cos, 240 + far * sin, p);
        }
        using (var shade = new SKPaint { Shader = SKShader.CreateRadialGradient(new SKPoint(240, 240), 190,
                   [new SKColor(0, 0, 10, 215), new SKColor(0, 0, 10, 140), new SKColor(0, 0, 10, 0)], [0f, .6f, 1f], SKShaderTileMode.Clamp) })
            c.DrawCircle(240, 240, 190, shade);

        var tint = heat < .6f ? blue : orange;
        Big(c, "CPU", 240, 118, 28, tint);
        Big(c, Num(r.Cpu) + "°", 252, 258, 148, SKColors.White);
        p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 3; p.Color = tint;
        c.DrawLine(150, 286, 330, 286, p);
        Big(c, Num(r.Liquid, "0.0") + "°", 244, 368, 72, violet);
        Big(c, "LIQUID", 240, 408, 24, violet);
    }
}

/// <summary>Heart monitor: the pulse quickens and turns from green to red with the CPU temperature.</summary>
sealed class Pulse : Moving
{
    static readonly SKColor Green = new(60, 255, 140), Red = new(255, 70, 80), Aqua = new(70, 200, 255);

    static float Beat(float u)                                 // one heartbeat of an ECG, u in 0..1
    {
        static float Bump(float u, float at, float width) => MathF.Exp(-MathF.Pow((u - at) / width, 2));
        return .18f * Bump(u, .18f, .035f) - .2f * Bump(u, .33f, .012f) + Bump(u, .37f, .014f) - .32f * Bump(u, .41f, .014f) + .3f * Bump(u, .62f, .05f);
    }

    protected override void Draw(SKCanvas c, Readings r)
    {
        var heat = Heat(r.Cpu);
        var color = Colors is { } own ? Mix(own.A, own.Hot, heat) : Mix(Green, new SKColor(255, 215, 40), Red, heat);
        var aqua = Colors?.B ?? Aqua;
        var beats = Advance(r.T, .8f + 1.6f * heat);           // beats per second
        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1, Color = color.WithAlpha(35) };
        for (var i = 0; i <= 480; i += 40) { c.DrawLine(i, 0, i, 480, p); c.DrawLine(0, i, 480, i, p); }

        const float mid = 262, perBeat = 190;                 // pixels
        var head = 40 + beats * perBeat * .5f % 400;          // the writing dot
        p.StrokeCap = SKStrokeCap.Round;
        float Y(float x) => mid - 78 * Beat(((x / perBeat) % 1 + 1) % 1);
        for (var x = 30f; x < 450; x += 3)
        {
            var age = (head - x + 400) % 400 / 400;           // just written = 0
            var fade = MathF.Pow(1 - age, 1.6f);
            p.Color = color.WithAlpha((byte)(60 * fade)); p.StrokeWidth = 11;
            c.DrawLine(x, Y(x), x + 3, Y(x + 3), p);
            p.Color = color.WithAlpha((byte)(35 + 220 * fade)); p.StrokeWidth = 4;
            c.DrawLine(x, Y(x), x + 3, Y(x + 3), p);
        }
        p.Style = SKPaintStyle.Fill;
        p.Color = color.WithAlpha(80); c.DrawCircle(head, Y(head), 13, p);
        p.Color = SKColors.White; c.DrawCircle(head, Y(head), 5, p);

        Big(c, "CPU", 240, 66, 28, color);
        Big(c, Num(r.Cpu) + "°", 250, 168, 112, color);
        Big(c, Num(r.Liquid, "0.0") + "°", 244, 392, 84, aqua);
        Big(c, "LIQUID", 240, 432, 24, aqua);
    }
}
