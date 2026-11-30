using Nivalis;

namespace NivalisModdingToolkit;

internal static class QuestSnapshot
{
    public static object Capture(Action<string> log)
    {
        var quests = new List<QuestRow>();
        int skipped = 0, skippedObjectives = 0;
        bool exists = Singleton<QuestManager>.InstanceExist(out var manager);
        var active = exists ? manager._activeQuests : null;
        var completed = exists ? manager._completedQuests : null;
        bool available = active != null && completed != null;
        if (active != null && completed != null)
        {
            ReadQuests(active, "active");
            ReadQuests(completed, "completed");
        }
        return new
        {
            CapturedAt = DateTimeOffset.Now,
            Scope = "Runtime quests retained by QuestManager in its active and completed collections; excludes unstarted quest definitions. Objective progress is the native display text/value, not a completion percentage.",
            Available = available, Skipped = skipped, SkippedObjectives = skippedObjectives,
            Count = quests.Count, Quests = quests.OrderBy(quest => quest.Number).ThenBy(quest => quest.Id).ToArray()
        };

        void ReadQuests(Il2CppSystem.Collections.Generic.Dictionary<string, RuntimeQuest> source, string collection)
        {
            foreach (var entry in source)
            {
                try
                {
                    var runtime = entry.Value;
                    if (runtime == null) throw new InvalidOperationException("Runtime quest is missing.");
                    var definition = runtime.Quest;
                    var objectives = new List<ObjectiveRow>();
                    ReadObjectives(runtime.ActiveSubQuests, "active", entry.Key, objectives);
                    ReadObjectives(runtime.CompletedSubQuests, "completed", entry.Key, objectives);
                    ReadObjectives(runtime.PausedSubQuests, "paused", entry.Key, objectives);
                    quests.Add(new QuestRow(entry.Key, collection, runtime.currentState.ToString(),
                        runtime.QuestNumber, runtime.pinned, definition == null ? null : definition.name,
                        definition == null ? null : definition.ArticyQuestGuid,
                        definition == null ? null : definition.Title,
                        definition == null ? null : definition.Description, objectives.ToArray()));
                }
                catch (Exception error)
                {
                    skipped++;
                    log($"Could not inspect {collection} quest {entry.Key}: {error.Message}");
                }
            }
        }

        void ReadObjectives(Il2CppSystem.Collections.Generic.List<RuntimeQuest.SubQuestTrackerPair>? source,
            string collection, string questId, List<ObjectiveRow> result)
        {
            if (source == null) return;
            for (int index = 0; index < source.Count; index++)
            {
                try
                {
                    var pair = source[index];
                    var objective = pair.SubQuest;
                    if (objective == null) throw new InvalidOperationException("Objective definition is missing.");
                    var tracker = pair.Tracker;
                    var dialogue = objective.TryCast<DialogueQuest>();
                    var progress = new List<ProgressRow>();
                    // Retired trackers may no longer have the live dependencies used by their display getters.
                    if (tracker != null && tracker._IsInitialized_k__BackingField)
                    {
                        var multiple = tracker.CurrentMultipleProgress;
                        if (multiple != null && multiple.Length > 0)
                        {
                            foreach (var line in multiple) AddProgress(line);
                        }
                        else AddProgress(tracker.CurrentProgress);
                    }
                    result.Add(new ObjectiveRow(objective.articyId, objective.GetIl2CppType().Name,
                        collection, tracker == null ? null : tracker._State_k__BackingField.ToString(),
                        tracker != null && tracker._IsInitialized_k__BackingField,
                        tracker == null ? null : tracker._WasSkipped_k__BackingField,
                        objective.ProgressText, objective.ProgressDescription, objective.TargetCount, progress.ToArray(),
                        dialogue?.dialogueArticyGuid, dialogue == null ? null : dialogue.completeOnDialogueEnd));

                    void AddProgress(SubQuest.ProgressDisplayInfo? line)
                    {
                        if (line == null) return;
                        string? value = line.Value?.ToString();
                        if (line.Label != null || value != null) progress.Add(new(line.Label, value));
                    }
                }
                catch (Exception error)
                {
                    skippedObjectives++;
                    log($"Could not inspect {collection} objective {index} of quest {questId}: {error.Message}");
                }
            }
        }
    }

    private sealed record QuestRow(string Id, string Collection, string State, int Number, bool Pinned,
        string? ObjectName, string? ArticyId, string? Title, string? Description, ObjectiveRow[] Objectives);
    private sealed record ObjectiveRow(string? Id, string Type, string Collection, string? State,
        bool TrackerInitialized, bool? WasSkipped, string? Text, string? Description, int TargetCount, ProgressRow[] Progress,
        string? DialogueId, bool? CompleteOnDialogueEnd);
    private sealed record ProgressRow(string? Label, string? Value);
}
