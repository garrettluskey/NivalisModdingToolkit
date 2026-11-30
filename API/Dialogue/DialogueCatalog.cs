using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Nivalis;
using Nivalis.Dialogue;
using Nivalis.Dialogue.ArticyImporter;
using Nivalis.Localization;
using UnityEngine;

namespace NivalisModdingToolkit;

internal static class DialogueCatalog
{
    private const int NodeLimit = 1000;

    public static object Capture(DialogueQuery query, Action<string> log)
    {
        int skipped = 0;
        var sources = new List<Source>();
        var indexedTrees = new HashSet<IntPtr>();
        var conversationIds = new Dictionary<IntPtr, string>();
        bool managerAvailable = Singleton<DialogueTreeProgressManager>.InstanceExist(out var manager);
        var conversations = managerAvailable ? manager._storyArcConversationsByArticyId : null;
        var trees = managerAvailable ? manager.AllDialogueTrees : null;
        if (conversations != null)
        {
            foreach (var entry in conversations)
            {
                try
                {
                    var conversation = entry.Value.Item1?.TryCast<Conversation>();
                    if (conversation == null) { skipped++; continue; }
                    var arc = entry.Value.Item2?.TryCast<StoryArc>();
                    var tree = Unwrap(conversation.dialogueTree);
                    if (tree != null) indexedTrees.Add(tree.Pointer);
                    conversationIds[conversation.Pointer] = entry.Key;
                    sources.Add(new Source(entry.Key, "articy", "story", conversation.convName,
                        conversation._Description_k__BackingField, Names(conversation.speakerName),
                        arc?.arcID, arc?.arcName, TreeId(tree), tree, conversation, null));
                }
                catch (Exception error) { Failed($"conversation {entry.Key}", error); }
            }
        }
        if (trees != null)
        {
            foreach (var entry in trees)
            {
                try
                {
                    var tree = entry.Value;
                    if (tree == null || indexedTrees.Contains(tree.Pointer)) continue;
                    string? articyId = TreeId(tree);
                    string? nativeKey = EmptyToNull(entry.Key);
                    string id = articyId ?? nativeKey ?? $"runtime-tree:{tree.Pointer.ToInt64():x}";
                    sources.Add(new Source(id, articyId != null ? "articy" : nativeKey != null ? "runtime-key" : "session-instance",
                        "standalone", nativeKey ?? NativeType(tree), null, Array.Empty<string>(), null, null, articyId, tree, null, null));
                }
                catch (Exception error) { Failed($"dialogue tree {entry.Key}", error); }
            }
        }
        var ambient = Resources.FindObjectsOfTypeAll(Il2CppType.Of<BackgroundNPCConv>());
        foreach (var obj in ambient)
        {
            try
            {
                var definition = obj.Cast<BackgroundNPCConv>();
                string? technical = EmptyToNull(definition.ArticyTechnicalName);
                sources.Add(new Source(technical == null ? $"ambient-instance:{definition.GetInstanceID()}" : $"ambient:{technical}",
                    technical == null ? "session-instance" : "ambient-technical-name", "ambient", technical ?? definition.name,
                    null, definition.speakers == null ? Array.Empty<string>() : definition.speakers.ToArray(),
                    null, null, null, null, null, definition));
            }
            catch (Exception error) { Failed("ambient conversation", error); }
        }

        var objectiveLinks = ReadObjectiveLinks(log, ref skipped);
        var filtered = sources.Where(source => Matches(source, query)).OrderBy(source => source.Id, StringComparer.Ordinal).ToList();
        var questMatches = new Dictionary<string, QuestLink[]>(StringComparer.Ordinal);
        bool questFilterComplete = skipped == 0;
        if (query.QuestId != null)
        {
            var requested = objectiveLinks.Where(link => Same(link.QuestId, query.QuestId) || Same(link.QuestArticyId, query.QuestId)).ToArray();
            filtered = filtered.Where(source =>
            {
                var walk = Walk(source, log, ref skipped);
                questFilterComplete &= !walk.Truncated && walk.UnsupportedTypes.Length == 0;
                var links = MatchObjectives(source, requested, walk).Concat(ReadQuestActionLinks(walk)
                    .Where(link => Same(link.QuestId, query.QuestId) || Same(link.QuestArticyId, query.QuestId))).ToArray();
                questMatches[source.Id] = links;
                return links.Length > 0;
            }).ToList();
        }

        var rows = new List<object>();
        foreach (var source in filtered.Skip(query.Offset).Take(query.Limit))
        {
            try
            {
                var walk = query.IncludeNodes ? Walk(source, log, ref skipped) : null;
                var links = questMatches.TryGetValue(source.Id, out var matched) ? matched
                    : MatchObjectives(source, objectiveLinks, walk).Concat(ReadQuestActionLinks(walk)).ToArray();
                rows.Add(new
                {
                    source.Id, source.IdKind, source.Kind, source.Name, source.Description,
                    IsConditionNode = source.Conversation == null ? (bool?)null : source.Conversation.isConditionNode,
                    source.SpeakerTechnicalNames, source.StoryArcId, source.StoryArcName, source.TreeId,
                    QuestReferences = links,
                    NextConversations = ReadTransitions(source.Conversation, conversationIds),
                    Graph = walk == null ? null : ReadGraph(source, walk)
                });
            }
            catch (Exception error) { Failed($"catalog row {source.Id}", error); }
        }
        return new
        {
            CapturedAt = DateTimeOffset.Now,
            Scope = "All definitions in DialogueTreeProgressManager's existing conversation/tree indexes plus currently loaded BackgroundNPCConv assets. Not guaranteed to include unloaded bundles; no playability/condition evaluation.",
            Available = conversations != null || trees != null || ambient.Length > 0,
            Skipped = skipped,
            CatalogCount = sources.Count, Total = filtered.Count, query.Offset, query.Limit,
            Count = rows.Count, HasMore = (long)query.Offset + query.Limit < filtered.Count,
            QuestReferenceScope = "Explicit CustomQuest DialogueQuest objective references and QuestAdder/QuestEnder node actions. Summaries include root objective references; includeNodes or questId also traverses node objectives and quest actions. Does not infer relationships by names or script text.",
            QuestFilterComplete = questFilterComplete,
            query.IncludeNodes,
            Conversations = rows
        };

        void Failed(string subject, Exception error) { skipped++; log($"Could not inspect {subject}: {error.Message}"); }
    }

    private static bool Matches(Source source, DialogueQuery query) =>
        (query.Kind == "all" || source.Kind == query.Kind)
        && (query.Id == null || Same(source.Id, query.Id))
        && (query.Speaker == null || source.SpeakerTechnicalNames.Any(name => Contains(name, query.Speaker)))
        && (query.Search == null || Contains(source.Id, query.Search) || Contains(source.Name, query.Search)
            || Contains(source.Description, query.Search) || Contains(source.StoryArcName, query.Search));

    private static ObjectiveLink[] ReadObjectiveLinks(Action<string> log, ref int skipped)
    {
        var links = new List<ObjectiveLink>();
        // Cached database plus loaded assets: never call AllQuests/GetAllAssets initialization helpers.
        var quests = new Dictionary<int, Quest>();
        if (QuestDatabase._allItems != null)
            foreach (var quest in QuestDatabase._allItems) if (quest != null) quests[quest.GetInstanceID()] = quest;
        foreach (var obj in Resources.FindObjectsOfTypeAll(Il2CppType.Of<CustomQuest>()))
        { var quest = obj.Cast<CustomQuest>(); quests[quest.GetInstanceID()] = quest; }
        foreach (var quest in quests.Values)
        {
            try
            {
                var custom = quest.TryCast<CustomQuest>();
                if (custom?.subQuests == null) continue;
                foreach (var objective in custom.subQuests)
                {
                    var dialogue = objective?.TryCast<DialogueQuest>();
                    if (dialogue == null || string.IsNullOrWhiteSpace(dialogue.dialogueArticyGuid)) continue;
                    links.Add(new ObjectiveLink(quest.guid?.guid, quest.ArticyQuestGuid, quest.name,
                        dialogue.articyId, dialogue.dialogueArticyGuid, dialogue.completeOnDialogueEnd));
                }
            }
            catch (Exception error) { skipped++; log($"Could not inspect quest dialogue references: {error.Message}"); }
        }
        return links.ToArray();
    }

    private static QuestLink[] MatchObjectives(Source source, ObjectiveLink[] links, WalkResult? walk)
    {
        var nodeIds = walk == null ? null : new HashSet<string>(walk.Nodes.Select(node => NodeId(node)!), StringComparer.OrdinalIgnoreCase);
        return links.Select(link =>
        {
            var kinds = new List<string>();
            if (source.Conversation != null && Same(link.TargetId, source.Id)) kinds.Add("conversation");
            if (Same(link.TargetId, source.TreeId)) kinds.Add("tree");
            if (nodeIds?.Contains(link.TargetId) == true) kinds.Add("node");
            string kind = string.Join("+", kinds);
            return kinds.Count == 0 ? null : new QuestLink(link.QuestId, link.QuestArticyId, link.QuestName,
                link.ObjectiveId, "dialogue-objective", kind, link.TargetId, link.CompleteOnDialogueEnd, null);
        }).Where(link => link != null).Cast<QuestLink>().ToArray();
    }

    private static QuestLink[] ReadQuestActionLinks(WalkResult? walk)
    {
        var links = new List<QuestLink>();
        if (walk == null) return links.ToArray();
        foreach (var node in walk.Nodes)
        {
            var wrappers = node.TryCast<DialogueWithChoices>()?.actionTriggers
                ?? node.TryCast<ConditionDialogueNode>()?.actionTriggers ?? node.TryCast<ScriptingDialogueObj>()?.actionTriggers;
            if (wrappers == null) continue;
            foreach (var wrapper in wrappers)
            {
                var action = Unwrap(wrapper);
                var ending = action?.TryCast<QuestEnder>();
                var quest = action?.TryCast<QuestAdder>()?.quest ?? ending?.quest;
                if (quest == null) continue;
                links.Add(new QuestLink(quest.guid?.guid, quest.ArticyQuestGuid, quest.name, null,
                    ending == null ? "quest-start" : "quest-end", "node", NodeId(node)!, null, ending?.state.ToString()));
            }
        }
        return links.ToArray();
    }

    private static object[] ReadTransitions(Conversation? conversation, Dictionary<IntPtr, string> ids)
    {
        var result = new List<object>();
        if (conversation?.transitions == null) return result.ToArray();
        foreach (var transition in conversation.transitions)
        {
            if (transition == null) continue;
            var target = Unwrap(transition.leadsTo?.nextDialogue)?.TryCast<Conversation>();
            result.Add(new { TargetId = target == null ? null : ids.GetValueOrDefault(target.Pointer) ?? target.guid,
                TargetPinId = transition.leadsTo?.TargetPinID, HasConditions = transition.checkers != null && transition.checkers.Count > 0 });
        }
        return result.ToArray();
    }

    private static WalkResult Walk(Source source, Action<string> log, ref int skipped)
    {
        var queue = new Queue<IDialogue>();
        var roots = new List<string>();
        var visited = new HashSet<IntPtr>();
        var nodes = new List<IDialogue>();
        var unsupported = new HashSet<string>();
        var tree = source.Tree?.TryCast<DialogueTree>();
        if (tree != null)
        {
            Root(Unwrap(tree.entryRoot));
            if (tree.looseRoots != null) foreach (var root in tree.looseRoots) Root(Unwrap(root));
            Root(tree.logicObj?.TryCast<IDialogue>());
        }
        else if (source.Tree?.TryCast<LogicOnlyStoryTree>() is { } logic) Root(logic.logicObj?.TryCast<IDialogue>());
        else if (source.Tree != null) unsupported.Add(NativeType(source.Tree));
        while (queue.Count > 0 && nodes.Count < NodeLimit)
        {
            var node = queue.Dequeue();
            if (!visited.Add(node.Pointer)) continue;
            nodes.Add(node);
            try
            {
                if (node.TryCast<DialogueWithChoices>() is { } line)
                {
                    Enqueue(Unwrap(line.nextDialogue));
                    if (line.choices != null)
                    {
                        foreach (var wrapper in line.choices)
                        {
                            var raw = Unwrap(wrapper);
                            if (raw?.TryCast<Nivalis.Dialogue.DialogueChoice>() is { } choice) Enqueue(Unwrap(choice.nextDialogue));
                            else if (raw != null) unsupported.Add(NativeType(raw));
                        }
                    }
                }
                else if (node.TryCast<ConditionDialogueNode>() is { } condition)
                { Enqueue(Unwrap(condition.nextDialogue)); Enqueue(Unwrap(condition.nextDialogueOnFalse)); }
                else if (node.TryCast<ScriptingDialogueObj>() is { } script) Enqueue(Unwrap(script.nextDialogue));
                else unsupported.Add(NativeType(node));
            }
            catch (Exception error)
            {
                skipped++; unsupported.Add(NativeType(node));
                log($"Could not inspect links in dialogue {source.Id}: {error.Message}");
            }
        }
        return new(roots.Distinct().ToArray(), nodes, queue.Count > 0, unsupported.OrderBy(value => value).ToArray());

        void Root(IDialogue? node) { if (node == null) return; roots.Add(NodeId(node)!); Enqueue(node); }
        void Enqueue(IDialogue? node) { if (node != null && !visited.Contains(node.Pointer)) queue.Enqueue(node); }
    }

    private static object ReadGraph(Source source, WalkResult walk)
    {
        var nodes = new List<object>();
        if (source.Ambient is { } ambient)
        {
            int count = ambient.textLines?.Count ?? 0;
            for (int i = 0; i < Math.Min(count, NodeLimit); i++)
            {
                var line = ambient.textLines![i];
                nodes.Add(new { Id = $"{source.Id}/line/{i}", StableId = false, Type = "ambient-line", Speaker = line.Speaker,
                    Text = line.Line?.Obj?.text, NextId = i + 1 < count ? $"{source.Id}/line/{i + 1}" : null });
            }
            return new { RootIds = count > 0 ? new[] { $"{source.Id}/line/0" } : Array.Empty<string>(),
                NodeLimit, Truncated = count > NodeLimit, UnsupportedTypes = Array.Empty<string>(), Complete = count <= NodeLimit, Nodes = nodes };
        }
        foreach (var node in walk.Nodes)
        {
            var line = node.TryCast<DialogueWithChoices>();
            var condition = node.TryCast<ConditionDialogueNode>();
            var script = node.TryCast<ScriptingDialogueObj>();
            var choices = new List<object>();
            if (line?.choices != null)
            {
                foreach (var wrapper in line.choices)
                {
                    var choice = Unwrap(wrapper)?.TryCast<Nivalis.Dialogue.DialogueChoice>();
                    if (choice == null) continue;
                    string? choiceId = EmptyToNull(choice.ArticyGUID);
                    choices.Add(new { Id = choiceId ?? $"runtime-choice:{choice.Pointer.ToInt64():x}", StableId = choiceId != null,
                        Text = TextVersions(choice.choiceText),
                        NextId = NodeId(Unwrap(choice.nextDialogue)), ConditionScript = choice.rawConditionScript,
                        choice.invertCondition, HasCondition = choice.choiceCondition != null });
                }
            }
            nodes.Add(new { Id = NodeId(node), StableId = !NodeId(node)!.StartsWith("runtime:", StringComparison.Ordinal),
                Type = NativeType(node), Name = line?.theName ?? condition?.theName ?? script?.theName,
                Speaker = line?.speaker == null ? null : line.speaker.articyTechnicalName,
                Text = TextVersions(line?.text), LegacyText = line?.dialogueText,
                NextId = NodeId(Unwrap(line?.nextDialogue ?? condition?.nextDialogue ?? script?.nextDialogue)),
                FalseNextId = NodeId(Unwrap(condition?.nextDialogueOnFalse)), HasCondition = condition != null,
                Choices = choices, Actions = ReadActions(line?.actionTriggers ?? condition?.actionTriggers ?? script?.actionTriggers) });
        }
        return new { walk.RootIds, NodeLimit, walk.Truncated, walk.UnsupportedTypes,
            Complete = !walk.Truncated && walk.UnsupportedTypes.Length == 0, Nodes = nodes };
    }

    private static object[] ReadActions(Il2CppSystem.Collections.Generic.List<Wrapper<TriggeredAction>>? wrappers)
    {
        var actions = new List<object>();
        if (wrappers == null) return actions.ToArray();
        foreach (var wrapper in wrappers)
        {
            var action = Unwrap(wrapper);
            if (action == null) continue;
            var ending = action.TryCast<QuestEnder>();
            var quest = action.TryCast<QuestAdder>()?.quest ?? ending?.quest;
            actions.Add(new { Type = action.GetIl2CppType().Name, QuestId = quest?.guid?.guid,
                QuestArticyId = quest?.ArticyQuestGuid, QuestState = ending?.state.ToString() });
        }
        return actions.ToArray();
    }

    private static string NativeType(Il2CppObjectBase value) => value.Cast<Il2CppSystem.Object>().GetIl2CppType().FullName;
    private static T? Unwrap<T>(Wrapper<T>? wrapper) where T : Il2CppObjectBase =>
        wrapper == null ? null : wrapper.plainObj ?? wrapper.uObj?.TryCast<T>();
    private static string? TreeId(IDialogueTree? tree) => EmptyToNull(tree?.TryCast<DialogueTree>()?.articyGuid
        ?? tree?.TryCast<LogicOnlyStoryTree>()?.articyGuid);
    private static string? NodeId(IDialogue? node) => node == null ? null : EmptyToNull(node.TryCast<DialogueWithChoices>()?.articyGuid
        ?? node.TryCast<ConditionDialogueNode>()?.articyGuid ?? node.TryCast<ScriptingDialogueObj>()?.articyGuid) ?? $"runtime:{node.Pointer.ToInt64():x}";
    private static object? TextVersions(PronounVersionsString? text) => text == null ? null
        : new { He = text.TextHeVersion, She = text.TextSheVersion, They = text.TextTheyVersion };
    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static string[] Names(string? name) => EmptyToNull(name) is { } value ? new[] { value } : Array.Empty<string>();
    private static bool Same(string? left, string? right) => left != null && right != null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    private static bool Contains(string? text, string value) => text?.Contains(value, StringComparison.OrdinalIgnoreCase) == true;

    private sealed record Source(string Id, string IdKind, string Kind, string? Name, string? Description,
        string[] SpeakerTechnicalNames, string? StoryArcId, string? StoryArcName, string? TreeId,
        IDialogueTree? Tree, Conversation? Conversation, BackgroundNPCConv? Ambient);
    private sealed record WalkResult(string[] RootIds, List<IDialogue> Nodes, bool Truncated, string[] UnsupportedTypes);
    private sealed record ObjectiveLink(string? QuestId, string? QuestArticyId, string QuestName,
        string? ObjectiveId, string TargetId, bool CompleteOnDialogueEnd);
    private sealed record QuestLink(string? QuestId, string? QuestArticyId, string QuestName,
        string? ObjectiveId, string RelationKind, string TargetKind, string TargetId, bool? CompleteOnDialogueEnd, string? QuestState);
}
