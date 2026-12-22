using System.Reflection;

namespace TtDisplay;

static class App
{
    /// <summary>Semantic version, set in ttdisplay.csproj.</summary>
    public static readonly string Version =
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
}
