using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NpcInspector;

internal sealed partial class ModulesMenu
{
    private bool checkedControls;

    // Opt-in live integration test. Only runs with Settings visible, and restores user choices.
    private void CheckWhenVisible()
    {
        if (checkedControls || controller == null || !controller.parentPanel.IsVisible) return;
        checkedControls = true;
        var saved = read();
        int previousIndex = controller.CurrentIndex;
        try
        {
            controller.SwitchToPanel(originalToggles!.Length);
            panel!.SetVisibleImmediate();
            Canvas.ForceUpdateCanvases();
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            foreach (var toggle in new[] { inspectorToggle!, apiToggle!, greetingToggle! })
            {
                bool before = toggle.isOn;
                var bounds = toggle.graphic.rectTransform;
                var canvas = bounds.GetComponentInParent<Canvas>().rootCanvas;
                click.position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, bounds.position);
                var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(click, hits);
                log($"Menu test raycast {toggle.name}: hits={hits.Count}, first={(hits.Count > 0 ? hits[0].gameObject.name : "none")}, interactable={toggle.IsInteractable()}, active={toggle.IsActive()}, enabled={toggle.enabled}, hierarchyActive={toggle.gameObject.activeInHierarchy}.");
                toggle.OnPointerClick(click);
                Require(toggle.isOn != before, $"Native pointer click toggles {toggle.name}");
                Require(read() == saved, "Edit remains pending before Apply");
                resetButton!.onClick.Invoke();
                Require(toggle.isOn == before, "Reset restores current setting");
            }
            inspectorToggle!.isOn = false;
            apiToggle!.isOn = false;
            greetingToggle!.isOn = false;
            applyButton!.onClick.Invoke();
            Require(read() == new FeatureSettings(false, false, false), "Apply disables all three features");
            Require(FeatureSettings.Load(log) == read(), "Choices persist to disk");
            log("PASS Modules menu integration checks.");
        }
        catch (Exception error) { log($"FAIL Modules menu integration checks: {error}"); }
        finally
        {
            if (read() != saved) apply(saved);
            draft = saved;
            RefreshValues();
            controller.SwitchToPanel(previousIndex);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
