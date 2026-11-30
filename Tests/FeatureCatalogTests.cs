namespace NivalisModdingToolkit.Tests;

// Which features the runtime offers for a given set of installed module files, and how their switches persist.
public sealed class FeatureCatalogTests
{
    private static readonly string[] Release =
        { "NpcInspector.Feature.module", "LocalApi.Feature.module", "SceneObjectEditor.Feature.module", "NoClip.Feature.module" };

    // The release omits Click-to-Hello: it gets no slot or row, and the rest keep catalog (Update) order.
    [Fact]
    public void OnlyInstalledModulesAreOffered()
    {
        var installed = FeatureCatalog.Installed(Release.Contains);
        Assert.Equal(new[] { "inspector", "api", "editor", "noclip" }, installed.Select(feature => feature.Id));
        Assert.Empty(FeatureCatalog.Installed(_ => false));
    }

    // Each feature's switch reads and writes only its own setting.
    [Fact]
    public void EachSwitchTogglesOnlyItsOwnSetting()
    {
        var defaults = new FeatureSettings();
        foreach (var feature in FeatureCatalog.All)
        {
            var flipped = feature.With(defaults, !feature.IsOn(defaults));
            Assert.NotEqual(feature.IsOn(defaults), feature.IsOn(flipped));
            Assert.All(FeatureCatalog.All.Where(other => other != feature), other => Assert.Equal(other.IsOn(defaults), other.IsOn(flipped)));
        }
    }

    // The editor must update before Click-to-Hello so its pointer request is in place when greetings read the mouse.
    [Fact]
    public void EditorUpdatesBeforeGreeting()
    {
        var ids = FeatureCatalog.All.Select(feature => feature.Id).ToList();
        Assert.True(ids.IndexOf("editor") < ids.IndexOf("greeting"));
    }

    // Switches survive a save/load round trip; missing or corrupt files fall back to the defaults.
    [Fact]
    public void SettingsRoundTripAndFallBackToDefaults()
    {
        string folder = Path.Combine(Path.GetTempPath(), "nmt-tests-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "config", FeatureSettings.FileName);
        var log = new List<string>();
        try
        {
            Assert.Equal(new FeatureSettings(), FeatureSettings.Load(path, log.Add));
            var custom = new FeatureSettings(Inspector: false, NoClip: true);
            custom.Save(path);
            Assert.Equal(custom, FeatureSettings.Load(path, log.Add));
            File.WriteAllText(path, "{ not json");
            Assert.Equal(new FeatureSettings(), FeatureSettings.Load(path, log.Add));
            Assert.Single(log);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
