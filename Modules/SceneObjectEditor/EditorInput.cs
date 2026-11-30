using Nivalis;
using Nivalis.Dialogue;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace NivalisModdingToolkit;

// Own a native panel's pause/cursor request, never overwrite the global time scale.
internal sealed class EditorInput : IDisposable
{
    private GameObject? root;
    private UIPanel? panel;
    private readonly List<InputAction> actions = new();
    public bool Active => root != null;
    internal bool PauseRegistered => panel != null && Singleton<UIManager>.InstanceExist(out var ui)
        && ui._pauseTimePanels.Contains(panel) && ui._pauseLock != null;

    public bool Obscured()
    {
        if (!Application.isFocused || Camera.main == null || !Singleton<UIManager>.InstanceExist(out var ui)) return true;
        if (DialogueUI._instance != null && DialogueUI._instance._isOpen) return true;
        foreach (var other in ui._openPanels)
            if (other != null && other != panel && other.IsVisible && (other.requiresMouse || other.PauseTime)) return true;
        return !Active && (ui.IsPointerRequired || Time.timeScale == 0);
    }

    public void Open()
    {
        if (Active || Obscured()) return;
        try
        {
            root = new GameObject("Scene Object Editor input");
            root.SetActive(false);
            var canvas = root.AddComponent<CanvasGroup>();
            panel = root.AddComponent<UIPanel>();
            panel._canvasGroup = canvas;
            panel._startVisible = true;
            panel.requiresMouse = true;
            panel.pauseTimeWhenOpen = true;
            panel.pauseTimeCompletely = true;
            panel.closeWithCancel = false;
            panel.closeWithPause = false;
            panel.fadeTime = new OptionalFloat(0);
            root.SetActive(true);
            panel.SetVisible(true);
            // Raw device reads remain available to this overlay; game action callbacks do not.
            foreach (var action in InputSystem.ListEnabledActions()) actions.Add(action);
            foreach (var action in actions) action.Disable();
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        List<Exception>? errors = null;
        try
        {
            if (panel != null) panel.SetVisible(false);
        }
        catch (Exception error) { (errors ??= new()).Add(error); }
        try { if (root != null) Object.DestroyImmediate(root); }
        catch (Exception error) { (errors ??= new()).Add(error); }
        finally { root = null; panel = null; }
        foreach (var action in actions)
        {
            try { action.Enable(); }
            catch (Exception error) { (errors ??= new()).Add(error); }
        }
        actions.Clear();
        if (errors != null) throw new AggregateException("Editor input cleanup failed.", errors);
    }
}
