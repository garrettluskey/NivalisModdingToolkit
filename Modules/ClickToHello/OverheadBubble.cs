using Nivalis;
using UnityEngine;

namespace NivalisModdingToolkit;

// Shows the generic greeting in the game's overhead dialogue display and removes only text it put there.
internal sealed class OverheadBubble : IDisposable
{
    private Character? speaker;
    private CharacterNameDisplay? display;
    private string? text;
    private float expires;

    // What this bubble holds, and whether the game currently renders it (far NPCs may not build a bubble UI).
    public object? Describe()
    {
        if (display == null || speaker == null) return null;
        var ui = display._uiDialogueInstance;
        bool rendered = ui != null && ui.gameObject.activeInHierarchy && ui.nameText != null && ui.nameText.text == text;
        return new { Npc = speaker.name, Text = text, Rendered = rendered, SecondsLeft = Math.Max(0, expires - Time.unscaledTime) };
    }

    // Replaces any current bubble for the given number of seconds.
    public void Show(Character npc, string line, float seconds)
    {
        Clear();
        speaker = npc;
        display = npc.NameDisplay;
        text = line;
        expires = Time.unscaledTime + seconds;
        display.UpdateDialogueDisplay(true, line);
    }

    // Expires the bubble, or drops it when its speaker is gone, pooled away, or taken over by a conversation.
    public void Update()
    {
        if (display == null) return;
        if (speaker == null || !speaker.gameObject.activeInHierarchy || NpcPicker.InConversation(speaker) || Time.unscaledTime >= expires) Clear();
    }

    // Removes the bubble if the game hasn't replaced its text.
    public void Clear()
    {
        if (display == null) return;
        // If ambient dialogue took over, its text and lifetime belong to the game.
        if (speaker != null && !NpcPicker.InConversation(speaker))
        {
            var bubble = display._uiDialogueInstance;
            if (bubble != null && bubble.nameText != null && bubble.nameText.text == text)
                display.UpdateDialogueDisplay(false, "");
        }
        display = null;
        speaker = null;
        text = null;
    }

    // Removes a bubble this instance still owns.
    public void Dispose() => Clear();
}
