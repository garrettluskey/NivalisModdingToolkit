using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NivalisModdingToolkit;

// The Modules tab's per-feature Settings buttons and the modal popup that edits a loaded module's numeric settings.
internal sealed partial class ModulesMenu
{
    private readonly List<(Button Button, string Id)> settingsButtons = new();
    private readonly List<Button> popupButtons = new();
    private readonly List<(Selectable Control, bool Enabled)> blockedControls = new();
    private GameObject? popup;
    private GameObject? previousSelection;
    private IModuleSettings? popupProvider;
    private string? popupModule;

    // Builds one feature row: its switch plus a Settings button that is enabled while the module exposes settings.
    private Toggle FeatureRow(GameObject template, Button buttonTemplate, Transform parent, string id, string label, Action<bool> changed)
    {
        var wrapper = new GameObject(label + " row", new[] { Il2CppType.Of<RectTransform>() });
        wrapper.transform.SetParent(parent, false);
        var layout = wrapper.AddComponent<LayoutElement>();
        layout.preferredHeight = 70;
        var toggle = Row(template, wrapper.transform, label, changed);
        var rect = toggle.transform.Cast<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0, 0.5f);
        rect.pivot = new Vector2(0, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(700, 70);
        var buttonObject = Object.Instantiate(buttonTemplate.gameObject, staging!.transform);
        buttonObject.name = label + " Settings";
        var button = CreateButton(buttonObject.GetComponent<Button>(), "Settings", () => OpenSettingsPopup(id, label, buttonTemplate));
        buttonObject.transform.SetParent(wrapper.transform, false);
        Place(buttonObject, new Vector2(395, 0), new Vector2(180, 48));
        buttonObject.SetActive(true);
        button.interactable = settingsFor(id) != null;
        settingsButtons.Add((button, id));
        return toggle;
    }

    // Leaves a still-valid popup alone; otherwise closes a stale popup and refreshes which Settings buttons are enabled.
    private void UpdateSettingsPopup()
    {
        if (popupModule != null && !PopupIsStale()) return;
        if (popupModule != null) CloseSettingsPopup();
        foreach (var (button, id) in settingsButtons)
            if (button != null) button.interactable = settingsFor(id) != null;
    }

    // Tells whether the open popup must close: it is gone, Settings or the Modules tab is hidden, or its module was reloaded.
    private bool PopupIsStale() =>
        popup == null || controller == null || !controller.parentPanel.IsVisible || panel == null || !panel.IsVisible
        || !ReferenceEquals(popupProvider, settingsFor(popupModule!));

    // Opens a modal editor for one module's settings that blocks the tab behind it; edits apply only on Apply.
    private void OpenSettingsPopup(string id, string title, Button template)
    {
        CloseSettingsPopup();
        var provider = settingsFor(id);
        if (provider == null) return;
        try
        {
            var descriptors = provider.ReadSettings();
            var values = descriptors.ToDictionary(setting => setting.Id, setting => setting.Value);
            popupProvider = provider;
            popupModule = id;
            BlockBackgroundControls();
            var (frame, height) = CreatePopupFrame(title, descriptors.Count);
            for (int row = 0; row < descriptors.Count; row++)
                AddSettingRow(frame, template, descriptors[row], values, height / 2 - 120 - row * 75);
            AddPopupActions(frame, template, provider, id, title, values, height);
        }
        catch (Exception error) { CloseSettingsPopup(); log($"Could not open {title} settings: {error}"); }
    }

    // Remembers the focused control and disables every Settings control behind the popup (restored on close).
    private void BlockBackgroundControls()
    {
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        foreach (var control in controller!.parentPanel.GetComponentsInChildren<Selectable>(true))
        {
            blockedControls.Add((control, control.interactable));
            control.interactable = false;
        }
    }

    // Creates the dimmed full-panel backdrop and the titled frame sized for the given number of setting rows.
    private (GameObject Frame, float Height) CreatePopupFrame(string title, int rows)
    {
        popup = new GameObject("Module settings popup", new[] { Il2CppType.Of<RectTransform>() });
        popup.transform.SetParent(controller!.parentPanel.transform, false);
        var root = popup.transform.Cast<RectTransform>();
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        popup.AddComponent<Image>().color = new Color(0, 0, 0, 0.85f);
        var frame = new GameObject(title + " settings", new[] { Il2CppType.Of<RectTransform>() });
        frame.transform.SetParent(popup.transform, false);
        float height = 240 + rows * 75;
        Place(frame, Vector2.zero, new Vector2(820, height));
        frame.AddComponent<Image>().color = new Color(0.12f, 0.11f, 0.10f, 1);
        Label(frame.transform, settingsText, title + " Settings", new Vector2(0, height / 2 - 45), new Vector2(740, 50));
        return (frame, height);
    }

    // Adds one numeric setting row: its label, pending value and step buttons that stay within its limits.
    private void AddSettingRow(GameObject frame, Button template, NumberSetting setting, Dictionary<string, float> values, float y)
    {
        Label(frame.transform, settingsText, setting.Label, new Vector2(-190, y), new Vector2(340, 50));
        var valueText = Label(frame.transform, settingsText, "", new Vector2(160, y), new Vector2(160, 50));
        Button? decrease = null, increase = null;
        // Shows this setting's pending value and disables the step buttons at its limits.
        void Refresh()
        {
            valueText.text = $"{values[setting.Id]:0.#} {setting.Unit}";
            decrease!.interactable = values[setting.Id] > setting.Minimum;
            increase!.interactable = values[setting.Id] < setting.Maximum;
        }
        decrease = PopupButton(template, frame.transform, setting.Label + " decrease", "−", new Vector2(40, y), new Vector2(60, 48), () =>
        { values[setting.Id] = Math.Max(setting.Minimum, values[setting.Id] - setting.Step); Refresh(); });
        increase = PopupButton(template, frame.transform, setting.Label + " increase", "+", new Vector2(280, y), new Vector2(60, 48), () =>
        { values[setting.Id] = Math.Min(setting.Maximum, values[setting.Id] + setting.Step); Refresh(); });
        Refresh();
    }

    // Adds the status line, Apply (re-checks the module is still loaded, then saves) and Cancel, and focuses Cancel.
    private void AddPopupActions(GameObject frame, Button template, IModuleSettings provider, string id, string title, Dictionary<string, float> values, float height)
    {
        var status = Label(frame.transform, settingsText, "", new Vector2(0, -height / 2 + 100), new Vector2(740, 48));
        status.fontSize = 18;
        PopupButton(template, frame.transform, "Module settings Apply", "Apply", new Vector2(130, -height / 2 + 45), new Vector2(210, 48), () =>
        {
            if (!ReferenceEquals(provider, settingsFor(id))) { CloseSettingsPopup(); return; }
            try { provider.ApplySettings(values); CloseSettingsPopup(); }
            catch (Exception error) { status.text = "Could not save settings. See log."; log($"{title} settings were not applied: {error}"); }
        });
        var cancel = PopupButton(template, frame.transform, "Module settings Cancel", "Cancel", new Vector2(-130, -height / 2 + 45), new Vector2(210, 48), CloseSettingsPopup);
        EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
    }

    // Adds a popup button cloned from the native template and tracks it for cleanup when the popup closes.
    private Button PopupButton(Button template, Transform parent, string name, string text, Vector2 position, Vector2 size, Action action)
    {
        var obj = Object.Instantiate(template.gameObject, parent);
        obj.name = name;
        var button = CreateButton(obj.GetComponent<Button>(), text, action);
        button.interactable = true;
        Place(obj, position, size);
        obj.SetActive(true);
        popupButtons.Add(button);
        return button;
    }

    // Creates a centred, non-interactive text label styled from a native settings label.
    private static TMP_Text Label(Transform parent, TMP_Text template, string text, Vector2 position, Vector2 size)
    {
        var obj = new GameObject(text.Length == 0 ? "Setting value" : text, new[] { Il2CppType.Of<RectTransform>() });
        obj.transform.SetParent(parent, false);
        Place(obj, position, size);
        var label = obj.AddComponent<TextMeshProUGUI>();
        label.font = template.font;
        label.fontSize = 26;
        label.color = template.color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    // Centre-anchors an object at the given offset and size.
    private static void Place(GameObject obj, Vector2 position, Vector2 size)
    {
        var rect = obj.transform.Cast<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    // Destroys the popup and its listeners, re-enables the blocked controls and restores the previous selection.
    private void CloseSettingsPopup()
    {
        foreach (var button in popupButtons)
        {
            if (button == null) continue;
            button.onClick.RemoveAllListeners();
            buttons.Remove(button);
        }
        popupButtons.Clear();
        if (popup != null) { popup.SetActive(false); Object.Destroy(popup); }
        popup = null; popupProvider = null; popupModule = null;
        foreach (var (control, enabled) in blockedControls) if (control != null) control.interactable = enabled;
        blockedControls.Clear();
        if (previousSelection != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(previousSelection);
        previousSelection = null;
    }
}
