namespace TtDisplay;

/// <summary>A look of the display. Draws one finished, rotated frame as JPEG.</summary>
interface IDesign : IDisposable
{
    /// <summary>Colour variant; null = the design's own colours. Set on the drawing thread.</summary>
    Palette? Colors { set; }

    /// <summary>The returned memory is only valid until the next call.</summary>
    ReadOnlyMemory<byte> Render(double? cpu, double? liquid, int rotate, float t, int quality);
}

static class Designs
{
    /// <summary>Id is what the settings file stores; the first entry is the default.</summary>
    public static readonly (string Id, string Name, Func<IDesign> Create)[] All =
    [
        ("silk", "Silk - flowing ribbons", () => new Silk()),
        ("gauge", "Gauge - CPU temperature", () => new Gauge()),
        ("dial", "Dial - needle", () => new Dial()),
        ("arcs", "Arcs - CPU and liquid", () => new Arcs()),
        ("bars", "Bars - rising", () => new Bars()),
        ("gif", "Animated GIF with temperatures", () => new GifInfo()),
        ("reactor", "Reactor - arc rings", () => new Reactor()),
        ("aquarium", "Aquarium - water level = liquid", () => new Aquarium()),
        ("synthwave", "Synthwave - sunset drive", () => new Synthwave()),
        ("warp", "Warp - starfield", () => new Warp()),
        ("pulse", "Pulse - heart monitor", () => new Pulse()),
        ("christmas", "Christmas - lights and reindeer", () => new Christmas()),
        ("halo", "Halo - ring of light", () => new Halo()),
        ("orbit", "Orbit - two lights chasing", () => new Orbit()),
        ("loop", "Loop - one light", () => new Loop()),
    ];

    public static (string Id, string Name, Func<IDesign> Create) Find(string? id)
    {
        foreach (var d in All) if (d.Id == id) return d;
        return All[0];
    }
}
