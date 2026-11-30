using BepInEx;

namespace NivalisModdingToolkit;

// Where the toolkit's modules, data and settings live, wherever a mod manager installed the host.
public static class ToolkitPaths
{
    public const string Name = "NivalisModdingToolkit";
    // The hotloaded coordinator, next to the feature modules; it is not a feature itself.
    public const string RuntimeFileName = "NivalisModdingToolkit.Runtime.module";

    // Hotloaded modules ship next to the host as *.module, so BepInEx (which loads *.dll) never loads them itself.
    public static string Modules { get; } = Path.Combine(HostDirectory(), "modules");

    // BepInEx/plugins, where other mods' packages (and their *.module files) are installed.
    public static string Plugins => Paths.PluginPath;

    // Reports, screenshots and deployed quest specs.
    public static string Data => Path.Combine(Paths.BepInExRootPath, Name);

    // A settings file under BepInEx/config/NivalisModdingToolkit.
    public static string Config(string fileName) => Path.Combine(Paths.ConfigPath, Name, fileName);

    // The folder the host DLL was loaded from; falls back to the conventional plugin folder.
    private static string HostDirectory()
    {
        string location = typeof(ToolkitPaths).Assembly.Location;
        if (string.IsNullOrEmpty(location)) return Path.Combine(Paths.PluginPath, Name);
        return Path.GetDirectoryName(location)!;
    }
}
