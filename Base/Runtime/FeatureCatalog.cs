namespace NivalisModdingToolkit;

// One hotloaded feature: its module file, Modules-tab label and switch in FeatureSettings.
internal sealed record FeatureDescriptor(string Id, string Label, string FileName,
    Func<FeatureSettings, bool> IsOn, Func<FeatureSettings, bool, FeatureSettings> With);

// Every feature the runtime knows, in Update order; a release ships only some of their module files.
internal static class FeatureCatalog
{
    public static readonly FeatureDescriptor[] All =
    {
        new("inspector", "NPC Inspector", "NpcInspector.Feature.module", s => s.Inspector, (s, on) => s with { Inspector = on }),
        new("api", "Local API", "LocalApi.Feature.module", s => s.Api, (s, on) => s with { Api = on }),
        // The editor establishes its pointer/pause request before Click-to-Hello reads mouse input.
        new("editor", "Scene Object Editor (F6)", "SceneObjectEditor.Feature.module", s => s.SceneEditor, (s, on) => s with { SceneEditor = on }),
        new("greeting", "Click-to-Hello", "ClickToHello.Feature.module", s => s.Greeting, (s, on) => s with { Greeting = on }),
        new("noclip", "No-clip (F5)", "NoClip.Feature.module", s => s.NoClip, (s, on) => s with { NoClip = on }),
    };

    // The features whose module file exists, in catalog order; a release ships only some of them.
    public static FeatureDescriptor[] Installed(Func<string, bool> moduleExists) =>
        All.Where(feature => moduleExists(feature.FileName)).ToArray();
}
