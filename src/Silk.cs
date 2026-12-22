using System.Globalization;
using SkiaSharp;

namespace TtDisplay;

/// <summary>The "silk" design: flowing ribbons, plasma-filled digits, animated titles.</summary>
sealed class Silk : IDesign
{
    public const int Size = 480;
    const int H = 240;

    readonly (float R, float G, float B)[] _palLut = new (float, float, float)[256];
    static readonly (float R, float G, float B)[] _own = [(130, 45, 235), (200, 45, 190), (255, 70, 120), (255, 120, 40), (255, 175, 60)];   // purple to orange
    (float R, float G, float B)[] _stops = [];
    static readonly float[] SinLut = Enumerable.Range(0, 4096).Select(i => MathF.Sin(i * MathF.Tau / 4096)).ToArray();
    static float Sin(float x) => SinLut[(int)(x * (4096 / MathF.Tau)) & 4095];
    (float R, float G, float B) Pal(float u) => _palLut[(int)(Math.Clamp(u, 0, 1) * 255)];

    public Silk() => Use(_own);

    public Palette? Colors
    {
        set
        {
            if (value is not { } p) { Use(_own); return; }
            static (float, float, float) Rgb(SKColor c) => (c.Red, c.Green, c.Blue);
            static (float, float, float) Half(SKColor a, SKColor b) => ((a.Red + b.Red) / 2f, (a.Green + b.Green) / 2f, (a.Blue + b.Blue) / 2f);
            Use([Rgb(p.A), Half(p.A, p.Hot), Rgb(p.Hot), Half(p.Hot, p.B), Rgb(p.B)]);
        }
    }

    void Use((float R, float G, float B)[] stops)
    {
        _stops = stops;
        for (var i = 0; i < 256; i++) _palLut[i] = Grad(i / 255f);
    }

    (float, float, float) Grad(float u)
    {
        u = Math.Clamp(u, 0, 1) * (_stops.Length - 1);
        var i = Math.Min((int)u, _stops.Length - 2);
        var f = u - i;
        var (a, b) = (_stops[i], _stops[i + 1]);
        return (a.R + (b.R - a.R) * f, a.G + (b.G - a.G) * f, a.B + (b.B - a.B) * f);
    }

    SKColor Col(float u, float alpha = 255)
    {
        var c = Grad(u);
        return new SKColor((byte)c.Item1, (byte)c.Item2, (byte)c.Item3, (byte)Math.Clamp(alpha, 0, 255));
    }

    readonly SKBitmap _bg = new(H, H, SKColorType.Bgra8888, SKAlphaType.Opaque);
    readonly SKBitmap _plasma = new(H, H, SKColorType.Bgra8888, SKAlphaType.Opaque);
    readonly byte[] _bgPx = new byte[H * H * 4], _plPx = new byte[H * H * 4];
    readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(Size, Size, SKColorType.Bgra8888, SKAlphaType.Premul));
    readonly SKTypeface _face = SKTypeface.FromFamilyName("Bahnschrift", SKFontStyle.Bold);
    readonly SKTypeface _faceLight = SKTypeface.FromFamilyName("Bahnschrift", SKFontStyle.Normal);

    readonly MemoryStream _jpeg = new(128 * 1024);       // reused for every frame

    // Heat changes the speed, so these positions are summed frame by frame. "t * speed" would move the whole
    // picture on every temperature change, further the longer the tool runs.
    double _flow, _pulse, _lastT;

    static float Heat(double? v, double warm, double hot) =>
        v is null ? 0 : (float)Math.Clamp((v.Value - (warm - 12)) / (hot - warm + 12), 0, 1);

    void Ribbons(float t, float flow)
    {
        const float gain = 0.52f;
        ReadOnlySpan<(float a, float f, float ph, float w, float g, float dir)> layers =
            [(0.35f, 7, 0, 18, 1.0f, 1), (1.35f, 9, 1.7f, 22, .8f, 1), (2.4f, 6, 3.1f, 14, .9f, -1), (3.5f, 11, 4.2f, 30, .55f, -1)];
        Span<float> cos = stackalloc float[4], sin = stackalloc float[4];
        for (var i = 0; i < 4; i++) { cos[i] = MathF.Cos(layers[i].a); sin[i] = MathF.Sin(layers[i].a); }
        var o = 0;
        for (var py = 0; py < H; py++)
        {
            var y = py / (float)H * 2 - 1;
            for (var px = 0; px < H; px++, o += 4)
            {
                var x = px / (float)H * 2 - 1;
                var wx = x + .28f * Sin(3 * y + flow * .45f) + .12f * Sin(7 * y - t * .3f);
                var wy = y + .28f * Sin(3 * x - flow * .35f) + .12f * Sin(6 * x + t * .4f);
                float r = 9, g = 3, b = 20;
                for (var i = 0; i < 4; i++)
                {
                    var l = layers[i];
                    var phi = l.f * (wx * cos[i] + wy * sin[i]) + 2.2f * Sin(2.1f * wy + flow * .5f + l.ph) + flow * .25f * l.dir;
                    var s = Sin(phi) * l.w / 4;
                    var q = s * s * .35f;
                    var line = q > 8 ? 0 : MathF.Exp(-q) * l.g;
                    var hz = 0.5f + 0.5f * Sin(phi * .5f);
                    var amount = (line * .85f + hz * hz * hz * .25f) * gain;
                    var c = Pal(0.5f + 0.5f * Sin(phi * .21f + x * 1.8f + t * .2f));
                    r += c.R * amount; g += c.G * amount; b += c.B * amount;
                }
                var vig = Math.Clamp(1.15f - MathF.Sqrt(x * x + y * y) * .55f, 0, 1);
                _bgPx[o] = (byte)Math.Min(255, b * vig); _bgPx[o + 1] = (byte)Math.Min(255, g * vig);
                _bgPx[o + 2] = (byte)Math.Min(255, r * vig); _bgPx[o + 3] = 255;
            }
        }
        System.Runtime.InteropServices.Marshal.Copy(_bgPx, 0, _bg.GetPixels(), _bgPx.Length);
    }

    void Plasma(float pulse)
    {
        var o = 0;
        for (var py = 0; py < H; py++)
        {
            float y = py * 2;
            for (var px = 0; px < H; px++, o += 4)
            {
                float x = px * 2;
                var u = (Sin(x / 70 + pulse) + Sin(y / 55 - pulse * .8f) + Sin((x + y) / 90 + pulse * .6f)
                         + Sin(MathF.Sqrt((x - 240) * (x - 240) + (y - 240) * (y - 240)) / 60 - pulse)) / 4;
                var c = Pal((0.5f + 0.5f * u - .5f) * 1.5f + .5f);
                _plPx[o] = (byte)c.B; _plPx[o + 1] = (byte)c.G; _plPx[o + 2] = (byte)c.R; _plPx[o + 3] = 255;
            }
        }
        System.Runtime.InteropServices.Marshal.Copy(_plPx, 0, _plasma.GetPixels(), _plPx.Length);
    }

    /// <summary>The returned memory is only valid until the next call.</summary>
    public ReadOnlyMemory<byte> Render(double? cpu, double? liquid, int rotate, float t, int quality)
    {
        var k = Math.Max(Heat(cpu, 65, 85), Heat(liquid, 38, 45));
        var dt = t - _lastT;
        _lastT = t;
        _flow += dt * (1 + k);
        _pulse += dt * (0.35 + 0.9 * k);
        Ribbons(t, (float)_flow);
        Plasma((float)_pulse);
        var c = _surface.Canvas;
        c.Save();
        if (rotate != 0) c.RotateDegrees(-rotate, Size / 2f, Size / 2f);
        var cubic = new SKSamplingOptions(SKCubicResampler.Mitchell);
        using (var px = _bg.PeekPixels()) using (var bg = SKImage.FromPixels(px)) c.DrawImage(bg, new SKRect(0, 0, Size, Size), cubic);

        using var plPx = _plasma.PeekPixels();
        using var plImg = SKImage.FromPixels(plPx);
        using var plasma = plImg.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, cubic, SKMatrix.CreateScale(2, 2));
        var inv = CultureInfo.InvariantCulture;
        Digits(c, cpu?.ToString("0", inv) ?? "--", 200, 164, plasma, t);
        Title(c, "CPU", 240, 56, t);
        Digits(c, liquid?.ToString("0.0", inv) ?? "--", 150, 340, plasma, t);
        Title(c, "LIQUID", 240, 252, t);
        c.Restore();

        c.Flush();
        _jpeg.SetLength(0);
        using var frame = _surface.PeekPixels();            // no snapshot copy
        frame.Encode(_jpeg, SKEncodedImageFormat.Jpeg, quality);
        return _jpeg.GetBuffer().AsMemory(0, (int)_jpeg.Length);
    }

    static float Middle(SKFont f, float cy) => cy - (f.Metrics.Ascent + f.Metrics.Descent) / 2;

    void Digits(SKCanvas c, string txt, float size, float cy, SKShader plasma, float t)
    {
        using var f = new SKFont(_face, size) { Edging = SKFontEdging.Antialias };
        using var fu = new SKFont(_face, (int)(size * .34f)) { Edging = SKFontEdging.Antialias };
        var gap = size * .05f;
        var uw = fu.MeasureText("°C");
        var w = f.MeasureText(txt);
        var x0 = 240 - (gap + uw) / 2;
        using var digits = f.GetTextPath(txt, new SKPoint(x0 - w / 2, Middle(f, cy)));
        using var unit = fu.GetTextPath("°C", new SKPoint(x0 + w / 2 + gap, cy - size * .36f - fu.Metrics.Ascent));

        using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 14);
        using var pad = new SKPaint { Color = new SKColor(6, 0, 14, 140), MaskFilter = blur, IsAntialias = true };
        using var glow = new SKPaint { Shader = plasma, Color = SKColors.White.WithAlpha((byte)(255 * (.75 + .25 * Math.Sin(t * 3)))), MaskFilter = blur, IsAntialias = true };
        using var outline = new SKPaint { Color = new SKColor(10, 0, 20, 235), Style = SKPaintStyle.StrokeAndFill, StrokeWidth = 10, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true };
        using var fill = new SKPaint { Shader = plasma, IsAntialias = true };
        foreach (var paint in new[] { pad, glow, outline, fill })
        {
            c.DrawPath(digits, paint);
            c.DrawPath(unit, paint);
        }
    }

    static SKPoint PathPoint(SKPoint[] p, float s)
    {
        var total = 0f;
        for (var i = 0; i < p.Length - 1; i++) total += SKPoint.Distance(p[i], p[i + 1]);
        s = (s - MathF.Floor(s)) * total;
        for (var i = 0; i < p.Length - 1; i++)
        {
            var len = SKPoint.Distance(p[i], p[i + 1]);
            if (s <= len) return new SKPoint(p[i].X + (p[i + 1].X - p[i].X) * s / len, p[i].Y + (p[i + 1].Y - p[i].Y) * s / len);
            s -= len;
        }
        return p[^1];
    }

    /// <summary>circuit board with travelling pulses (CPU) / droplet with ripples, waves and bubbles (LIQUID)</summary>
    void Title(SKCanvas canvas, string label, float cx, float cy, float t)
    {
        using var rec = new SKPictureRecorder();
        var c = rec.BeginRecording(new SKRect(0, cy - 42, Size, cy + 42));
        using var p = new SKPaint { IsAntialias = true };
        void Fill(SKColor col) { p.Style = SKPaintStyle.Fill; p.Color = col; }
        void Stroke(SKColor col, float w) { p.Style = SKPaintStyle.Stroke; p.Color = col; p.StrokeWidth = w; p.StrokeCap = SKStrokeCap.Round; }
        void Ring(float x, float y, float rx, float ry, SKColor col, float w) { Stroke(col, w); c.DrawOval(x, y, rx, ry, p); }
        void Rect(float x0, float y0, float x1, float y1) => c.DrawRect(new SKRect(x0, y0, x1, y1), p);

        using var f = new SKFont(_faceLight, 37) { Edging = SKFontEdging.Antialias };
        const float sp = 6;
        var tw = label.Sum(ch => f.MeasureText(ch.ToString()) + sp) - sp;
        var gw = 50 + tw;
        var gx0 = cx - gw / 2;

        if (label == "CPU")
        {
            var ccx = gx0 + 21;
            float sl = gx0 - 8, sr = gx0 + gw + 8;
            SKPoint[][] paths =
            [
                [new(sl, cy), new(sl - 22, cy), new(sl - 36, cy + 13), new(sl - 58, cy + 13)],
                [new(sr, cy), new(sr + 22, cy), new(sr + 36, cy + 13), new(sr + 58, cy + 13)]
            ];
            for (var pi = 0; pi < 2; pi++)
            {
                var path = paths[pi];
                Stroke(Col(.5f, 90), 3);
                for (var i = 0; i < path.Length - 1; i++) c.DrawLine(path[i], path[i + 1], p);
                Ring(path[^1].X, path[^1].Y, 5, 5, Col(pi == 1 ? .9f : .1f, 200), 2.2f);
                for (var j = 0; j < 3; j++)
                {
                    var ph = (t * .55f + j / 3f + pi * .17f) % 1f;
                    for (var tail = 0; tail < 7; tail++)
                    {
                        Fill(Col((ph + j * .3f) % 1, 255 * (1 - tail / 7f) * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * ph)), .6f)));
                        c.DrawCircle(PathPoint(path, ph - tail * .018f), 4.4f - tail * .4f, p);
                    }
                }
            }
            var pulse = .5f + .5f * MathF.Sin(t * 3.2f);
            Fill(new SKColor(14, 0, 28, 230)); c.DrawRoundRect(new SKRect(ccx - 14, cy - 14, ccx + 14, cy + 14), 4, 4, p);
            Stroke(Col(.6f), 3); c.DrawRoundRect(new SKRect(ccx - 12.5f, cy - 12.5f, ccx + 12.5f, cy + 12.5f), 3, 3, p);
            Fill(Col(.2f + .7f * pulse, 160 + 95 * pulse)); Rect(ccx - 6.5f, cy - 6.5f, ccx + 6.5f, cy + 6.5f);
            float[] pins = [-8, 0, 8];
            for (var i = 0; i < 3; i++)
                for (var side = 0; side < 4; side++)
                {
                    var q = pins[i];
                    var b = MathF.Max(0, MathF.Sin(t * 4 - i * .9f - side * 1.3f));
                    Fill(Col(.4f + .5f * b, 110 + 145 * b));
                    if (side == 0) Rect(ccx + q - 1.5f, cy - 22, ccx + q + 1.5f, cy - 14);
                    if (side == 1) Rect(ccx + q - 1.5f, cy + 14, ccx + q + 1.5f, cy + 22);
                    if (side == 2) Rect(ccx - 22, cy + q - 1.5f, ccx - 14, cy + q + 1.5f);
                    if (side == 3) Rect(ccx + 14, cy + q - 1.5f, ccx + 22, cy + q + 1.5f);
                }
        }
        else
        {
            var dcx = gx0 + 15;
            for (var r = 0; r < 3; r++)
            {
                var ph = (t * .6f + r / 3f) % 1f;
                Ring(dcx, cy + 18, 6 + 30 * ph, 2 + 8 * ph, Col(.3f + .5f * ph, 200 * (1 - ph)), 1.5f);
            }
            var dy = cy + 1.5f * MathF.Sin(t * 2.4f);
            Fill(Col(.15f));
            using (var drop = SKPath.ParseSvgPathData(FormattableString.Invariant($"M {dcx} {dy - 19} L {dcx - 11} {dy + 1} L {dcx + 11} {dy + 1} Z")))
                c.DrawPath(drop, p);
            c.DrawOval(new SKRect(dcx - 12, dy - 4, dcx + 12, dy + 20), p);
            Fill(new SKColor(255, 255, 255, 190)); c.DrawOval(new SKRect(dcx - 7, dy + 3, dcx - 3, dy + 11), p);
            for (var side = -1; side <= 1; side += 2)
            {
                var sx = side < 0 ? gx0 - 8 : gx0 + gw + 8;
                const int n = 90;
                SKPoint Wave(int i)
                {
                    var u = i / (float)n;
                    return new SKPoint(sx + side * u * 125, cy + 9 * MathF.Pow(1 - u, .7f) * MathF.Sin(u * 14 - t * 3.2f * side) + 1);
                }
                for (var i = 0; i < n; i++)
                {
                    var seg = i / 6 * 6;
                    Stroke(Col(.1f + .8f * (side > 0 ? seg / (float)n : 1 - seg / (float)n), 255 * MathF.Pow(1 - seg / (float)n, .7f)), 3.6f);
                    c.DrawLine(Wave(i), Wave(i + 1), p);
                }
                for (var b = 0; b < 4; b++)
                {
                    var ph = (t * .45f + b * .26f + (side > 0 ? .1f : 0)) % 1f;
                    var rad = 4.5f * (1 - ph * .4f);
                    Ring(sx + side * (16 + b * 26) + 3 * MathF.Sin(t * 2 + b), cy - 2 - ph * 24, rad, rad, Col(.5f + .1f * b, 230 * (1 - ph)), 1.8f);
                }
            }
        }

        var tx = gx0 + 50;
        var baseline = Middle(f, cy + 1);
        foreach (var ch in label)
        {
            var s = ch.ToString();
            Stroke(new SKColor(10, 0, 20), 3); c.DrawText(s, tx, baseline, SKTextAlign.Left, f, p);
            Fill(new SKColor(255, 250, 255)); c.DrawText(s, tx, baseline, SKTextAlign.Left, f, p);
            tx += f.MeasureText(s) + sp;
        }

        using var picture = rec.EndRecording();
        using var blur = SKImageFilter.CreateBlur(5, 5);
        // one blurred pass with stronger alpha instead of two: looks alike, costs half
        using var boost = SKColorFilter.CreateColorMatrix([1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1.8f, 0]);
        using var boosted = SKImageFilter.CreateColorFilter(boost, blur);
        using var glow = new SKPaint { ImageFilter = boosted };
        canvas.DrawPicture(picture, glow);
        canvas.DrawPicture(picture);
    }

    public void Dispose()
    {
        _bg.Dispose(); _plasma.Dispose(); _surface.Dispose(); _face.Dispose(); _faceLight.Dispose();
    }
}
