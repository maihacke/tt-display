using SkiaSharp;

namespace TtDisplay;

/// <summary>Colour variant of a design: two main colours and one for "hot". None = the design's own colours.</summary>
sealed record Palette(SKColor A, SKColor B, SKColor Hot);

static class Palettes
{
    /// <summary>Id is what the settings file stores; the first entry is the default.</summary>
    public static readonly (string Id, string Name)[] All =
    [
        ("original", "Design default"),
        ("purple", "Purple and orange"),
        ("violet", "Purple only"),
        ("ocean", "Ocean blue"),
        ("ember", "Ember red"),
        ("green", "Toxic green"),
    ];

    public static string Find(string? id) => Array.Exists(All, p => p.Id == id) ? id! : All[0].Id;

    public static Palette? Resolve(string id) => id switch
    {
        "purple" => new(new(150, 75, 245), new(255, 135, 40), new(255, 65, 120)),
        "violet" => new(new(150, 75, 245), new(215, 140, 255), new(225, 90, 255)),
        "ocean" => new(new(30, 120, 240), new(40, 225, 205), new(160, 255, 215)),
        "ember" => new(new(235, 30, 35), new(255, 150, 25), new(255, 220, 80)),
        "green" => new(new(40, 230, 110), new(190, 255, 40), new(255, 215, 40)),
        _ => null,
    };
}
