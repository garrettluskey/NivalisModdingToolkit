using Nivalis;
using UnityEngine;
using UnityEngine.UI;
using Character = Nivalis.Character;
using Object = UnityEngine.Object;

namespace NivalisModdingToolkit;

// Marks quest targets with the game's own name-tag speech icon. Purely visual: it never writes story/dialogue flags,
// dialogue trees, interaction or AI state (Quests/PHASE0.md G3). A failure removes every mark instead of stopping playback.
internal sealed class NativeQuestMarker : IQuestMarker
{
    private readonly Action<string> log;
    private readonly Dictionary<int, QuestNpcMark> marks = new();
    private readonly List<int> stale = new();
    private string? failure;

    // log receives mark/unmark lines and the first failure.
    public NativeQuestMarker(Action<string> log) => this.log = log;

    // Drops marks on characters no longer targeted, adds new ones, then refreshes each mark for this frame.
    public void Show(IReadOnlyList<QuestTarget> targets)
    {
        if (failure != null) return;
        try { Apply(targets); }
        catch (Exception error)
        {
            failure = error.Message;
            log($"Quest marker failed and is off until Click-to-Hello reloads: {error.Message}");
            TryClear();
        }
    }

    // The per-frame body of Show.
    private void Apply(IReadOnlyList<QuestTarget> targets)
    {
        stale.Clear();
        foreach (int id in marks.Keys)
            if (!Targeted(targets, id)) stale.Add(id);
        foreach (int id in stale) Remove(id, "no longer the current step's NPC");
        foreach (var target in targets)
        {
            if (!marks.TryGetValue(target.InstanceId, out var mark) && (mark = Add(target)) == null) continue;
            mark.Target = target;
            mark.Update();
        }
    }

    // Whether any target names this character.
    private static bool Targeted(IReadOnlyList<QuestTarget> targets, int id)
    {
        foreach (var target in targets)
            if (target.InstanceId == id) return true;
        return false;
    }

    // Starts marking a target's character, or null when it is not loaded.
    private QuestNpcMark? Add(QuestTarget target)
    {
        if (Find(target.InstanceId) is not { } npc) return null;
        var mark = new QuestNpcMark(npc, target);
        marks[target.InstanceId] = mark;
        log($"Quest marker on {npc.name} (#{target.InstanceId}) for {target.QuestId}/{target.StepId}.");
        return mark;
    }

    // Stops marking one character and restores what the mark changed.
    private void Remove(int id, string why)
    {
        if (!marks.Remove(id, out var mark)) return;
        mark.Release();
        log($"Quest marker removed from #{id}: {why}.");
    }

    // The loaded character with this session instance id.
    private static Character? Find(int id)
    {
        foreach (var npc in Character.instances)
            if (npc != null && npc.GetInstanceID() == id) return npc;
        return null;
    }

    // Removes every mark (scene change, new gameplay, reset of all targets, reload, disable).
    public void Clear()
    {
        foreach (var mark in marks.Values) mark.Release();
        marks.Clear();
    }

    // Clear for the failure path; a second failure is only logged.
    private void TryClear()
    {
        try { Clear(); }
        catch (Exception error) { marks.Clear(); log($"Quest marker could not be removed cleanly: {error.Message}"); }
    }

    // Current marks for GET /mod-quests Runtime.Marker.
    public object? Describe()
    {
        if (failure != null) return new { Failed = failure, Marks = Array.Empty<object>() };
        if (marks.Count == 0) return null;
        return new { Marks = marks.Values.Select(mark => mark.Describe()).ToArray() };
    }
}

// One marked character: uses its native name tag while the game shows it, else a mod-owned overlay tag.
internal sealed class QuestNpcMark
{
    private readonly Character npc;
    private readonly int id;
    private readonly NameTagIcon icon = new();
    private readonly NameTagOverlay overlay = new();
    private string mode = "pending";

    // The quest step this mark stands for.
    public QuestTarget Target { get; set; }

    // npc is the target's loaded character.
    public QuestNpcMark(Character npc, QuestTarget target)
    {
        this.npc = npc;
        id = target.InstanceId;
        Target = target;
    }

    // Chooses the display for this frame: the native tag when the game shows it (on-shift, story), else the overlay.
    public void Update()
    {
        var display = Loaded() ? npc.NameDisplay : null;
        if (display == null) { Release(); mode = "npc-unloaded"; return; }
        var tag = display._characterNameInstance;
        if (NameTagIcon.TagShown(tag))
        {
            overlay.Hide();
            icon.Show(tag!);
            mode = "native-tag";
            return;
        }
        icon.Restore(npc);
        overlay.Follow(npc, display);
        mode = "overlay";
    }

    // Whether the character object is still alive and active (crowd pooling deactivates despawned NPCs).
    private bool Loaded() => npc != null && npc.GetInstanceID() == id && npc.gameObject.activeInHierarchy;

    // Restores the native tag and destroys the overlay.
    public void Release()
    {
        icon.Restore(npc != null ? npc : null);
        overlay.Hide();
    }

    // Diagnostic state: where the icon is drawn and whether it is visible this frame.
    public object Describe() => new
    {
        Target.QuestId, Target.StepId, Target.Role, Npc = npc != null ? npc.name : null, InstanceId = id, Mode = mode,
        Sprite = mode == "native-tag" ? icon.SpriteName : overlay.SpriteName,
        Visible = mode == "native-tag" ? icon.Visible : overlay.Visible,
        OverlayComponents = overlay.Components, OverlayFade = mode == "overlay" ? overlay.Fading : null
    };
}

// Turns the speech icon on in an NPC's own native name tag and puts the tag's previous icon state back afterwards.
// The game only writes this icon (when it assigns or clears a dialogue tree); no native code reads it back.
internal sealed class NameTagIcon
{
    private CharacterNameDisplayUi? tag;
    private Image? icon;
    private Sprite? previousSprite, shownSprite;
    private bool previousActive;

    // Name of the sprite shown, for diagnostics.
    public string? SpriteName => shownSprite != null ? shownSprite.name : null;

    // Whether the icon is drawn this frame (tag shown, canvas on, not faded out).
    public bool Visible => tag != null && icon != null && icon.gameObject.activeInHierarchy && NameTagOverlay.Drawn(tag);

    // The game currently shows this native tag (its root object is active; the game hides it for off-shift crowd NPCs).
    public static bool TagShown(CharacterNameDisplayUi? tag) =>
        tag != null && tag.canvasRect != null && tag.canvasRect.gameObject.activeInHierarchy && tag.dialogueIcon != null;

    // The speech bubble native NPCs with a dialogue show (dialogueSprite); questSprite is the "!" of a native quest point here.
    public static Sprite? QuestSprite(CharacterNameDisplayUi tag) => tag.dialogueSprite != null ? tag.dialogueSprite : tag.questSprite;

    // Shows the quest sprite in the tag's icon slot, capturing the slot's own state the first time.
    public void Show(CharacterNameDisplayUi target)
    {
        if (tag != target) Restore(null);
        if (tag == null) Capture(target);
        var sprite = QuestSprite(target);
        if (sprite != null && icon!.sprite != sprite) icon.sprite = sprite;
        shownSprite = sprite;
        if (!icon!.gameObject.activeSelf) icon.gameObject.SetActive(true);
    }

    // Remembers the tag and its icon's sprite and visibility before the first change.
    private void Capture(CharacterNameDisplayUi target)
    {
        tag = target;
        icon = target.dialogueIcon;
        previousSprite = icon.sprite;
        previousActive = icon.gameObject.activeSelf;
    }

    // Restores the captured icon state, unless the game has since given the NPC its own dialogue (it then owns the icon).
    public void Restore(Character? npc)
    {
        var target = icon;
        tag = null;
        icon = null;
        if (target == null) return;
        if (npc != null && NativeDialogue(npc)) return;
        if (shownSprite != null && target.sprite == shownSprite) target.sprite = previousSprite;
        if (target.gameObject.activeSelf != previousActive) target.gameObject.SetActive(previousActive);
        shownSprite = null;
    }

    // The game assigned this character story or a dialogue tree; read only.
    private static bool NativeDialogue(Character npc)
    {
        var display = npc.NameDisplay;
        if (display != null && display.hasStory) return true;
        var interaction = npc.DialogueInteraction;
        return interaction != null && interaction.currentDialogueTree != null && interaction.currentDialogueTree.Value != null;
    }
}

// A mod-owned copy of the native name-tag prefab showing the NPC's name and speech icon where the native tag would be.
// Used while the game hides the NPC's own tag (crowd NPCs off shift); it is parented to nothing native.
internal sealed class NameTagOverlay
{
    private CharacterNameDisplayUi? tag;
    private bool billboard;

    // Name of the sprite shown, for diagnostics.
    public string? SpriteName { get; private set; }

    // Component types in the copied prefab (first creation), to confirm nothing gameplay-related was instantiated.
    public string? Components { get; private set; }

    // Whether the overlay is drawn this frame.
    public bool Visible => tag != null && Drawn(tag);

    // Last fade inputs (distance to the player, alpha, game UI shown) and the copy's canvas mode, for diagnostics.
    public object? Fading { get; private set; }

    // A tag is drawn when its canvas is enabled and not fully faded.
    public static bool Drawn(CharacterNameDisplayUi tag) =>
        tag.canvas != null && tag.canvas.enabled && tag.canvas.gameObject.activeInHierarchy && (tag.group == null || tag.group.alpha > 0);

    // Creates the overlay if needed, then places and fades it like the native tag (CharacterNameDisplay.DoUpdate).
    public void Follow(Character npc, CharacterNameDisplay display)
    {
        if (tag == null && !Create(display)) return;
        Place(npc, display, tag!);
        Fade(display, tag!);
    }

    // Instantiates the display's own name-tag prefab with the roles hidden and the quest icon shown.
    private bool Create(CharacterNameDisplay display)
    {
        var prefab = display.characterNamePrefab;
        if (prefab == null) return false;
        var copy = Inactive(prefab);
        copy.gameObject.name = "Toolkit quest marker";
        copy.transform.localScale = Vector3.Scale(display.transform.lossyScale, prefab.transform.localScale);
        if (copy.rolesHolder != null) copy.rolesHolder.SetActive(false);
        if (copy.canvasRect != null) copy.canvasRect.gameObject.SetActive(true);
        if (copy.nameText != null) copy.nameText.text = display.person != null ? display.person.DisplayedName ?? "" : "";
        var sprite = NameTagIcon.QuestSprite(copy);
        if (copy.dialogueIcon != null)
        {
            if (sprite != null) copy.dialogueIcon.sprite = sprite;
            copy.dialogueIcon.gameObject.SetActive(true);
        }
        SpriteName = sprite != null ? sprite.name : null;
        billboard = copy.GetComponentInChildren<BillboardTowardsPlayer>(true) != null;
        Components ??= string.Join(",", copy.GetComponentsInChildren<Component>(true).Select(c => c.GetIl2CppType().Name).Distinct());
        tag = copy;
        return true;
    }

    // Instantiates the prefab under an inactive holder so no component enables before its Scannables (AR scan targets that
    // register themselves on enable) are switched off; then detaches it as a scene-root object of its own.
    private static CharacterNameDisplayUi Inactive(CharacterNameDisplayUi prefab)
    {
        var holder = new GameObject("Toolkit quest marker holder");
        holder.SetActive(false);
        var copy = Object.Instantiate(prefab, holder.transform, false);
        foreach (var scannable in copy.GetComponentsInChildren<Nivalis.Scanning.Scannable>(true)) scannable.enabled = false;
        copy.transform.SetParent(null, false);
        Object.Destroy(holder);
        return copy;
    }

    // Native placement: the follow point's x/z at head height plus the display's head offset; faces the camera unless the prefab does.
    private void Place(Character npc, CharacterNameDisplay display, CharacterNameDisplayUi copy)
    {
        var head = display.head != null ? display.head : npc.Communication?.Head;
        if (head == null) return;
        var follow = display.followTransform;
        var anchor = follow != null ? follow.position : head.position;
        Transform rect = copy.canvasRect != null ? copy.canvasRect : copy.transform;
        rect.position = new Vector3(anchor.x, head.position.y + display.headOffset, anchor.z);
        var camera = Camera.main;
        if (!billboard && camera != null) rect.rotation = camera.transform.rotation;
    }

    // Native fade: full within fadeDistanceRange.x, hidden beyond .y, hidden while the game hides its UI.
    private void Fade(CharacterNameDisplay display, CharacterNameDisplayUi copy)
    {
        var player = QuestCandidates.PlayerPosition();
        float? distance = player == null ? null : Vector3.Distance(player.Value, display.transform.position);
        float alpha = distance == null ? 0 : FadeAlpha(distance.Value, display.fadeDistanceRange);
        if (copy.group != null) copy.group.alpha = alpha;
        bool uiShown = Singleton<UIManager>.InstanceExist(out var ui) && ui.GlobalUIVisibilityOverride;
        if (copy.canvas != null) copy.canvas.enabled = uiShown && alpha > 0;
        Fading = new { Distance = distance, Alpha = alpha, UiShown = uiShown, Range = new[] { display.fadeDistanceRange.x, display.fadeDistanceRange.y },
            RenderMode = copy.canvas != null ? copy.canvas.renderMode.ToString() : null };
    }

    // Same curve as CharacterNameDisplay.DoUpdate: 1 nearer than range.x, 0 beyond range.y, linear in between.
    private static float FadeAlpha(float distance, Vector2 range)
    {
        if (range.x > distance) return 1;
        if (distance > range.y || range.x == range.y) return 0;
        return Mathf.Clamp01((distance - range.y) / (range.x - range.y));
    }

    // Destroys the overlay.
    public void Hide()
    {
        if (tag == null) { tag = null; return; }
        Object.Destroy(tag.gameObject);
        tag = null;
    }
}
