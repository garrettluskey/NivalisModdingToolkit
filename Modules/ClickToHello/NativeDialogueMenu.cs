using Il2CppInterop.Runtime;
using Nivalis;
using Nivalis.Dialogue;
using Nivalis.GhostSystem.Ai;
using Nivalis.Localization;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Character = Nivalis.Character;

namespace NivalisModdingToolkit;

// Shows mod pages in the game's own DialogueUI, fed directly with detached display data (never the story manager).
// Picks reach only this presenter's callback; see Quests/PHASE0.md G3 for why no story, quest or save state is written.
internal sealed class NativeDialogueMenu : IDialoguePresenter
{
    // A page that is still not verifiably on screen after this long is closed (no progress) instead of left hanging.
    private const float RenderTimeout = 3f;
    private readonly Action<string> log;
    private DialogueStepDisplayData? step;
    private Il2CppSystem.Action<int>? callback;
    private DialoguePage? page;
    private int? picked;
    private int generation;
    private float shownAt;
    private int shownFrame;
    private bool listenersLogged, opened;
    // Mod windows are red (frame, name, portrait frame, hint, reply boxes) so players can tell custom quests from story
    // dialogue; line and reply text keep their native grey. Native colours are restored whenever the page is released.
    private static readonly Color ModTint = new(1f, 0.25f, 0.22f, 1f);
    private readonly List<(Graphic Graphic, Color Native)> tinted = new();
    private (string Native, string Tinted)? hintText;

    // The current page was seen on screen (latched per page).
    public bool Rendered { get; private set; }

    // Live native-window state (continue button, hint, cursor, what the pointer hits) while a page is open.
    public object? Diagnostics
    {
        get
        {
            var ui = DialogueUI._instance;
            if (ui == null || step == null) return null;
            try { return Describe(ui); }
            catch (Exception error) { return new { Error = error.Message }; }
        }
    }

    // Reads the native continue/hint controls and input state; diagnostic only, changes nothing.
    private static object Describe(DialogueUI ui)
    {
        var button = ui.fullScreenButton;
        var hint = ui.skipHint;
        return new
        {
            ContinueButton = button == null ? null : new { Active = button.gameObject.activeInHierarchy, button.enabled, button.interactable, Raycast = button.targetGraphic != null && button.targetGraphic.raycastTarget, Shown = Shown(button) },
            SkipHint = hint == null ? null : new { Active = hint.gameObject.activeInHierarchy, Shown = Shown(hint), hint.text },
            InCall = ui._isInCallDialogue, Timeout = ui._timeoutRoutine != null, Printing = ui._printTextRoutine != null,
            ChoiceAnimation = ui._choiceAnimationSequence != null,
            Frame = ui.bubble == null ? null : new { Sprite = ui.bubble.sprite == null ? null : ui.bubble.sprite.name, Color = ui.bubble.color.ToString() },
            Cursor = new { Lock = UnityEngine.Cursor.lockState.ToString(), UnityEngine.Cursor.visible },
            PointerRequired = Singleton<UIManager>.InstanceExist(out var manager) && manager.IsPointerRequired,
            UnderPointer = UnderPointer()
        };
    }

    // Names of the top UI objects the event system would hit at the pointer (screen centre when the cursor is locked).
    private static string[] UnderPointer()
    {
        var events = EventSystem.current;
        if (events == null) return new[] { "no-event-system" };
        Vector2 at = UnityEngine.Cursor.lockState == CursorLockMode.Locked || Mouse.current == null
            ? new Vector2(Screen.width / 2f, Screen.height / 2f) : Mouse.current.position.ReadValue();
        var results = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        events.RaycastAll(new PointerEventData(events) { position = at }, results);
        var names = new List<string>();
        for (int i = 0; i < Math.Min(4, results.Count); i++) names.Add(results[i].gameObject == null ? "?" : results[i].gameObject.name);
        return names.ToArray();
    }

    // log receives presenter diagnostics (failures, listener scan).
    public NativeDialogueMenu(Action<string> log) => this.log = log;

    // Refuses while any native dialogue, window or story conversation is open, so the mod never stacks over them.
    public string? Unavailable()
    {
        var ui = DialogueUI._instance;
        if (ui == null) return "dialogue-ui-missing";
        if (ui._isOpen) return "dialogue-open";
        if (UIWindowManager.OpenWindowCount > 0) return "menu-open";
        if (Singleton<DialogueTreeProgressManager>.InstanceExist(out var manager) && manager.IsInDialogue) return "native-dialogue";
        return null;
    }

    // Opens the window (native locks and pause) on the first page, then replaces only pages this presenter owns.
    public bool Show(object? speaker, DialoguePage next)
    {
        var ui = DialogueUI._instance;
        if (ui == null) return false;
        bool opening = step == null;
        if (opening ? Unavailable() != null : !Owns(ui)) return false;
        try { return Present(ui, speaker, next, opening); }
        catch (Exception error)
        {
            log($"Dialogue menu could not show a page ({error.GetType().Name}: {error.Message}); closed without progress.");
            Close();
            return false;
        }
    }

    // The native calls behind Show: open once, then display the page and keep it waiting for player input.
    private bool Present(DialogueUI ui, object? speaker, DialoguePage next, bool opening)
    {
        LogListenersOnce();
        var person = (speaker as Character)?.NameDisplay?.person;
        var data = Build(person, next);
        if (opening)
        {
            ui._currentStepData = null;
            opened = true;
            ui.OnDialogueStart(true); // true = no wait for the player to walk up; opens immediately like a call
        }
        Detach();
        step = data;
        page = next;
        picked = null;
        Rendered = false;
        shownAt = Time.realtimeSinceStartup;
        shownFrame = Time.frameCount;
        ui.OnDialogueStep(data);
        Tint(ui);
        StopAutoAdvance(ui);
        if (data.Speaker == null) ShowName(ui, person);
        return ui._isOpen && Owns(ui);
    }

    // Reports a pick, or Closed when the window closed, was taken over by native dialogue, or never rendered.
    public DialogueInput Poll()
    {
        if (step == null) return default;
        var ui = DialogueUI._instance;
        if (ui == null || !Owns(ui)) { opened = false; Release(); return new(DialogueSignal.Closed); } // gone or taken over: not ours to close
        if (!ui._isOpen) { Close(); return new(DialogueSignal.Closed); } // hidden by another path: still release the native locks
        try { if (!Rendered) Rendered = Visible(ui); }
        catch (Exception error) { log($"Dialogue menu visibility check failed: {error.Message}"); }
        if (!Rendered && Time.realtimeSinceStartup - shownAt > RenderTimeout)
        {
            log($"Dialogue menu page was not visible after {RenderTimeout} s; closed without progress.");
            Close();
            return new(DialogueSignal.Closed);
        }
        Tint(ui); // reply boxes are instantiated only once the line has printed
        if (page!.Choices.Count == 0) StopAutoAdvance(ui); // native starts the reading timer only once the line has printed
        if (picked == null && Rendered && Time.frameCount > shownFrame) picked = ContinueInput(ui, page.Choices.Count);
        if (picked is not int choice) return default;
        picked = null;
        return new(DialogueSignal.Picked, choice);
    }

    // Closes the window this presenter opened unless native dialogue took it over; DialogueUI.Close releases lock and pause.
    public void Close()
    {
        try { CloseWindow(); }
        finally { opened = false; Release(); } // a stale callback must never outlive this presenter (hotreload unloads it)
    }

    // The native close, only for a window this presenter opened that still shows its page (or none).
    // DialogueUI.Close is a no-op on a hidden window apart from releasing its locks, so it is called either way.
    private void CloseWindow()
    {
        var ui = DialogueUI._instance;
        if (ui == null || !opened) return;
        if (ui._currentStepData != null && !Owns(ui)) return;
        ui._currentStepData = null; // Close() logs an error for a "still running" step otherwise
        ui.Close();
    }

    // Detached display data: a fresh node holds the text/speaker; Character stays null (see PHASE0 G3, dialogue history).
    private DialogueStepDisplayData Build(Person? person, DialoguePage next)
    {
        var node = new DialogueWithChoices();
        node.dialogueText = next.Text;
        node.text = new PronounVersionsString(next.Text, next.Text, next.Text);
        node.speaker = person != null && person.RuntimeData != null ? person : null; // DisplayLine reads RuntimeData
        node.pausesTime = true;
        var data = new DialogueStepDisplayData { Dialogue = new IDialogue(node.Pointer), Character = null };
        foreach (string reply in next.Choices)
            data.Choices.Add(new DialogueStepDisplayData.Choice { Text = reply, Enabled = true, articyID = "" });
        int token = ++generation;
        callback = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<int>>(new Action<int>(choice => { if (token == generation && Time.frameCount > shownFrame && DialogueUI._instance?._printTextRoutine == null) picked = choice; }));
        data.OnChoicePicked = callback;
        return data;
    }

    // Continue (-1) on a fully printed line page: the game's Skip binding, or a click when the native button stays disabled.
    // While the line types out, the game's own printer handles Skip (reveals the line); replies use the native buttons.
    private static int? ContinueInput(DialogueUI ui, int replies)
    {
        if (replies > 0 || ui._printTextRoutine != null) return null;
        if (SkipPressed()) return -1;
        var button = ui.fullScreenButton;
        bool nativeClickWorks = button != null && button.enabled && button.interactable;
        return !nativeClickWorks && Mouse.current?.leftButton.wasPressedThisFrame == true ? -1 : null;
    }

    // The game's Skip-dialogue-line press this frame, read the same way the native timer and printer read it.
    private static bool SkipPressed()
    {
        if (!Singleton<Nivalis.PlayerInputManager>.InstanceExist(out var input)) return false;
        input.ListenForSkipDialogueLine();
        return input.SkipDialogueLineWasPressedThisFrame;
    }

    // Native no-choice pages also advance by a reading-time coroutine; mod lines advance only on the player's input.
    private static void StopAutoAdvance(DialogueUI ui)
    {
        if (ui._timeoutRoutine == null) return;
        ui.StopCoroutine(ui._timeoutRoutine);
        ui._timeoutRoutine = null;
    }

    // Speaker name when the Person cannot drive the native speaker line (no runtime data) or there is none.
    private static void ShowName(DialogueUI ui, Person? person)
    {
        if (ui.speakerName != null) ui.speakerName.text = person == null ? "" : person.DisplayedName ?? "";
        if (ui.portraitParent != null) ui.portraitParent.alpha = 0;
    }

    // The window currently presents this presenter's page (and not a native or newer one).
    private bool Owns(DialogueUI ui) => step != null && ui._currentStepData != null && ui._currentStepData.Pointer == step.Pointer;

    // The page text and (on reply pages) every reply button are on screen in a visible window.
    private bool Visible(DialogueUI ui)
    {
        if (page == null || !ui._isVisible || ui.childCanvasGroup == null || ui.childCanvasGroup.alpha < 0.5f) return false;
        var content = ui.contentText;
        if (content == null || !Shown(content) || content.text == null || !Same(content.text, page.Text)) return false;
        if (page.Choices.Count == 0) return true;
        int shown = 0;
        if (ui._choiceInstances != null)
            foreach (var choice in ui._choiceInstances)
                if (choice != null && Shown(choice)) shown++;
        return shown >= page.Choices.Count;
    }

    // Active, under an enabled canvas, and not faded out by any parent canvas group (same rule as GET /dialogue/current).
    private static bool Shown(Component component)
    {
        if (!component.gameObject.activeInHierarchy) return false;
        foreach (var group in component.GetComponentsInParent<CanvasGroup>())
            if (group.enabled && group.alpha <= 0.01f) return false;
        var canvas = component.GetComponentInParent<Canvas>();
        return canvas == null || canvas.isActiveAndEnabled;
    }

    // Text equality tolerant of rich-text tags the printer may add.
    private static bool Same(string shown, string expected) =>
        System.Text.RegularExpressions.Regex.Replace(shown, "<[^>]*>", "").Trim() == expected.Trim();

    // Drops the callback from the page being replaced so a stale button cannot report into the next page.
    private void Detach()
    {
        if (step != null) step.OnChoicePicked = null;
    }

    // Tints every red element of the window that is not tinted yet, remembering its native colour (alpha kept for fades).
    private void Tint(DialogueUI ui)
    {
        TintHintKey(ui);
        foreach (var graphic in TintTargets(ui))
        {
            if (graphic == null || tinted.Exists(entry => entry.Graphic.Pointer == graphic.Pointer)) continue;
            var native = graphic.color;
            tinted.Add((graphic, native));
            graphic.color = new Color(ModTint.r, ModTint.g, ModTint.b, native.a);
        }
    }

    // The window's frame, speaker name, skip hint, portrait frame (not the portrait) and reply-box images (not reply text).
    private static IEnumerable<Graphic> TintTargets(DialogueUI ui)
    {
        if (ui.bubble != null) yield return ui.bubble;
        if (ui.speakerName != null) yield return ui.speakerName;
        if (ui.skipHint != null) yield return ui.skipHint;
        if (ui.portraitParent != null)
            foreach (var image in ui.portraitParent.GetComponentsInChildren<Image>(true))
                if (ui.portraitImage == null || image.Pointer != ui.portraitImage.Pointer) yield return image;
        if (ui._choiceInstances == null) yield break;
        foreach (var choice in ui._choiceInstances)
            if (choice != null)
                foreach (var image in choice.GetComponentsInChildren<Image>(true)) yield return image;
    }

    // The skip hint's key icon is a TextMeshPro sprite, which ignores the text colour unless its tag has tint=1.
    // Re-applied each frame, since the game regenerates the hint (e.g. when switching keyboard and gamepad).
    private void TintHintKey(DialogueUI ui)
    {
        var hint = ui.skipHint;
        if (hint == null || hint.text is not { } text || hintText?.Tinted == text || !text.Contains("<sprite")) return;
        string tintedText = System.Text.RegularExpressions.Regex.Replace(text, "<sprite(?![^>]*tint=)([^>]*)>", "<sprite$1 tint=1>");
        hintText = (text, tintedText);
        hint.text = tintedText;
    }

    // Puts the native hint text back, unless the game has since replaced it with its own.
    private void RestoreHintKey()
    {
        if (hintText is not { } saved) return;
        hintText = null;
        var hint = DialogueUI._instance?.skipHint;
        if (hint != null && hint.text == saved.Tinted) hint.text = saved.Native;
    }

    // Puts every tinted element's native colour back (alpha left as the native fade set it); destroyed reply boxes are skipped.
    private void RestoreTint()
    {
        foreach (var (graphic, native) in tinted)
            if (graphic != null) graphic.color = new Color(native.r, native.g, native.b, graphic.color.a);
        tinted.Clear();
        RestoreHintKey();
    }

    // Forgets the page (and its tint) without closing the window.
    private void Release()
    {
        RestoreTint();
        Detach();
        step = null;
        callback = null;
        page = null;
        picked = null;
        Rendered = false;
        generation++;
    }

    // Diagnostic: who else hears native page/choice events, so new save-writing listeners are noticed (PHASE0 G3).
    private void LogListenersOnce()
    {
        if (listenersLogged) return;
        listenersLogged = true;
        try
        {
            log($"Dialogue menu listeners: page={Names(DialogueUI.EOnNewPageShown?.delegates)}; choice={Names(DialogueUI.EOnChoiceMade?.delegates)}.");
        }
        catch (Exception error) { log($"Dialogue menu listener scan failed: {error.Message}"); }
    }

    // Declaring type and method of each subscribed delegate.
    private static string Names<T>(Il2CppSystem.Collections.Generic.List<Il2CppSystem.Action<T>>? delegates)
    {
        if (delegates == null) return "none";
        var names = new List<string>();
        for (int i = 0; i < delegates.Count; i++)
        {
            var method = delegates[i]?.Method;
            names.Add(method == null ? "?" : $"{method.DeclaringType?.FullName}.{method.Name}");
        }
        return names.Count == 0 ? "none" : string.Join(", ", names);
    }
}
