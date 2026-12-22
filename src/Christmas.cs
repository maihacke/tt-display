using SkiaSharp;

namespace TtDisplay;

/// <summary>
/// The Aquarium's calm flat style in winter: fairy lights, a tree, a strolling reindeer and falling snow. The snow
/// stands higher the warmer the liquid; it falls and the reindeer's nose glows a bit more when the CPU is hot.
/// </summary>
sealed class Christmas : Moving
{
    protected override void Draw(SKCanvas c, Readings r)
    {
        var liquid = (float)(r.Liquid ?? 30);
        var level = 400 - 100 * Math.Clamp((liquid - 25) / 20, 0, 1);    // y of the snow
        var fall = Advance(r.T, .05f + .12f * Heat(r.Cpu));
        using var p = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, 480),
            [new SKColor(6, 8, 28), new SKColor(24, 16, 58)], SKShaderTileMode.Clamp) };
        c.DrawRect(0, 0, 480, 480, p);
        p.Shader = null;

        void Dot(float x, float y, float rx, float ry, SKColor color) { p.Style = SKPaintStyle.Fill; p.Color = color; c.DrawOval(x, y, rx, ry, p); }
        void Line(float x1, float y1, float x2, float y2, float width, SKColor color)
        {
            p.Style = SKPaintStyle.Stroke; p.StrokeWidth = width; p.StrokeCap = SKStrokeCap.Round; p.Color = color;
            c.DrawLine(x1, y1, x2, y2, p);
            p.Style = SKPaintStyle.Fill;
        }
        void Path(SKColor color, Action<SKPathBuilder> build)
        {
            using var path = new SKPathBuilder();
            build(path);
            path.Close();
            using var shape = path.Detach();
            p.Style = SKPaintStyle.Fill; p.Color = color;
            c.DrawPath(shape, p);
        }
        void Hill(float offset, float height, float shift, SKColor color) => Path(color, h =>
        {
            h.MoveTo(0, 480);
            for (var x = 0; x <= 480; x += 12) h.LineTo(x, level + offset + height * MathF.Sin(x * .016f + shift));
            h.LineTo(480, 480);
        });
        void Tree(float x, float ground, float s)
        {
            var green = new SKColor(28, 125, 95);
            p.Color = new SKColor(110, 72, 48); c.DrawRect(x - 5 * s, ground - 12 * s, 10 * s, 16 * s, p);
            foreach (var (top, bottom, half) in new[] { (100f, 62f, 24f), (78f, 36f, 32f), (54f, 8f, 40f) })
                Path(green, t => { t.MoveTo(x, ground - top * s); t.LineTo(x + half * s, ground - bottom * s); t.LineTo(x - half * s, ground - bottom * s); });
            (float x, float y)[] balls = [(-6, 74), (10, 56), (-18, 42), (4, 28), (22, 22), (-24, 18)];
            for (var i = 0; i < balls.Length; i++)
                Dot(x + balls[i].x * s, ground - balls[i].y * s, 4.5f * s, 4.5f * s, (i % 3) switch { 0 => new SKColor(255, 80, 90), 1 => new SKColor(255, 205, 70), _ => new SKColor(120, 210, 255) });
            Dot(x, ground - 103 * s, 8 * s, 8 * s, new SKColor(255, 215, 80));
        }

        Hill(-6, 10, 2.2f, new SKColor(96, 130, 196, 150));
        Hill(46, 9, .3f, new SKColor(62, 100, 174, 235));
        Tree(390, 428, 1.1f);

        // one little reindeer, strolling back and forth like the fish
        var swim = r.T * .05f % 2;
        var dir = swim < 1 ? 1f : -1f;
        var fx = 110 + 140 * (swim < 1 ? swim : 2 - swim);
        const float fy = 410;
        var brown = new SKColor(178, 112, 62);
        var nose = Colors?.A ?? new SKColor(255, 60, 70);
        var dark = new SKColor(122, 74, 44);
        var cream = new SKColor(240, 214, 172);
        foreach (var (leg, phase) in new[] { (-16f, 0f), (-6f, 3.1f), (10f, 1.5f), (19f, 4.6f) })
            Line(fx + leg * dir, fy + 8, fx + (leg + 4 * MathF.Sin(r.T * 5 + phase)) * dir, fy + 30, 6, dark);
        Dot(fx, fy + 2, 28, 16, brown);
        Dot(fx - 27 * dir, fy - 6, 6, 5, cream);                                // tail
        var hx = fx + 29 * dir;
        const float hy = fy - 15;
        foreach (var (ax, color) in new[] { (-6f, dark), (5f, cream) })
        {
            Line(hx + ax * dir, hy - 10, hx + (ax - 5) * dir, hy - 38, 5, color);
            Line(hx + (ax - 3) * dir, hy - 25, hx + (ax + 10) * dir, hy - 34, 5, color);
        }
        Dot(hx - 14 * dir, hy - 8, 9, 5, dark);                                 // ear
        Dot(hx, hy, 17, 15, brown);
        Dot(hx + 12 * dir, hy + 5, 10, 8, brown);
        Dot(hx + 5 * dir, hy - 3, 4.5f, 4.5f, SKColors.White);
        Dot(hx + 6 * dir, hy - 3, 2.3f, 2.3f, SKColors.Black);
        var glow = 11 + 6 * Heat(r.Cpu) + 1.5f * MathF.Sin(r.T * 4);
        Dot(hx + 22 * dir, hy + 3, glow, glow, nose.WithAlpha(70));
        Dot(hx + 22 * dir, hy + 3, 6, 6, nose);

        // snow: soft dots far away, six-armed flakes up close, drifting and turning as they fall
        for (var i = 0; i < 55; i++)
        {
            var near = i % 4 == 0;
            var u = (Rand(i, 1) + fall * (near ? 1f : .55f + .3f * Rand(i, 2))) % 1;
            var x = 20 + 440 * Rand(i, 3) + 14 * MathF.Sin(r.T * .9f + i);
            var y = u * 500 - 10;
            if (!near) { var size = 1.5f + 2 * Rand(i, 4); Dot(x, y, size, size, SKColors.White.WithAlpha((byte)(120 + 100 * Rand(i, 5)))); continue; }
            var arm = 6 + 5 * Rand(i, 4);
            for (var k = 0; k < 3; k++)
            {
                var angle = k * MathF.PI / 3 + r.T * .5f + i;
                var (dx, dy) = (arm * MathF.Cos(angle), arm * MathF.Sin(angle));
                Line(x - dx, y - dy, x + dx, y + dy, 2, SKColors.White.WithAlpha(230));
            }
        }

        // fairy lights along the upper rim
        SKColor[] bulbs = [Colors?.A ?? new SKColor(255, 80, 90), Colors?.B ?? new SKColor(255, 205, 70), new SKColor(90, 230, 140), new SKColor(120, 210, 255)];
        static SKPoint Wire(float degrees)
        {
            var a = degrees * MathF.PI / 180;
            return new SKPoint(240 + 214 * MathF.Cos(a), 240 + 214 * MathF.Sin(a) + 10 * MathF.Abs(MathF.Sin(a * 7)));
        }
        for (var a = 188f; a < 350; a += 4) Line(Wire(a).X, Wire(a).Y, Wire(a + 4).X, Wire(a + 4).Y, 2, new SKColor(40, 90, 60));
        for (var i = 0; i < 14; i++)
        {
            var at = Wire(192 + i * 12);
            var color = bulbs[i % 4];
            var on = .5f + .5f * MathF.Sin(r.T * 2.5f + i * 1.7f);
            Dot(at.X, at.Y + 9, 16, 16, color.WithAlpha((byte)(20 + 60 * on)));
            Dot(at.X, at.Y + 9, 7, 9, color);
        }

        var label = Colors?.B ?? new SKColor(150, 190, 255);
        Big(c, "CPU", 240, 92, 26, label);
        Big(c, Num(r.Cpu) + "°", 248, 175, 100, SKColors.White);
        Big(c, "LIQUID", 240, 286, 20, label);
        Big(c, Num(r.Liquid, "0.0") + "°", 244, 340, 60, SKColors.White);
    }
}
