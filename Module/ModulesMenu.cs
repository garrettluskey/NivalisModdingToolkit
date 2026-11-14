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

namespace NpcInspector;

internal sealed partial class ModulesMenu : IDisposable
{
    private readonly Func<FeatureSettings> read;
    private readonly Action<FeatureSettings> apply;
    private readonly Action<string> log;
    private FeatureSettings draft = new();
    private WindowToggleController? controller;
    private Il2CppReferenceArray<Toggle>? originalToggles;
    private Il2CppReferenceArray<UISubPanel>? originalPanels;
    private int originalEventCount;
    private GameObject? staging;
    private GameObject? tabObject;
    private GameObject? panelObject;
    private UISubPanel? panel;
    private readonly List<Toggle> toggles = new();
    private readonly List<Button> buttons = new();
    private Toggle? inspectorToggle, apiToggle, greetingToggle;
    private Button? applyButton, resetButton;
    private float nextAttempt;
    private bool failed;

    public ModulesMenu(Func<FeatureSettings> read, Action<FeatureSettings> apply, Action<string> log)
    { this.read = read; this.apply = apply; this.log = log; }

    public void Update()
    {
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

    private void Install(SettingsPanel settings)
    {
        controller = settings.togglesGroup;
        originalToggles = controller.toggles;
        originalPanels = controller.panels;
        originalEventCount = controller.events.Count;
        var gameplay = originalPanels[0].Cast<GameplaySettingsUI>();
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

        var content = new GameObject("Module toggles", new[] { Il2CppType.Of<RectTransform>() });
        content.transform.SetParent(panelObject.transform, false);
        var contentRect = content.transform.Cast<RectTransform>();
        contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 1);
        contentRect.pivot = new Vector2(0.5f, 1);
        contentRect.anchoredPosition = new Vector2(0, -45);
        contentRect.sizeDelta = new Vector2(700, 300);
        var layout = content.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 30;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var template = gameplay.invertYAxis.gameObject;
        inspectorToggle = Row(template, content.transform, "NPC Inspector", value => draft = draft with { Inspector = value });
        apiToggle = Row(template, content.transform, "Local API", value => draft = draft with { Api = value });
        greetingToggle = Row(template, content.transform, "Click-to-Hello", value => draft = draft with { Greeting = value });
        panel.firstSelected = inspectorToggle.gameObject;

        var buttonRoot = Object.Instantiate(gameplay.applyButton.transform.parent.gameObject, staging.transform);
        buttonRoot.name = "Module buttons";
        buttonRoot.transform.SetParent(panelObject.transform, false);
        var buttonRect = buttonRoot.transform.Cast<RectTransform>();
        buttonRect.anchorMin = new Vector2(0, 0);
        buttonRect.anchorMax = new Vector2(1, 0);
        buttonRect.pivot = new Vector2(0.5f, 0);
        buttonRect.anchoredPosition = Vector2.zero;
        buttonRect.sizeDelta = new Vector2(0, 40);
        foreach (var button in buttonRoot.GetComponentsInChildren<Button>(true))
        {
            var buttonObject = button.gameObject;
            string buttonName = button.name;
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
            string label = buttonName == gameplay.applyButton.name ? "Apply" : buttonName == gameplay.resetButton.name ? "Reset" : "Restore Default";
            SetLabels(buttonObject, label);
            foreach (var text in buttonObject.GetComponentsInChildren<TMP_Text>(true))
            { text.color = new Color(0.72f, 0.69f, 0.65f, 1); text.enableVertexGradient = false; text.RecalculateMasking(); }
            buttons.Add(control);
            if (buttonName == gameplay.applyButton.name)
            {
                applyButton = control;
                Bind(control, () => { try { apply(draft); RefreshValues(); } catch (Exception e) { log($"Module settings were not applied: {e}"); } });
            }
            else if (buttonName == gameplay.resetButton.name)
            {
                resetButton = control;
                Bind(control, () => { draft = read(); RefreshValues(); });
            }
            else if (buttonName == gameplay.restoreDefaultsButton.name)
                Bind(control, () => { draft = new(); RefreshValues(); });
        }
        if (applyButton == null || resetButton == null) throw new InvalidOperationException("Settings button template changed.");

        int index = originalToggles.Length;
        controller.toggles = new Il2CppReferenceArray<Toggle>(originalToggles.Concat(new[] { tab }).ToArray());
        controller.panels = new Il2CppReferenceArray<UISubPanel>(originalPanels.Concat(new[] { panel }).ToArray());
        while (controller.events.Count <= index) controller.events.Add(new UnityEvent());
        tab.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(on =>
        {
            if (on) { draft = read(); RefreshValues(); }
            controller.ToggleValueChanged(on, index);
        })));
        tabObject.transform.SetParent(originalToggles[0].transform.parent, false);
        tabObject.transform.SetSiblingIndex(originalToggles[^1].transform.GetSiblingIndex() + 1);
        tabObject.SetActive(true);
        panelObject.SetActive(true);
        panel.SetInvisibleImmediate();
        RefreshValues();
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        Object.Destroy(staging);
        staging = null;
        log("Modules settings tab installed: NPC Inspector, Local API, Click-to-Hello.");
    }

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

    private static void SetLabels(GameObject root, string label)
    {
        foreach (var localized in root.GetComponentsInChildren<LocalizedStaticUILabel>(true)) Object.DestroyImmediate(localized);
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true)) text.text = label;
    }

    private static void Bind(Button button, Action action) =>
        button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));

    private void RefreshValues()
    {
        inspectorToggle!.SetIsOnWithoutNotify(draft.Inspector);
        apiToggle!.SetIsOnWithoutNotify(draft.Api);
        greetingToggle!.SetIsOnWithoutNotify(draft.Greeting);
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        bool dirty = draft != read();
        if (applyButton != null) applyButton.interactable = dirty;
        if (resetButton != null) resetButton.interactable = dirty;
    }

    private static void CopyRect(RectTransform from, RectTransform to)
    {
        to.anchorMin = from.anchorMin; to.anchorMax = from.anchorMax;
        to.pivot = from.pivot; to.sizeDelta = from.sizeDelta; to.anchoredPosition = from.anchoredPosition;
    }

    public void Dispose()
    {
        if (controller != null && originalToggles != null && originalPanels != null)
        {
            if (controller.CurrentIndex >= originalToggles.Length) controller.SwitchToPanel(0);
            controller.toggles = originalToggles;
            controller.panels = originalPanels;
            while (controller.events.Count > originalEventCount) controller.events.RemoveAt(controller.events.Count - 1);
        }
        foreach (var toggle in toggles) if (toggle != null) toggle.onValueChanged.RemoveAllListeners();
        foreach (var button in buttons) if (button != null) button.onClick.RemoveAllListeners();
        toggles.Clear(); buttons.Clear();
        if (tabObject != null) { tabObject.SetActive(false); Object.Destroy(tabObject); }
        if (panelObject != null) { panelObject.SetActive(false); Object.Destroy(panelObject); }
        if (staging != null) Object.Destroy(staging);
        tabObject = null; panelObject = null; staging = null; controller = null;
    }
}
