namespace NivalisModdingToolkit;

// Describes one numeric module setting and its current value for the base runtime's settings popup.
// Descriptors and values cross contexts; native UI stays owned by the base runtime.
public sealed record NumberSetting(string Id, string Label, string Unit, float Value, float Minimum, float Maximum, float Step);

// Implemented by modules whose numeric settings can be edited from the native Modules tab.
public interface IModuleSettings
{
    // Reports every editable setting with its current value.
    IReadOnlyList<NumberSetting> ReadSettings();

    // Validate and persist all values before changing active behavior.
    void ApplySettings(IReadOnlyDictionary<string, float> values);
}
