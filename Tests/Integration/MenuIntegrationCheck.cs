using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NivalisModdingToolkit;

// Opt-in (VerifyMenu) in-game checks that drive the real Modules tab and settings popup through native UI events.
internal sealed partial class ModulesMenu
{
    private const string GreetingId = "greeting";
    private const string SceneEditorId = "sceneeditor";
    private bool checkedControls;

    // Opt-in live integration test of the Modules tab; runs once Settings is fully visible and restores the user's choices.
    private void CheckWhenVisible()
    {
        if (checkedControls || !ReadyForChecks()) return;
        checkedControls = true;
        var saved = read();
        int previousIndex = controller!.CurrentIndex;
        try
        {
            controller.SwitchToPanel(originalToggles!.Length);
            panel!.SetVisibleImmediate();
            Canvas.ForceUpdateCanvases();
            CheckModuleOrder();
            foreach (var toggle in featureToggles.Values) CheckSwitchClick(toggle, saved);
            CheckModuleSettingsPopup();
            CheckApplyPersists(saved);
            log("PASS Modules menu integration checks.");
        }
        catch (Exception error) { log($"FAIL Modules menu integration checks: {error}"); }
        finally
        {
            if (ModuleInfo.AnyChanged(features, read(), saved)) apply(saved);
            draft = saved;
            RefreshValues();
            controller.SwitchToPanel(previousIndex);
        }
    }

    // True once Settings is visible, an enabled greeting has loaded its settings, and the native fade enables pointer input.
    private bool ReadyForChecks()
    {
        if (controller == null || !controller.parentPanel.IsVisible) return false;
        var greeting = features.FirstOrDefault(feature => feature.Id == GreetingId);
        if (greeting != null && greeting.IsOn(read()) && settingsFor(greeting.Id) == null) return false;
        // Opening sets visibility before the native fade has enabled pointer input.
        var settingsCanvas = controller.parentPanel._canvasGroup;
        return settingsCanvas.alpha >= 0.99f && settingsCanvas.interactable && settingsCanvas.blocksRaycasts;
    }

    // The Scene Object Editor must update before Click-to-Hello reads the mouse, so it is listed (and runs) first.
    private void CheckModuleOrder()
    {
        int editor = Array.FindIndex(features, feature => feature.Id == SceneEditorId);
        int greeting = Array.FindIndex(features, feature => feature.Id == GreetingId);
        if (editor < 0 || greeting < 0) return;
        Require(editor < greeting, "Scene Object Editor runs before Click-to-Hello");
    }

    // A real pointer click on one switch must hit it, toggle it, leave settings pending, and Reset must undo it.
    private void CheckSwitchClick(Toggle toggle, ModuleSwitches saved)
    {
        var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        bool before = toggle.isOn;
        var bounds = toggle.graphic.rectTransform;
        var canvas = bounds.GetComponentInParent<Canvas>().rootCanvas;
        click.position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, bounds.position);
        var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(click, hits);
        log($"Pointer check {toggle.name}: screen={click.position}, active={toggle.IsActive()}, interactable={toggle.IsInteractable()}, hits={string.Join(", ", hits.ToArray().Select(hit => hit.gameObject.name))}");
        Require(hits.Count > 0, $"Pointer raycast hits {toggle.name}");
        var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        Require(target == toggle.gameObject, $"Expected pointer handler {toggle.name}; first hit was {hits[0].gameObject.name}");
        ExecuteEvents.Execute<IPointerClickHandler>(target, click, ExecuteEvents.pointerClickHandler);
        Require(toggle.isOn != before, $"Native pointer click toggles {toggle.name}");
        Require(SameSwitches(read(), saved), "Edit remains pending before Apply");
        resetButton!.onClick.Invoke();
        Require(toggle.isOn == before, "Reset restores current setting");
    }

    // Flipping every switch and pressing Apply must activate the new choices and write them to disk.
    private void CheckApplyPersists(ModuleSwitches saved)
    {
        var expected = features.Aggregate(saved, (settings, feature) => feature.With(settings, !feature.IsOn(saved)));
        foreach (var feature in features) featureToggles[feature.Id].isOn = feature.IsOn(expected);
        applyButton!.onClick.Invoke();
        Require(SameSwitches(read(), expected), "Apply changes every installed module");
        var persisted = ModuleSwitches.Load(ToolkitPaths.Config(ModuleSwitches.FileName), log);
        Require(SameSwitches(persisted, read()), "Choices persist to disk");
    }

    // Checks Settings-button availability and that the greeting popup blocks the tab, Cancel discards and Apply saves.
    private void CheckModuleSettingsPopup()
    {
        UpdateSettingsPopup();
        foreach (var id in new[] { "inspector", "api", "noclip" }.Where(featureToggles.ContainsKey))
            Require(!settingsButtons.Single(entry => entry.Id == id).Button.interactable, $"{id} has no settings");
        if (!featureToggles.ContainsKey(GreetingId)) return;
        var first = featureToggles.Values.First();
        var provider = settingsFor(GreetingId);
        var button = settingsButtons.Single(entry => entry.Id == GreetingId).Button;
        Require(button.interactable == (provider != null), "Greeting settings availability follows loaded module");
        if (provider == null) return;
        var saved = provider.ReadSettings().ToDictionary(setting => setting.Id, setting => setting.Value);
        string adjustment = saved["range"] >= 20 ? "Click range decrease" : "Click range increase";
        try
        {
            button.onClick.Invoke();
            Require(popup != null && !first.IsInteractable(), "Popup blocks background controls");
            popupButtons.Single(control => control.name == adjustment).onClick.Invoke();
            Require(provider.ReadSettings().Single(setting => setting.Id == "range").Value == saved["range"], "Popup edit remains pending");
            popupButtons.Single(control => control.name == "Module settings Cancel").onClick.Invoke();
            Require(popup == null && first.IsInteractable(), "Cancel closes popup and restores controls");
            Require(provider.ReadSettings().Single(setting => setting.Id == "range").Value == saved["range"], "Cancel leaves settings unchanged");
            button.onClick.Invoke();
            popupButtons.Single(control => control.name == adjustment).onClick.Invoke();
            popupButtons.Single(control => control.name == "Module settings Apply").onClick.Invoke();
            Require(popup == null, "Apply closes popup");
            Require(provider.ReadSettings().Single(setting => setting.Id == "range").Value != saved["range"], "Apply changes greeting range");
            log("PASS module settings popup checks.");
        }
        finally { CloseSettingsPopup(); provider.ApplySettings(saved); }
    }

    // True when every installed module has the same effective switch in both sets of switches.
    private bool SameSwitches(ModuleSwitches first, ModuleSwitches second) => !ModuleInfo.AnyChanged(features, first, second);

    // Fails the integration check with the given message when the condition does not hold.
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
