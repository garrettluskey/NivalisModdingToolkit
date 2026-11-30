using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Nivalis;
using Nivalis.Localization;
using Nivalis.UI.Concrete;
using Nivalis.UI.InGameMenu;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NivalisModdingToolkit;

// The native Settings "Modules" tab: one switch (and Settings button) per discovered module, applied together.
internal sealed partial class ModulesMenu : IDisposable
{
    private readonly ModuleInfo[] features;
    private readonly Func<ModuleSwitches> read;
    private readonly Action<ModuleSwitches> apply;
    private readonly Action<string> log;
    private readonly Func<string, IModuleSettings?> settingsFor;
    private ModuleSwitches draft = new();
    private WindowToggleController? controller;
    private Il2CppReferenceArray<Toggle>? originalToggles;
    private Il2CppReferenceArray<UISubPanel>? originalPanels;
    private int originalEventCount;
    private GameObject? staging;
    private GameObject? tabObject;
    private GameObject? panelObject;
    private UISubPanel? panel;
    private TMP_Text settingsText = null!;
    private readonly List<Toggle> toggles = new();
    private readonly List<Button> buttons = new();
    private readonly Dictionary<string, Toggle> featureToggles = new();
    private Button? applyButton, resetButton;
    private float nextAttempt;
    private bool failed;

    // Prepares the tab for the given modules; installation waits for the native Settings panel.
    public ModulesMenu(ModuleInfo[] features, Func<ModuleSwitches> read, Action<ModuleSwitches> apply, Action<string> log, Func<string, IModuleSettings?> settingsFor)
    { this.features = features; this.read = read; this.apply = apply; this.log = log; this.settingsFor = settingsFor; }

    // Per-frame upkeep: maintains the settings popup and retries installing the tab once per second until it succeeds.
    public void Update()
    {
        UpdateSettingsPopup();
#if VERIFY_MENU
        CheckWhenVisible();
#endif
        if (failed || controller != null || Time.unscaledTime < nextAttempt) return;
        nextAttempt = Time.unscaledTime + 1;
        foreach (var obj in Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingsPanel>()))
        {
            var settings = obj.Cast<SettingsPanel>();
            if (!settings.gameObject.scene.IsValid()) continue;
            try { Install(settings); }
            catch (Exception error) { log($"Modules tab installation failed: {error}"); Dispose(); failed = true; }
            break;
        }
    }

    // Clones a native tab and panel for the modules and splices them into the Settings tab controller.
    private void Install(SettingsPanel settings)
    {
        controller = settings.togglesGroup;
        originalToggles = controller.toggles;
        originalPanels = controller.panels;
        originalEventCount = controller.events.Count;
        var gameplay = originalPanels[0].Cast<GameplaySettingsUI>();
        settingsText = gameplay.invertYAxis.GetComponentInChildren<TMP_Text>(true);
        draft = read();

        // Clone controls under an inactive parent, so settings scripts cannot run before being removed.
        staging = new GameObject("Modules staging");
        staging.SetActive(false);
        staging.transform.SetParent(settings.transform, false);
        tabObject = Object.Instantiate(originalToggles[0].gameObject, staging.transform);
        tabObject.name = "ModulesToggle";
        SetLabels(tabObject, "Modules");
        var tab = tabObject.GetComponent<Toggle>();
        tab.onValueChanged = new Toggle.ToggleEvent();
        tab.SetIsOnWithoutNotify(false);
        toggles.Add(tab);

        CreatePanel(gameplay);
        var contentRect = CreateFeatureRows(gameplay);
        CreateButtons(gameplay);

        int index = originalToggles.Length;
        controller.toggles = new Il2CppReferenceArray<Toggle>(originalToggles.Concat(new[] { tab }).ToArray());
        controller.panels = new Il2CppReferenceArray<UISubPanel>(originalPanels.Concat(new[] { panel! }).ToArray());
        while (controller.events.Count <= index) controller.events.Add(new UnityEvent());
        tab.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(on =>
        {
            if (on) { draft = read(); RefreshValues(); }
            controller.ToggleValueChanged(on, index);
        })));
        tabObject.transform.SetParent(originalToggles[0].transform.parent, false);
        tabObject.transform.SetSiblingIndex(originalToggles[^1].transform.GetSiblingIndex() + 1);
        tabObject.SetActive(true);
        panelObject!.SetActive(true);
        panel!.SetInvisibleImmediate();
        RefreshValues();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        Object.Destroy(staging);
        staging = null;
        log("Modules settings tab installed: " + string.Join(", ", features.Select(feature => feature.Label)) + ".");
    }

    // Creates the Modules sub-panel, sized and faded like the native Gameplay panel.
    private void CreatePanel(GameplaySettingsUI gameplay)
    {
        panelObject = new GameObject("ModulesSettings", new[] { Il2CppType.Of<RectTransform>() });
        panelObject.SetActive(false);
        panelObject.transform.SetParent(gameplay.transform.parent, false);
        CopyRect(gameplay.transform.Cast<RectTransform>(), panelObject.transform.Cast<RectTransform>());
        var canvas = panelObject.AddComponent<CanvasGroup>();
        panel = panelObject.AddComponent<UISubPanel>();
        panel.parentWindow = gameplay.parentWindow;
        panel.fadeInTimeOverride = gameplay.fadeInTimeOverride;
        panel.fadeOutTimeOverride = gameplay.fadeOutTimeOverride;
        panel.ease = gameplay.ease;
        panel._canvasGroup = canvas;
        panel.startVisible = false;
    }

    // Lays out one switch row per module and returns the container to rebuild once installed.
    private RectTransform CreateFeatureRows(GameplaySettingsUI gameplay)
    {
        var content = new GameObject("Module toggles", new[] { Il2CppType.Of<RectTransform>() });
        content.transform.SetParent(panelObject!.transform, false);
        var contentRect = content.transform.Cast<RectTransform>();
        contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 1);
        contentRect.pivot = new Vector2(0.5f, 1);
        contentRect.anchoredPosition = new Vector2(0, -45);
        contentRect.sizeDelta = new Vector2(1000, 400);
        var layout = content.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 30;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var template = gameplay.invertYAxis.gameObject;
        foreach (var feature in features)
            featureToggles[feature.Id] = FeatureRow(template, gameplay.applyButton, content.transform, feature.Id, feature.Label, value => draft = feature.With(draft, value));
        if (featureToggles.Count > 0) panel!.firstSelected = featureToggles[features[0].Id].gameObject;
        return contentRect;
    }

    // Clones the native Apply/Reset/Restore Default bar and rebinds it to the module switch draft.
    private void CreateButtons(GameplaySettingsUI gameplay)
    {
        var buttonRoot = Object.Instantiate(gameplay.applyButton.transform.parent.gameObject, staging!.transform);
        buttonRoot.name = "Module buttons";
        buttonRoot.transform.SetParent(panelObject!.transform, false);
        var buttonRect = buttonRoot.transform.Cast<RectTransform>();
        buttonRect.anchorMin = new Vector2(0, 0);
        buttonRect.anchorMax = new Vector2(1, 0);
        buttonRect.pivot = new Vector2(0.5f, 0);
        buttonRect.anchoredPosition = Vector2.zero;
        buttonRect.sizeDelta = new Vector2(0, 40);
        foreach (var button in buttonRoot.GetComponentsInChildren<Button>(true))
        {
            if (button.name == gameplay.applyButton.name)
                applyButton = CreateButton(button, "Apply", ApplyDraft);
            else if (button.name == gameplay.resetButton.name)
                resetButton = CreateButton(button, "Reset", () => { draft = read(); RefreshValues(); });
            else if (button.name == gameplay.restoreDefaultsButton.name)
                CreateButton(button, "Restore Default", RestoreDefaults);
            else throw new InvalidOperationException($"Unexpected settings button: {button.name}");
        }
        if (applyButton == null || resetButton == null) throw new InvalidOperationException("Settings button template changed.");
    }

    // Turns a cloned native button into a plain toolkit button with the given caption and click action.
    private Button CreateButton(Button template, string label, Action action)
    {
        var buttonObject = template.gameObject;
        foreach (var behaviour in buttonObject.GetComponents<MonoBehaviour>())
            if (behaviour.TryCast<Button>() != null || behaviour.GetIl2CppType().Name is "UI_ButtonFocus" or "UI_ButtonHoverResize" or "ManualUINavigation" or "UIInteractionSounds")
                Object.DestroyImmediate(behaviour);
        foreach (var image in buttonObject.GetComponentsInChildren<Image>(true))
            if (image.gameObject != buttonObject) image.gameObject.SetActive(false);
        var control = buttonObject.AddComponent<Button>();
        var background = buttonObject.GetComponent<Image>();
        background.color = new Color(0.25f, 0.23f, 0.20f, 1);
        control.targetGraphic = background;
        var colors = control.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.5f, 1.3f, 1.0f, 1);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1);
        control.colors = colors;
        SetLabels(buttonObject, label);
        // Native Apply labels carry disabled-state tint from the cloned template.
        // Replace those graphics with plain text styled from a normal settings label.
        foreach (var text in buttonObject.GetComponentsInChildren<TMP_Text>(true))
            text.gameObject.SetActive(false);
        var caption = Label(buttonObject.transform, settingsText, label, Vector2.zero, Vector2.zero);
        var captionRect = caption.rectTransform;
        captionRect.anchorMin = Vector2.zero; captionRect.anchorMax = Vector2.one;
        captionRect.offsetMin = captionRect.offsetMax = Vector2.zero;
        buttons.Add(control);
        Bind(control, action);
        return control;
    }

    // Resets the installed modules' switches in the draft to their declared defaults, keeping other modules' entries.
    private void RestoreDefaults()
    {
        draft = draft.WithDefaults(features.Select(feature => feature.Id));
        RefreshValues();
    }

    // Applies the pending module switches, logging instead of throwing when they cannot be applied.
    private void ApplyDraft()
    {
        try { apply(draft); RefreshValues(); }
        catch (Exception error) { log($"Module settings were not applied: {error}"); }
    }

    // Clones a native toggle row, strips its settings scripts and reports value changes to the draft.
    private Toggle Row(GameObject template, Transform parent, string label, Action<bool> changed)
    {
        var row = Object.Instantiate(template, staging!.transform);
        row.name = label;
        foreach (var component in row.GetComponents<MonoBehaviour>())
        {
            string name = component.GetIl2CppType().Name;
            if (name is "ToggleSettingUI" or "ManualUINavigation" or "GamepadAutoScroll" or "BetterContentSizeFitter") Object.DestroyImmediate(component);
        }
        SetLabels(row, label);
        var toggle = row.GetComponent<Toggle>();
        foreach (var group in row.GetComponentsInChildren<CanvasGroup>(true))
        {
            group.interactable = true;
            group.blocksRaycasts = true;
            group.alpha = 1;
        }
        toggle.interactable = true;
        toggle.enabled = true;
        toggle.group = null;
        toggle.onValueChanged = new Toggle.ToggleEvent();
        var navigation = toggle.navigation;
        navigation.mode = Navigation.Mode.Automatic;
        toggle.navigation = navigation;
        toggle.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(value => { changed(value); RefreshButtons(); })));
        toggles.Add(toggle);
        row.transform.SetParent(parent, false);
        row.transform.localScale = Vector3.one;
        row.SetActive(true);
        return toggle;
    }

    // Replaces every localized caption under the object with a fixed label.
    private static void SetLabels(GameObject root, string label)
    {
        foreach (var localized in root.GetComponentsInChildren<LocalizedStaticUILabel>(true)) Object.DestroyImmediate(localized);
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true)) text.text = label;
    }

    // Adds a managed click handler to a native button.
    private static void Bind(Button button, Action action) =>
        button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));

    // Shows the draft on every module switch without raising change events.
    private void RefreshValues()
    {
        foreach (var feature in features) featureToggles[feature.Id].SetIsOnWithoutNotify(feature.IsOn(draft));
        RefreshButtons();
    }

    // Enables Apply and Reset only while the draft differs from the applied settings.
    private void RefreshButtons()
    {
        bool dirty = ModuleInfo.AnyChanged(features, draft, read());
        if (applyButton != null) applyButton.interactable = dirty;
        if (resetButton != null) resetButton.interactable = dirty;
    }

    // Copies anchoring, pivot, size and position from one rect to another.
    private static void CopyRect(RectTransform from, RectTransform to)
    {
        to.anchorMin = from.anchorMin; to.anchorMax = from.anchorMax;
        to.pivot = from.pivot; to.sizeDelta = from.sizeDelta; to.anchoredPosition = from.anchoredPosition;
    }

    // Removes the tab and its listeners and restores the native Settings controller to its original state.
    public void Dispose()
    {
        CloseSettingsPopup();
        settingsButtons.Clear();
        RestoreController();
        foreach (var toggle in toggles) if (toggle != null) toggle.onValueChanged.RemoveAllListeners();
        foreach (var button in buttons) if (button != null) button.onClick.RemoveAllListeners();
        toggles.Clear(); buttons.Clear(); featureToggles.Clear();
        if (tabObject != null) { tabObject.SetActive(false); Object.Destroy(tabObject); }
        if (panelObject != null) { panelObject.SetActive(false); Object.Destroy(panelObject); }
        if (staging != null) Object.Destroy(staging);
        tabObject = null; panelObject = null; staging = null; controller = null;
    }

    // Puts the native tabs, panels and events back, first switching away from the Modules tab if it is showing.
    private void RestoreController()
    {
        if (controller == null || originalToggles == null || originalPanels == null) return;
        if (controller.CurrentIndex >= originalToggles.Length) controller.SwitchToPanel(0);
        controller.toggles = originalToggles;
        controller.panels = originalPanels;
        while (controller.events.Count > originalEventCount) controller.events.RemoveAt(controller.events.Count - 1);
    }
}
