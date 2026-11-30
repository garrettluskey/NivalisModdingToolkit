namespace NivalisModdingToolkit.Tests;

// How module switches compare, reset to defaults and persist in modules.json.
public sealed class ModuleSwitchesTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "nmt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> log = new();

    // The settings file path inside this test's own temporary folder.
    private string SettingsPath => Path.Combine(folder, "config", ModuleSwitches.FileName);

    // Builds an accepted module with the given id and default switch.
    private static ModuleInfo Module(string id, bool enabled) =>
        new($"{id}.module", new ToolkitModuleMetadata(id, id.ToUpperInvariant(), ToolkitContract.Version, enabled));

    // Only effective switches count as changes: an explicit entry equal to the default is not one, a flipped switch is,
    // and switches of modules that are not installed are ignored.
    [Fact]
    public void AnyChangedComparesEffectiveSwitches()
    {
        var modules = new[] { Module("api", true), Module("noclip", false) };
        var applied = new ModuleSwitches();
        Assert.False(ModuleInfo.AnyChanged(modules, applied.With("API", true).With("noclip", false), applied));
        Assert.False(ModuleInfo.AnyChanged(modules, applied.With("someone.else", true), applied));
        Assert.True(ModuleInfo.AnyChanged(modules, applied.With("noclip", true), applied));
        Assert.True(ModuleInfo.AnyChanged(modules, applied, applied.With("Api", false)));
    }

    // Restoring defaults drops the given modules' switches (case-insensitively) and keeps every other entry.
    [Fact]
    public void RestoringDefaultsResetsOnlyTheGivenModules()
    {
        var switches = new ModuleSwitches().With("api", false).With("noclip", true).With("someone.else", true);
        var restored = switches.WithDefaults(new[] { "API", "noclip" });
        Assert.True(restored.IsOn("api", true));
        Assert.False(restored.IsOn("noclip", false));
        Assert.True(restored.IsOn("someone.else", false));
        Assert.False(switches.IsOn("api", true));
    }

    // A missing file silently falls back to defaults; a corrupt one does too, and is logged once.
    [Fact]
    public void MissingOrCorruptSettingsFallBackToDefaults()
    {
        var missing = ModuleSwitches.Load(SettingsPath, log.Add);
        Assert.True(missing.IsOn("inspector", true));
        Assert.False(missing.IsOn("noclip", false));
        Assert.Empty(log);
        WriteSettings("{ not json");
        var corrupt = ModuleSwitches.Load(SettingsPath, log.Add);
        Assert.True(corrupt.IsOn("inspector", true));
        Assert.False(corrupt.IsOn("noclip", false));
        Assert.Single(log);
    }

    // Switches survive a save/load round trip with case-insensitive ids, including entries for modules that are not
    // installed; ids without an entry keep their default.
    [Fact]
    public void SettingsRoundTripWithCaseInsensitiveIds()
    {
        new ModuleSwitches().With("inspector", false).With("someone.else", true).Save(SettingsPath);
        var loaded = ModuleSwitches.Load(SettingsPath, log.Add);
        Assert.False(loaded.IsOn("inspector", true));
        Assert.True(loaded.IsOn("SOMEONE.ELSE", false));
        Assert.False(loaded.IsOn("noclip", false));
        Assert.Empty(log);
    }

    // The pre-discovery file format's keys map to the built-in module ids.
    [Fact]
    public void LegacyKeysMapToBuiltInIds()
    {
        WriteSettings("{ \"Inspector\": false, \"Api\": false, \"Greeting\": false, \"SceneEditor\": true, \"NoClip\": true }");
        var legacy = ModuleSwitches.Load(SettingsPath, log.Add);
        Assert.False(legacy.IsOn("inspector", true));
        Assert.False(legacy.IsOn("api", true));
        Assert.False(legacy.IsOn("greeting", true));
        Assert.True(legacy.IsOn("sceneeditor", false));
        Assert.True(legacy.IsOn("noclip", false));
    }

    // Writes raw text as the settings file, creating its folder.
    private void WriteSettings(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, json);
    }

    // Removes this test's temporary folder.
    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
