using NivalisModdingToolkit;

// Default Order 0: must run after the scene editor (Order -1), whose pointer/pause request must be in place before this
// module reads the mouse. The id is the saved-settings key in modules.json; do not rename it.
[assembly: ToolkitModule("greeting", "Click-to-Hello", ToolkitContract.Version, EnabledByDefault = true)]

namespace NivalisModdingToolkit;

// Click-to-Hello feature entry: greetings plus session-only playback of deployed mod quests in the dialogue menu.
public sealed class GreetingModule : IFeatureModule, IModuleSettings
{
    private GreetingSettings settings = new();
    private static string SettingsPath => ToolkitPaths.Config("click-to-hello.json");
    private ModuleServices services = null!;
    private ClickGreeting greeting = null!;

    // Receives the host services (overlay state) before Initialize.
    public void Configure(ModuleServices services) => this.services = services;

    // Loads settings and composes the feature; the native dialogue menu, speaker hold and name-tag marker are injected.
    public void Initialize(Action<string> log, string? state)
    {
        settings = GreetingSettings.Load(SettingsPath, log);
        greeting = new ClickGreeting(log, () => settings, state, new NativeDialogueMenu(log), new NativeSpeakerHold(log), new NativeQuestMarker(log));
    }

    // Current values for the Modules settings popup.
    public IReadOnlyList<NumberSetting> ReadSettings() => new[] {
        new NumberSetting("range", "Click range", "m", settings.Range, 1, 20, 1),
        new NumberSetting("duration", "Bubble duration", "s", settings.Duration, 1, 10, 1)
    };

    // Saves and applies values from the settings popup.
    public void ApplySettings(IReadOnlyDictionary<string, float> values)
    {
        var updated = GreetingSettings.FromValues(values);
        updated.Save(SettingsPath);
        settings = updated;
    }

    // Hotreload state: session quest progress.
    public string? CaptureState() => greeting?.CaptureState();

    // Per-frame work.
    public void Update() => greeting.Update(services.OverlayOpen);

    // No IMGUI.
    public void OnGUI() { }

    // Closes anything this instance shows (menu, bubble, markers) and withdraws its status.
    public void Dispose() => greeting?.Dispose();
}
