# Speaker hold during a mod conversation (G7) - 2026-11-18

Question: how does native dialogue stop the NPC, turn it to the player and animate it, and can a mod conversation use the same mechanism without writing story, quest, dialogue-history or save state?

Method: static disassembly of the installed build with `.tools/il2dump` (LibCpp2IL + Iced). Two extra modes were used from a scratch copy: `dref:<VA>` (methods whose RIP-relative operand hits a metadata-usage slot, to find every reader/writer of a type) and `mname:<text>`. Addresses are for the installed build.

## How native dialogue holds the NPC

1. Clicking an NPC runs `StartDialogueInteraction.DoInteraction` -> `StartDialogue(player)` (`182E25270`). It raises its `invokeOnInteraction` `DialogueEvent` with `DialogueEventArgs{Character = _character, DialogueTree, prevDialGUID = _currentTreePin, transform}`.
2. `AgentSimulatorPauseHandler.DialogueStartListener` (`183373040`) listens to the dialogue-start event. If its simulator's `_isPaused` is not set, the tree is not one it skips, and `args.Character.RuntimeData.MyGhost` resolves, it:
   - writes `ghost.state.PendingDialogue = args` (a `Nullable<DialogueEventArgs>` at ghost+0xD0, `has_value` at +0xF0),
   - calls `Ghost.InvokeStatePropertyChanged()`,
   - calls `AgentGhostSimulator.SwitchToDialogueAction(ghost)`,
   - sets `_isPaused = true` (despite the name it is only this handler's "a dialogue is running" flag: no simulator method reads offset 0x3C).
3. `SwitchToDialogueAction` (`1833712D0`) returns if the ghost's current action type already is `dialogueAction`, else `SwitchAction(ghost, dialogueAction, 0, null)`.
4. `DoDialogueActionType`:
   - state factory `<Initialize>b__1_0` (`182E3C070`): captures the previous action, a clone of its state and the priority index, and copies `PendingDialogue.Value` (it throws if unset, so the slot must be written first).
   - `MeetsRequirements` (`1830D8E00`): `PendingDialogue.HasValue` and the ghost's needs inside the action's range. `UpdateCurrentAgentAction` interrupts an interruptible action whose requirements fail.
   - `DoDialogueSubAction.Enter` (`182E3C3D0`): issues `StartConversationCommand` towards the player ghost's dialogue spot; `Tick` (`182E3C4D0`) keeps running while `PendingDialogue.HasValue`.
   - `ExitDialogueSubAction.Enter` issues `StopConversationCommand`; `Exit` (`182E3C670`) restores the captured previous action, state and priority.
5. The view: `Character.ExecuteCommand` runs `Character.StartConversation` for `StartConversationCommand` (stop, face the player) and, for `StopConversationCommand`, logs "Stopped conversation with player", `ResetActions` and `SetTask`.
6. Talk animation: `CharacterCommunication.StartPlayerTalk` (`1809E6B80`, a `DialogueUI.EOnNewPageShown` listener) calls `StopTalk` and, unless `args.isPhoneCall`, `StartTalk(args, target, false)` when `IsPlayerDialogue && IsConversation`. `DisplayLine` sets `isPhoneCall = (Speaker != null && Speaker != step.Character) || step.IsMessage`, so a mod page with a speaker but no `Character` counts as a phone call and gets no talk animation from that listener.
7. Release: `AgentSimulatorPauseHandler.DialogueEndListener` (`1833731F0`) zeroes the slot (all four fields and `has_value`), calls `InvokeStatePropertyChanged`, and clears `_isPaused`. The next simulator tick interrupts the dialogue action (requirements fail), runs `ExitDialogueSubAction`, and the NPC resumes its captured action.

## Readers and writers of the slot

`dref` over the `Nullable<DialogueEventArgs>` method slots (`get_HasValue`, `get_Value`, `.ctor`): only `DoDialogueActionType` (factory, `MeetsRequirements`, `DoDialogueSubAction.Tick`), `AgentSimulatorPauseHandler.DialogueStartListener`, and `DialogueTreeProgressManager`, which uses its own `_currentDialogueEventArgs` field (0x70), not the ghost's. `AgentGhost.LoadInternal` zeroes the slot on load.

## Persistence

- `AgentState.Save` (`183373310`) writes needs and timers (offsets 0x0-0x1C), `HeldItem`, `CurrentPriorityIndex`, `personSchedule` and `LastSleepCheckTime`. It does **not** write `PendingDialogue` (0x20), so the slot is never saved.
- What a save could capture is the current action: `AgentGhost.SaveInternal` saves the action type and state, and `DoDialogueActionType.State.Save` logs an error and writes the ghost reference, the previous action type and the priority. On load the slot is empty, so the action exits at once and restores the previous action. Native dialogue has the same short window after its window closes.
- `AgentGhostSimulator.WriteToPacket` is an empty stub, so `_isPaused` is not saved.

## Route used (`Modules/ClickToHello/NativeSpeakerHold.cs`, `PendingDialogueSlot.cs`)

`QuestConversationRunner` asks an injected `ISpeakerHold` to hold the speaker when the menu opens, to animate each line once it is verified on screen, and to release it on every stop path before it closes the menu. The native implementation:

1. Takes `PlayerInputManager.PreventSaving.Override(owner)`, the same in-memory lock `DialogueUI` takes while open. It is kept until the ghost has left the dialogue action after release (at most 10 s).
2. Writes the slot exactly as `DialogueStartListener` does: `Character` = the NPC's Person (or null), `DialogueTree` = null, `prevDialGUID` = a mod marker string, `transform` = the NPC, `has_value` = 1. The writes are raw (with the GC write barrier) because Il2CppInterop's `Nullable<T>` wrapper boxes through `il2cpp_value_box`, which unwraps nullables. The offsets come from il2cpp field metadata and are cross-checked against interop reads of two neighbouring state fields before any write.
3. Calls `InvokeStatePropertyChanged()` and `SwitchToDialogueAction(ghost)`, then checks that the ghost's action type is the simulator's `dialogueAction`. If not, it clears the slot and the conversation plays unheld.
4. On each rendered line, if the view is in conversation with the player, it calls `StopTalk(false)` and `StartTalk({isPhoneCall = false, text}, target, false)`, the calls `StartPlayerTalk` makes for native lines (view only: IK target, talk/emotion weights, SALSA text sync, an async talk timer).
5. Release clears the slot only if it still holds the mod marker, as `DialogueEndListener` does, and calls `InvokeStatePropertyChanged`. The game's own AI then exits the action and restores the previous one.

Not used, on purpose: the dialogue start/end events and listeners (they would reach quest objectives and the story manager), `_isPaused` (a stale flag would make the native listener skip the next real dialogue, or keep a mod-held ghost pending forever after a takeover), `SwitchAction`, `SetTask`, positions, schedules, quest points and Harmony.

## Why it is safe

- **No story, quest or history writes.** The slot has no reader in the story manager. `DialogueEventArgs` is never raised as an event, so `DialogueTreeProgressManager`, `CharacterMeetManager`, quest `DialogueQuest` trackers and inspiration awards never see it. `step.Character` stays null (G3), so `CharacterDialogueHistoryManager` still records nothing.
- **Cannot start native dialogue or raise the dialogue-end event.** Only `SwitchToDialogueAction`, `InvokeStatePropertyChanged`, `StartTalk`/`StopTalk` and the lock override are called. None of their bodies (above) reach `OnDialogueRequest`, `ProcessDialogueRequestNow` or `DialogueUI`'s end handler.
- **Cannot persist past close.** The slot is never saved. The dialogue action is the only saveable trace, and saving stays blocked from engagement until the ghost has left that action (or 10 s after release, with the slot already clear). A save after that timeout would store a dialogue action that exits at once on load (as for native dialogue).
- **Takeover.** If the game writes its own pending dialogue for the NPC, the hold sees that the marker is gone and stops without clearing. If the ghost already has a pending dialogue, or is still in a dialogue action, the hold waits or refuses.
- **Abort paths.** Every runner stop (pick, Escape or close, takeover, unrendered page, failed page, reset, scene change, new gameplay load) calls `Release` before `Close`. Hotreload, module disable and a module failure call `Dispose`, which clears the slot and drops the lock at once. Any exception inside the hold does the same.

`NativeWriteGuardTests.SpeakerHoldOnlyUsesTheNativeDialogueAction` fails if the hold code mentions the events, listeners, pause flag, `SwitchAction`, `SetTask`, position, schedule, quest-point or save calls, or assigns state, action or `Character` fields.

## Live status

See PHASE0 G7 (hold and release observed; facing and talk animation at click range pending).
