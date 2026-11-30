# Dialogue menu feasibility (G3) - 2026-11-18

Question: can mod quest steps play in the native `DialogueUI` (speaker name, line, reply buttons) without running, advancing or completing native story trees, quests or save state?

Method: the decompiled stubs in `.tools/` have signatures only. Method bodies were read from `GameAssembly.dll` with BepInEx's own LibCpp2IL + Iced: metadata method pointers, field offsets and metadata-usage annotations (`.tools/il2dump`, run offline against Unity 2020.3.49f1 metadata). Addresses below are for the installed build. Findings are static analysis of x64 code; live confirmation is listed separately.

## How DialogueUI is fed

- `DialogueUI.Start` subscribes `OnDialogueRequest`, `OnDialogueStep` and `OnDialogueEnd` to `DialogueTreeProgressManager.OnNewDialogue/OnNewDialogueStep/OnDialogueEnd`. The UI is a view; the manager drives it through these events only.
- `OnDialogueRequest(args)` jumps to `OnDialogueStart(phone)` (`1830CB310`): `UIWindow.Open`, then takes `PlayerInputManager` override locks for menu shortcuts (`_preventMenuShortcutsLock`) and saving (`_preventSavingLock`). With `phone=false` it waits for player arrival (or a timeout) before `OnProperDialogueStart`; with `phone=true` it calls `OnProperDialogueStart` at once. `OnProperDialogueStart` stops that wait, shows the child canvas and displays `_currentStepData` if set.
- `OnDialogueStep(step)` (`1830CA970`) stores `_currentStepData = step`, sets up the relation widget only if `step.Character` is set, and calls `DisplayLine` when the canvas is visible.
- `DisplayLine` reads `step.Text`, `step.Speaker` (`Person.DisplayedName`, portrait, and `Person.RuntimeData` for the relation widget when the speaker changes), prints the text, raises `DialogueUI.EOnNewPageShown`, then `DisplayChoices`.
- `DialogueStepDisplayData.Text/PausesTime` read the `IDialogue` in `step.Dialogue`; `Speaker` casts it to `IDialogueSpeakerNode`. A fresh `DialogueWithChoices` (its constructor only allocates lists; it registers nowhere) holds text, speaker and `pausesTime` (default true).
- `DisplayChoices`: zero choices, or one empty choice, goes to `HandleNoChoices` (full-screen click) and starts `TimeoutRoutine`. Otherwise it instantiates one `DialogueChoiceUI` per choice. The world-character camera anchor is used only when `step.Character` is set.

## Where a picked choice goes

- A reply button runs `<>c__DisplayClass64_1.<DisplayChoices>b__0` (`182E3A440`): it raises `DialogueUI.EOnChoiceMade(ChoiceMadeArgs{choice.articyID, step})`, then calls `ui._currentStepData.ReportChoicePicked(i)`. That sets `lastChoiceIndex` and invokes `step.OnChoicePicked`. It makes no direct call to the manager.
- The full-screen click (`<HandleNoChoices>b__65_0`) and `TimeoutRoutine` (reading-time expiry or the Skip action) call `ReportChoicePicked(-1)` the same way.
- Only the manager subscribes its own step's `OnChoicePicked` to `OnCurrentStepChoicePicked`, which advances `_currentDialogueNode`. Display data built by the mod carries only the mod's delegate, so the manager never sees a mod pick.

## Listeners that could write state, and why mod pages do not trigger them

- `CharacterDialogueHistoryManager.DialogueUIOnEOnNewPageShown/DialogueUIOnEOnChoiceMade` (`1809EBF40`, `1809EBC90`) record into a per-Person dictionary that this manager saves (`WriteToPacket`). Both return immediately when `step.Character` (offset 0x30) is null. Mod pages always leave `Character` null.
- `DialoguePhoneAudioPlayer.OnNewDialogueLine` plays phone audio only.
- `DialogueUI.OnDialogueEnd` invokes the `dialogueEndEvent` ScriptableObject event. Quest objectives with `CompleteOnDialogueEnd` can react to it. The mod never calls `OnDialogueEnd`; it closes with `_currentStepData = null; Close()`, which runs `UIWindow.Close`, clears `_currentSpeaker` and releases both locks (`1830CAC30`). That is the same cleanup `OnDialogueEnd` does after its event.
- `UIWindow.Open/Close` play UI sounds and raise window-state events (`UIWindowManager` open count). `DialogueTreeProgressManager.Update` processes queued calls only when `UIWindowManager.OpenWindowCount == 0` and `IsGameplayMoment`, so queued phone calls wait while the mod menu is open.

## Resulting design (implemented in `Modules/ClickToHello/NativeDialogueMenu.cs`)

1. Refuse to open while `DialogueUI` is open, any `UIWindowManager` window is open, or the manager `IsInDialogue`.
2. Build `DialogueStepDisplayData{Dialogue = new detached DialogueWithChoices, Character = null, Choices = replies, OnChoicePicked = mod delegate}`. Use the Person as speaker only when it has `RuntimeData` (DisplayLine dereferences it); otherwise write the name into `speakerName` directly.
3. `OnDialogueStart(true)` once, then `OnDialogueStep(page)` per line. Stop `_timeoutRoutine` after each page, so lines advance only on player input. That routine also carries the Skip key (`PlayerInputManager.SkipDialogueLineWasPressedThisFrame`), so line pages advance by click only (reviewed 2026-11-18; confirm live).
4. Treat a page as rendered only when the window is visible and `contentText` holds the page text under non-faded canvas groups (and every reply button is shown on reply pages). Any close, takeover by native dialogue (`_currentStepData` replaced), or a page not visible within 3 s ends the conversation with no progress.
5. No Harmony patches. The calls are the UI's own public methods; no story, quest or save API is called.

## Live status

- Deployed 2026-11-18 by hotreload; `GET /mod-quests` reports `dialogue-menu: implemented` and `Runtime.Menu`. Talk hook outcomes observed: `role-not-resolved` (giver ineligible), `nothing-to-say` (brother before step 1).
- **Not yet observed live:** the menu rendering mod text, reply picks, pause/lock restore, Escape behaviour, and the listener diagnostic log line (`Dialogue menu listeners: ...`, written on first open). The user's pause menu was open, the first-step NPC was ineligible, and the session was at not-started, so no menu was opened. Pending manual confirmation.
