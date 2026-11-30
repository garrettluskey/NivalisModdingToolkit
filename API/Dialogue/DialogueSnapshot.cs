using Nivalis;
using Nivalis.Dialogue;
using UnityEngine;
using SceneCharacter = Nivalis.Character;

namespace NivalisModdingToolkit;

internal static class DialogueSnapshot
{
    public static object Capture(Action<string> log)
    {
        int skipped = 0;
        var ui = DialogueUI._instance;
        bool uiAvailable = ui != null && IsLoaded(ui.gameObject);
        bool open = uiAvailable && ui!._isOpen;
        bool visible = open && ui!._isVisible && IsShown(ui);
        CurrentDialogue? current = null;
        if (open && ui!._currentStepData != null)
        {
            try { current = ReadCurrent(ui, log, ref skipped); }
            catch (Exception error)
            {
                skipped++;
                log($"Could not inspect current player dialogue: {error.Message}");
            }
        }

        var bubbles = new List<OverheadBubble>();
        var characters = SceneCharacter.instances;
        if (characters != null)
        {
            foreach (var character in characters)
            {
                try
                {
                    if (character == null || !IsLoaded(character.gameObject) || !character.gameObject.activeInHierarchy) continue;
                    var display = character.NameDisplay;
                    var bubble = display == null ? null : display._uiDialogueInstance;
                    if (bubble == null || !IsShown(bubble) || bubble.nameText == null) continue;
                    string text = bubble.nameText.text;
                    if (string.IsNullOrWhiteSpace(text)) continue;
                    var communication = character.Communication;
                    var position = character.transform.position;
                    bubbles.Add(new OverheadBubble(character.GetInstanceID(), character.name, character.gameObject.scene.name,
                        character.Type.ToString(), display!.person == null ? null : display.person.articyTechnicalName,
                        text, communication != null && communication._IsConversation_k__BackingField,
                        communication != null && communication.IsPlayerDialogue, new Point(position.x, position.y, position.z)));
                }
                catch (Exception error)
                {
                    skipped++;
                    log($"Could not inspect an overhead dialogue bubble: {error.Message}");
                }
            }
        }

        return new
        {
            CapturedAt = DateTimeOffset.Now,
            Scope = "Current player dialogue display and active overhead dialogue bubbles in loaded scenes; no story graph traversal or condition evaluation",
            Available = uiAvailable || characters != null,
            Skipped = skipped,
            PlayerDialogue = new
            {
                UiAvailable = uiAvailable,
                IsOpen = open,
                IsVisible = visible,
                IsPhoneCall = open && ui!._isInCallDialogue,
                Current = current
            },
            OverheadCount = bubbles.Count,
            OverheadBubbles = bubbles.OrderBy(bubble => bubble.CharacterInstanceId).ToArray()
        };
    }

    private static CurrentDialogue ReadCurrent(DialogueUI ui, Action<string> log, ref int skipped)
    {
        var step = ui._currentStepData;
        var line = step.Dialogue?.TryCast<DialogueWithChoices>();
        var tree = step.DialogueTree?.TryCast<DialogueTree>();
        var choices = new List<DialogueChoice>();
        if (step.Choices != null)
        {
            for (int index = 0; index < step.Choices.Count; index++)
            {
                try
                {
                    var choice = step.Choices[index];
                    if (choice == null) continue;
                    DialogueChoiceUI? control = null;
                    if (ui._choiceInstances != null)
                    {
                        foreach (var candidate in ui._choiceInstances)
                            if (candidate != null && candidate._choiceIndex == index && IsShown(candidate))
                            { control = candidate; break; }
                    }
                    var button = control == null ? null : control.button;
                    choices.Add(new DialogueChoice(index, choice.articyID, choice.Text, choice.Enabled,
                        control != null, control == null || control.choiceText == null ? null : control.choiceText.text,
                        button != null && button.isActiveAndEnabled && button.IsInteractable(),
                        button == null ? null : button.GetInstanceID()));
                }
                catch (Exception error)
                {
                    skipped++;
                    log($"Could not inspect dialogue choice {index}: {error.Message}");
                }
            }
        }

        // Read the already-presented text and speaker, rather than evaluating dialogue nodes.
        return new CurrentDialogue(line?.articyGuid, tree?.articyGuid,
            ui.speakerName == null ? null : ui.speakerName.text,
            ui._currentSpeaker == null ? null : ui._currentSpeaker.articyTechnicalName,
            step.Character == null ? null : step.Character.articyTechnicalName,
            ui.contentText == null ? null : ui.contentText.text,
            ui.contentText == null ? null : ui.contentText.maxVisibleCharacters,
            step.IsMessage, choices.Count, choices.ToArray());
    }

    private static bool IsLoaded(GameObject obj) => obj.scene.IsValid() && obj.scene.isLoaded;

    private static bool IsShown(Component component)
    {
        if (!component.gameObject.activeInHierarchy) return false;
        foreach (var group in component.GetComponentsInParent<CanvasGroup>())
            if (group.enabled && group.alpha <= 0.01f) return false;
        var canvas = component.GetComponentInParent<Canvas>();
        return canvas == null || canvas.isActiveAndEnabled;
    }

    private sealed record CurrentDialogue(string? ArticyLineId, string? ArticyTreeId,
        string? SpeakerName, string? SpeakerTechnicalName, string? CharacterTechnicalName,
        string? Text, int? MaxVisibleCharacters, bool IsMessage, int ChoiceCount, DialogueChoice[] Choices);

    private sealed record DialogueChoice(int Index, string? ArticyId, string? Text, bool ConditionEnabled,
        bool Visible, string? DisplayedText, bool Interactable, int? ButtonInstanceId);

    private sealed record OverheadBubble(int CharacterInstanceId, string ObjectName, string Scene,
        string CharacterType, string? SpeakerTechnicalName, string Text,
        bool IsConversation, bool IsPlayerDialogue, Point Position);
}
