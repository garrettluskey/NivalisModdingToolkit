using NivalisModdingToolkit;

// Session pinning and identity matching for mod-owned quest roles.
public sealed class QuestNpcResolverTests
{
    private const string Guid = "6e8473ab-a788-4b15-bede-9f3251c1fb44";
    private static readonly NpcIdentitySpec Person = new("person", Guid, null, null, null, 0);
    private static readonly NpcIdentitySpec Cook = new("selector", null, "Male009", "1_Lowtown", new QuestPoint(0, 0, 0), 6);

    private static NpcFacts Npc(int id, string name = "Male009 (Clone)", float x = 1, string? guid = null,
        bool story = false, bool vendor = false, bool talking = false, string scene = "1_Lowtown") =>
        new(id, name, scene, x, 0, 0, guid, guid == null ? null : "Elna Schuhart", null, true, true, story, vendor, talking, false);

    [Fact]
    public void PersonMatchesGuidWithOrWithoutHyphens()
    {
        var result = new QuestNpcResolver().Resolve("q/giver", Person, new[] { Npc(1), Npc(2, "BusinessWoman (Clone)", guid: Guid.Replace("-", "").ToUpperInvariant()) });
        Assert.Equal(("resolved", 2), (result.Status, result.InstanceId!.Value));
    }

    [Fact]
    public void SelectorPicksNearestEligibleInSceneAndRadius()
    {
        var loaded = new[] { Npc(1, x: 5), Npc(2, x: 2), Npc(3, x: 1, vendor: true), Npc(4, x: 1, scene: "2_Other"), Npc(5, x: 9), Npc(6, "Female002 (Clone)", x: 0) };
        var result = new QuestNpcResolver().Resolve("q/cook", Cook, loaded);
        Assert.Equal(("resolved", 2, 2, 1), (result.Status, result.InstanceId!.Value, result.Matches, result.Ineligible));
    }

    [Fact]
    public void PinsUntilThePinnedCharacterDisappearsOrBecomesIneligible()
    {
        var resolver = new QuestNpcResolver();
        Assert.Equal(2, resolver.Resolve("q/cook", Cook, new[] { Npc(1, x: 5), Npc(2, x: 2) }).InstanceId);
        var pinned = resolver.Resolve("q/cook", Cook, new[] { Npc(1, x: 0.5f), Npc(2, x: 2) });
        Assert.True(pinned.Pinned);
        Assert.Equal(2, pinned.InstanceId);
        Assert.Equal(1, resolver.Resolve("q/cook", Cook, new[] { Npc(1, x: 0.5f), Npc(2, x: 2, talking: true) }).InstanceId);
        resolver.Clear();
        Assert.False(resolver.Resolve("q/cook", Cook, new[] { Npc(1, x: 0.5f) }).Pinned);
    }

    [Fact]
    public void ReportsAbsentIneligibleAndAmbiguous()
    {
        var resolver = new QuestNpcResolver();
        Assert.Equal("absent", resolver.Resolve("q/giver", Person, new[] { Npc(1) }).Status);
        Assert.Equal("ineligible", resolver.Resolve("q/giver", Person, new[] { Npc(1, guid: Guid, story: true) }).Status);
        Assert.Equal("ambiguous", resolver.Resolve("q/giver", Person, new[] { Npc(1, guid: Guid), Npc(2, guid: Guid) }).Status);
    }
}

// The rule Click-to-Hello and quests share for crowd targets.
public sealed class CrowdEligibilityTests
{
    [Theory]
    [InlineData(true, false, false, false, true, null)]
    [InlineData(true, true, false, false, true, "has-story")]
    [InlineData(true, false, true, false, true, "vendor")]
    [InlineData(true, false, false, true, true, "in-conversation")]
    [InlineData(false, false, false, false, true, "no-name-display")]
    [InlineData(true, false, false, false, false, "no-head")]
    public void AppliesExclusions(bool display, bool story, bool vendor, bool talking, bool head, string? expected) =>
        Assert.Equal(expected, CrowdEligibility.Rejection(display, story, vendor, talking, head));

    [Fact]
    public void WorkingCharactersAreExcluded() =>
        Assert.Equal("working", CrowdEligibility.Rejection(true, false, false, false, true, working: true));

    [Fact]
    public void WorkingCharactersCanBeQuestRoles() =>
        Assert.Null(CrowdEligibility.QuestRoleRejection(new NpcFacts(1, "Random Male 05_2 (Clone)", "13_Stacks", 0, 0, 0,
            "72ff6c16-0976-4a1c-ae13-6249abab2c98", "Rollant Rakes", null, true, true, false, false, false, true, Working: true)));

    [Theory]
    [InlineData("Chef-1 (Clone)", "Chef-1")]
    [InlineData("Random Male 04(Clone)(Clone)", "Random Male 04")]
    [InlineData("Razlo", "Razlo")]
    public void PrefabKeyDropsCloneSuffix(string name, string key) => Assert.Equal(key, CrowdEligibility.PrefabKey(name));

    [Theory]
    [InlineData("/quest-candidates", 1)]
    [InlineData("/mod-quests", 2)]
    public void QuestRoutesAreReadOnlyGets(string path, int which)
    {
        Assert.Equal(which == 1 ? ApiRoute.QuestCandidates : ApiRoute.ModQuests, ApiRequest.Classify("GET", null, path, null).Route);
        Assert.Equal(405, ApiRequest.Classify("POST", null, path, null, true).StatusCode);
    }
}

// Static guard: mod code must not call native save or quest-state writers (Phase 1 is mod-owned).
public sealed class NativeWriteGuardTests
{
    private static readonly string[] Forbidden =
    {
        "SerializationManager", "AutoSave(", "SaveGlobalSave", "DeleteSave", "WriteToPacket", "StartQuest(", "FailQuest(",
        "CompleteQuestImmediate", "ForceCompleteQuest", "AddLoadedQuests"
    };

    [Fact]
    public void ModSourcesDoNotCallNativeSaveOrQuestWriters()
    {
        string root = QuestSpecFileTests.RepoRoot();
        var hits = new[] { "API", "Modules", "Base" }
            .SelectMany(dir => Directory.GetFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(file => Forbidden.Where(token => File.ReadAllText(file).Contains(token)).Select(token => $"{Path.GetRelativePath(root, file)}: {token}"))
            .ToList();
        Assert.True(hits.Count == 0, "Native write calls need Phase 2 approval:\n" + string.Join("\n", hits));
    }

    // Calls that would run the story manager, fire the dialogue-end event quests listen to, or patch the game (PHASE0 G3).
    private static readonly string[] DialogueDrivers =
    {
        "OnDialogueEnd", "dialogueEndEvent", "OnDialogueRequest", "StartDialogue", "ProcessDialogueRequest",
        "OnCurrentStepChoicePicked", "ReportChoicePicked", "EOnChoiceMade.Call", "EOnNewPageShown.Call", "HarmonyLib", "HarmonyPatch"
    };

    [Fact]
    public void QuestPlaybackOnlyFeedsTheDialogueWindowDetachedPages()
    {
        string root = QuestSpecFileTests.RepoRoot();
        var files = Directory.GetFiles(Path.Combine(root, "Modules", "ClickToHello"), "*.cs")
            .Concat(Directory.GetFiles(Path.Combine(root, "API", "Quests"), "*.cs"));
        var hits = files.SelectMany(file => DialogueDrivers.Where(token => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file), $@"\b{System.Text.RegularExpressions.Regex.Escape(token)}\b"))
            .Select(token => $"{Path.GetRelativePath(root, file)}: {token}")).ToList();
        Assert.True(hits.Count == 0, "Quest playback must not drive native dialogue:\n" + string.Join("\n", hits));
        // Character stays null so CharacterDialogueHistoryManager records (and saves) nothing for mod pages.
        string menu = File.ReadAllText(Path.Combine(root, "Modules", "ClickToHello", "NativeDialogueMenu.cs"));
        var assigned = System.Text.RegularExpressions.Regex.Matches(menu, @"\bCharacter\s*=\s*([\w.]+)").Select(m => m.Groups[1].Value);
        Assert.All(assigned, value => Assert.Contains(value, new[] { "null", "Nivalis.Character" }));
    }

    // State the game's interaction, story or crowd AI reads, or that its saves persist (PHASE0 G3, G7). The marker is visual only.
    private static readonly string[] MarkerForbidden =
    {
        "hasStory =", "randomDialogue", "UpdateDisplayActive", "UpdateDialogueDisplay", "OnCharDialogue", "SetDialogueTree",
        "DialogueIconObject", "currentDialogueTree =", "SetTask", "CurrentAction", "set_Position", "SnapTo", "MyGhost", "AddQuestPoint"
    };

    // The speaker hold may only use the native dialogue-action path (PHASE0 G7): no story events, simulator pause flag,
    // direct action/task/schedule changes, moves, quest points or save calls.
    private static readonly string[] HoldForbidden =
    {
        "_isPaused", "IsPaused", "DialogueStartListener", "DialogueEndListener", "dialogueStartEvent", "dialogueEndEvent", "Invoke(",
        "SetTask", "SwitchAction(", "SwitchAgentAction", "set_CurrentAction", "set_Position", "SnapTo", "position =",
        "AddQuestPoint", "Save("
    };

    // Assignments the hold must never make (the pending slot is written only through PendingDialogueSlot's raw field writes).
    private static readonly string[] HoldAssignments = { "personSchedule", "State", "state", "Character", "CurrentAction", "dialogueAction" };

    [Fact]
    public void SpeakerHoldOnlyUsesTheNativeDialogueAction()
    {
        string dir = Path.Combine(QuestSpecFileTests.RepoRoot(), "Modules", "ClickToHello");
        string code = File.ReadAllText(Path.Combine(dir, "NativeSpeakerHold.cs")) + File.ReadAllText(Path.Combine(dir, "PendingDialogueSlot.cs"));
        var hits = HoldForbidden.Where(code.Contains)
            .Concat(HoldAssignments.Where(field => System.Text.RegularExpressions.Regex.IsMatch(code, $@"\.{field}\s*=(?!=)"))).ToList();
        Assert.True(hits.Count == 0, "The speaker hold must stay on the native dialogue-action path:\n" + string.Join("\n", hits));
        Assert.Contains("SwitchToDialogueAction(", code);
        Assert.Contains("PreventSaving.Override(", code);
    }

    [Fact]
    public void QuestMarkerOnlyChangesNameTagVisuals()
    {
        string marker = File.ReadAllText(Path.Combine(QuestSpecFileTests.RepoRoot(), "Modules", "ClickToHello", "NativeQuestMarker.cs"));
        var hits = MarkerForbidden.Where(marker.Contains).ToList();
        Assert.True(hits.Count == 0, "The quest marker must stay purely visual:\n" + string.Join("\n", hits));
    }
}
