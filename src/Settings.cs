namespace TtDisplay;

/// <summary>What the dialog and the running tool share: the chosen design, a stop request, "I am running".</summary>
static class Settings
{
    static readonly string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ttdisplay", "design.txt");

    static readonly string Stop_ = Path.Combine(Path.GetDirectoryName(File_)!, "stop");
    const string Running_ = @"Local\ttdisplay-running";

    /// <summary>Held by the running tool for as long as it lives.</summary>
    public static Mutex MarkRunning() => new(false, Running_);

    public static bool IsRunning
    {
        get
        {
            try
            {
                if (!Mutex.TryOpenExisting(Running_, out var m)) return false;
                m.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException) { return true; }     // exists, owned by the elevated tool
        }
    }

    /// <summary>A file, so that the dialog can stop the elevated tool without admin rights.</summary>
    public static void RequestStop()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Stop_)!);
        File.WriteAllText(Stop_, "");
    }

    /// <summary>True once per request.</summary>
    public static bool TakeStopRequest()
    {
        if (!File.Exists(Stop_)) return false;
        try { File.Delete(Stop_); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return true;
    }

    /// <summary>Picture of the "gif" design.</summary>
    public static string GifFile => Path.Combine(Path.GetDirectoryName(File_)!, "background.gif");

    static readonly string Colors_ = Path.Combine(Path.GetDirectoryName(File_)!, "colors.txt");

    /// <summary>Colour variant id, see Palettes.</summary>
    public static string? Colors
    {
        get
        {
            try { return File.ReadAllText(Colors_).Trim(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
        set
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Colors_)!);
            File.WriteAllText(Colors_, value);
        }
    }

    /// <summary>Before there was a colour choice, Silk was three designs: keep what the user had chosen.</summary>
    public static void Migrate()
    {
        var old = Design;
        if (old is not ("purple" or "ocean" or "ember")) return;
        if (old != "purple") Colors = old;
        Design = "silk";
    }

    public static string? Design
    {
        get
        {
            try { return File.ReadAllText(File_).Trim(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
        set
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
            File.WriteAllText(File_, value);
        }
    }
}
