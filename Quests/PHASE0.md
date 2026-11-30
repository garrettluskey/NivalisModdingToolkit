# Phase 0 — feasibility evidence and gates

What is established, how, and what still blocks each capability. Re-check a gate only with new evidence; record it here with date and source.

Status key: **open** = blocks the capability; **partial** = usable with stated limits; **closed** = verified live.

| Gate | Capability | Status |
|---|---|---|
| G1 | Cross-session NPC identity | partial |
| G2 | Loaded-save identity and mod-owned persistence (`mod-progress`) | open |
| G3 | Playable mod-owned quests (`dialogue-menu`, `session-progress` playback) | partial (implemented; live acceptance pending) |
| G4 | Native dialogue navigation through `/debug/action` | open |
| G5 | Native quest-log integration (Phase 2) | open |
| G6 | No mod-originated native save writes | closed for current code |
| G7 | Holding a quest NPC: at a fixed spot / during a conversation | spot: open (not feasible); conversation: partial (implemented; live acceptance pending) |

## G1 — NPC identity (partial)

Evidence (2026-11-14, `1_Lowtown`, `GET /quest-candidates`, summary in [`_phase0/quest-candidates-1_Lowtown.json`](_phase0/quest-candidates-1_Lowtown.json)):

- `CharacterNameDisplay.person` refers to a `Nivalis.GhostSystem.Ai.Person` ScriptableObject with a `Guid`. The save model stores a `PersonSave.PersonGuid` (interop binding), so the game itself keys persons by this GUID. Bindings do not prove behaviour; that's why this gate stays partial.
- 203 active characters: 62 had a Person (52 eligible non-story crowd, 7 story, 3 vendors), and 141 had none (115 eligible). Two captures about a minute apart gave identical Person GUID→asset→prefab sets. No GUID appeared twice. 61 of 62 Person names appear in `KnowledgeBase/PEOPLE.md`, mostly as name-only records.
- Crowd NPCs without a Person are pooled prefabs (`Male009 (Clone)` …). They have no stable identity, and a prefab appears several times in a scene.

Decision:

- **`person` identity** (`personGuid`) when the NPC has one. It names an individual.
- **`selector` identity** otherwise: `prefab` key (without `(Clone)`), `scene`, `near` point, and `radius` ≤ 25. It is re-resolved each session and pinned to one instance until the scene changes, the module reloads, or the instance becomes ineligible. Briefs describe such NPCs by role and place ("street cook by the noodle stall"), never as a unique person.
- Instance, character, and snapshot IDs are never persisted. The validator rejects them anywhere in a spec.

Still open: confirm that the same Person GUIDs appear after a save reload and after a district round trip. Implementers should record this in review.md using a disposable save (see G2).

## G2 — Save identity (open)

- Saves are in `%USERPROFILE%\AppData\LocalLow\ION LANDS\Nivalis Nights` as `save_*.sav` or `AUTOSAVE_*.sav`, each with a `.png`. The folder is **Steam-cloud synced** (`steam_autocloud.vdf`).
- No getter for the currently loaded save name was found. `SerializationManager` exposes `Save/Load/AutoSave(string saveName)` and `LoadingInfo.Path`, but its lifetime is unverified. Without a loaded-save key, mod-owned progress can't be scoped per save. **`mod-progress` is gated.**
- Byte-identical saves are **not** a gate. Autosaves rewrite `AUTOSAVE_*` during play, and manual saves change files too.

Test-save procedure (manual; never automated against the live save):

1. Run `Quests/tools/save-baseline.sh`. It writes a hashed manifest (`manifest.tsv`) and backups to `G:/.tmp/nivalis-saves/<stamp>`. The script refuses to write inside the save folder.
2. In game, create or load a **dedicated test slot** (manual save under a new name). Record its file name in review.md.
3. After testing, run `Quests/tools/save-baseline.sh --compare <manifest.tsv>`. Record the differences in review.md, stating that they cannot be attributed: autosaves and manual saves also write there.
4. Restoring a backup is a user decision. Copy files back only with the game closed and the user's explicit approval.

## G3 - Playable mod-owned quests (partial; live acceptance pending)

Approved approach A is implemented by Click-to-Hello QuestPlayback/QuestSession: generic validated specs, session progress, and the `/mod-quests/action` talk/reset test hook. `/mod-quests` reports current playability, progress and `Runtime.Menu`. See README for commands and verification.

**Presentation: `dialogue-menu` (2026-11-18; replaces the retired `overhead-line`).** A step plays in the game's own `DialogueUI`: speaker name, one page per line, then 1-3 authored replies or "Continue". `QuestConversationRunner` depends only on `IDialoguePresenter`; `NativeDialogueMenu` implements it. Progress commits only when a reply is picked on a page verified on screen. Closing, interruption, native takeover, a new gameplay load, reset, scene change or reload commit nothing. This fixes the overhead path's bug of advancing on clicks whose bubble never rendered.

Why calling the native UI cannot write story, quest or save state (evidence: [dialogue-menu-feasibility](_phase0/dialogue-menu-feasibility.md), static disassembly of the method bodies):

- The mod calls only `DialogueUI.OnDialogueStart(true)`, `OnDialogueStep(data)`, `StopCoroutine(_timeoutRoutine)` and `Close()`. It never calls `DialogueTreeProgressManager`, `OnDialogueRequest`, `OnDialogueEnd` or `/debug/action`.
- The display data is built by the mod around a detached `DialogueWithChoices` that is in no tree. A pick reaches only the mod's `OnChoicePicked` delegate; the manager's `OnCurrentStepChoicePicked` is never subscribed, so no story node advances.
- The one save-backed listener of the UI's page/choice events (`CharacterDialogueHistoryManager`) ignores steps without `Character`, and the mod never sets it. `dialogueEndEvent`, which drives `CompleteOnDialogueEnd` objectives, is raised only by `OnDialogueEnd`, which the mod never calls.
- The UI's own `_preventSavingLock` and menu-shortcut lock apply while the menu is open, and its pause flag, exactly as for native dialogue; `Close()` releases them.

Not reproduced by design: native start/end hooks (`HeadsUpDisplayUI`, `PlayerCameraController`, `AgentSimulatorPauseHandler`, `CharacterNameDisplay`) subscribe to the story manager's events, which the mod never raises, so HUD and camera are not switched to dialogue mode. The speaker is held separately through the game's dialogue AI action (G7). Stopping `_timeoutRoutine` also removes the Skip key (keyboard/gamepad) on line pages; those pages advance by click, the reply page by its buttons. Check both live.

Residual risk: a game update could add listeners. On its first open the menu logs the current `EOnNewPageShown`/`EOnChoiceMade` listeners ("Dialogue menu listeners: ..."); compare them with the evidence file after updates.

Offline tests exercise a distinct Lost Umbrella fixture, the shipped Two Ends spec and the menu runner over a fake presenter. These do not prove in-game rendering, player reachability, or a full manual playthrough. Live: deployed and reporting; menu rendering, reply picks, pause/lock release and Escape are not yet observed (pending manual confirmation). Keep those results pending until observed.

Progress is in memory, transferable across feature hotreload within a matching gameplay-manager epoch; disabling the feature or coordinator reload clears it. Runtime uses gameplay-manager identity, not a verified save key. Verify save reload/district transitions on an authorized disposable test slot before claiming their lifecycle behavior. G2 remains open; no save persistence or native quest log integration is provided.

**Quest marker (2026-11-18).** The resolved NPC of each quest's current step gets the game's own name-tag speech icon (`dialogueSprite`, `T_Icons_Tileset_Chat`). It moves when a step finishes and disappears on completion, reset, scene change, new gameplay load, hotreload and module disable. `QuestGuide` (API) chooses who is marked through `IQuestMarker`. `NativeQuestMarker` (Click-to-Hello) draws it, and offline tests use a fake. Static evidence (`.tools/il2dump`):

- Only `StartDialogueInteraction.SetDialogueTree` (and `CharInitCoroutine`, which hides it) writes `CharacterNameDisplayUi.dialogueIcon`. It sets `questSprite` (`T_Icons_Tileset_Quests_Main_!`) when the Person has an active quest point in this scene, otherwise `dialogueSprite`, then shows the icon if a tree is set. No `CharacterNameDisplay` method reads the icon. `DoUpdate` (run from a PlayerLoop system while the display is enabled) only fades/positions the tag, sets the display's own GameObject active to `randomDialogue || hasStory || IsWorking()`, and calls `UpdateRoles`.
- `IsWorking()` = the Person is employed at a property the local player owns and is within working hours. `UpdateRoles` then shows the job (cook/waiter/cleaner/manager) under the name. An on-shift quest NPC is the player's own employee; its icon sits in the same tag above the name, beside the role, as for native employees with dialogue.
- While the game shows the NPC's tag (on shift), the marker turns on that tag's `dialogueIcon` and restores the previous sprite and visibility afterwards. It leaves the icon alone if the game has meanwhile given the NPC story or a tree. Otherwise (crowd NPC off shift: the game deactivates the display) it shows a mod-owned copy of the display's own name-tag prefab: scene root, roles hidden, name and icon shown. The copy is placed and faded with the native formula (head height + `headOffset`, full under `fadeDistanceRange.x`, hidden beyond `.y`, ~7/15 m) and hidden with the game UI. It is instantiated under an inactive holder, and its `Scannable` (AR-scan registry) is disabled before it can enable.
- Never written: `hasStory`, `randomDialogue`, `UpdateDisplayActive`, dialogue trees, interaction, AI or ghost state (guarded by `NativeWriteGuardTests.QuestMarkerOnlyChangesNameTagVisuals`). `GET /mod-quests` `Runtime.Marker` reports mode (`native-tag`/`overlay`), sprite, visibility and fade inputs.

## G7 — Holding a quest NPC (spot: open, not feasible; conversation: partial)

### At a fixed spot (open; not feasible within Phase 1)

Evidence (2026-11-18, static disassembly): crowd characters are views (`Nivalis.GhostSystem.Ai.Agent`) of simulated `AgentGhost`s. Every frame `Agent.LateUpdateAll` calls `UpdateViewCommand` (re-imposes the ghost's current action on the character via `Character.SetTask`) and `SnapToView` (writes the view's position into `Ghost.set_Position`). `Ghost.Save` writes that position/rotation and scene index, and `AgentGhost.SaveInternal` writes `AgentState` (schedule, needs, held item, priority; not `PendingDialogue`) and the current action into the save. Ghosts change scenes on their schedule, and views are pooled when they leave. Native quest NPCs stand still via `RuntimePersonData.AddQuestPoint(Quest, sceneIndex)`, which needs a native `Quest` and the native quest system (G5). So holding needs one of: teleporting the view every frame (saved as ghost position), overriding the ghost's action/schedule (saved), adding a quest point (native quest write), or patching the simulator (Harmony). Each one breaks the no-save-write or no-patch boundary, so no `spot` field exists. Quest NPCs keep their routine. Authors write role text and directions for that, and the marker identifies them within name-tag range. Reopen only with a separate approved study on a disposable save.

### During a mod conversation (partial; implemented 2026-11-18, live acceptance pending)

Evidence: [speaker-hold](_phase0/speaker-hold.md) (static disassembly). Native dialogue does not hold the NPC through the story manager or the window. `AgentSimulatorPauseHandler.DialogueStartListener` writes the ghost's in-memory `state.PendingDialogue` and calls `AgentGhostSimulator.SwitchToDialogueAction`. The game's `DoDialogueActionType` then sends `StartConversationCommand` (the view stops and faces the player), stays while the slot has a value, and on release sends `StopConversationCommand` and restores the captured previous action. `DialogueEndListener` releases by clearing the slot.

Implemented: `QuestConversationRunner` depends on `ISpeakerHold`; Click-to-Hello injects `NativeSpeakerHold`. It makes the same slot write and `SwitchToDialogueAction` call for the clicked NPC only. It plays `StartTalk` on each rendered line (native pages with a speaker but no `Character` count as phone calls, so the game's page listener skips the talk animation). It clears the slot on every stop path before the menu closes. Why this cannot write story, quest, history or save state:

- `PendingDialogue` is never saved (`AgentState.Save` skips it) and has no reader outside `DoDialogueActionType`. The story manager uses its own field. No dialogue event is raised and `step.Character` stays null (G3).
- The only saveable trace is the ghost's current action while it is the dialogue action. Saving is blocked with the same `PlayerInputManager.PreventSaving` override `DialogueUI` uses, from engagement until the ghost has left that action after release (at most 10 s). After a timeout, a save would hold a dialogue action that exits on load because the slot is empty, as with native dialogue.
- Not touched: the dialogue start/end events and listeners, the handler's `_isPaused` flag, `SwitchAction`, `SetTask`, positions, schedules, quest points, Harmony. Guarded by `NativeWriteGuardTests.SpeakerHoldOnlyUsesTheNativeDialogueAction`; runner release order and abort paths are covered with a fake hold in `QuestDialogueTests`.
- Release clears only a slot that still carries the mod's marker, so a native takeover keeps its own hold. Hotreload, module disable and failures release at once (`Dispose`). `GET /mod-quests` `Runtime.Hold.Speaker` reports phase, `InDialogueAction`, `Pending`, `SaveLocked`, `Conversation`, `PlayerDialogue` and refusals.

Limits: only crowd NPCs with an `Agent` ghost can be held. The NPC walks to the player's dialogue spot as in native dialogue. Between conversations quest NPCs still keep their routine (no `spot`).

Live (2026-11-18, `13_Stacks`, Rollant Rakes / `Random Male 05_2`, deployed Click-to-Hello SHA256 `391C26D2…`, talk hook from ~25 m, quest left `not-started`):
- Hold: with the talk hook fired while the NPC walked its route (~3 m/s, away from its two stop points), it stopped within ~1.5 s at (34.63, -96.83) and stayed exactly there while the menu was open. `Speaker`: `holding`, `InDialogueAction: true`, `Pending: true`, `SaveLocked: true`. Player.log shows the game's own `Character.StartConversation` from `Agent.LateUpdateAll`.
- Release: reset closed the menu. The hold went `releasing` and then idle within ~1 s, `SaveLocked` cleared, Player.log shows `Stopped conversation with player`, and the NPC resumed its route ~6 s later. An unrelated coordinator reload during an open menu disposed the module: `Speaker hold: released`, the game's stop log appeared, and the NPC resumed.
- Not observed: facing and the talk animation. `Conversation`/`PlayerDialogue` stayed false at ~25 m, so `StartTalk` was never called (the view's conversation state may need click range; a real click is within ~3 m). Not yet run: Escape, reply pick, native takeover, scene change. These need a manual in-game test.


## G4 — Native dialogue navigation (open)

Live-verified: the teleport and rejection guards of `/debug/action`. Not live-verified: a successful `start-dialogue`, `advance-dialogue`, or `choose-dialogue` pass. These run **native story dialogue**, with normal quest and save consequences. Use them only on a disposable test save, and never treat them as proof that a mod-owned quest works.

## G5 — Native quest integration, Phase 2 (open)

Bindings exist for `QuestManager.StartQuest/FailQuest/ForceCompleteQuest`, `QuestAdder`/`QuestEnder` dialogue actions, and `QuestManagerSave`. Decompiled stubs expose signatures, not method bodies, so they prove nothing about behaviour. Phase 2 needs a separate feasibility study on a disposable save, with user approval, before any spec can request a `native-*` capability. The validator rejects all of them.

## G6 — No mod-originated native save writes (closed for current code)

`NativeWriteGuardTests` fails if code under `API/`, `Modules/`, or `Base/` references native save or quest writers: `SerializationManager`, `AutoSave(`, `StartQuest(`, and others. Mod files are written only under `BepInEx/` (config, reports, screenshots, deployed specs). Exception: `/debug/action start-dialogue/choose-dialogue` invokes native dialogue handlers, which can apply the game's own quest/save consequences (G4). The `dialogue-menu` presenter uses DialogueUI display methods only and is not an exception (see G3); `NativeWriteGuardTests.QuestPlaybackOnlyFeedsTheDialogueWindowDetachedPages` fails if Click-to-Hello or `API/Quests` references story-manager, dialogue-end, choice-report or Harmony entry points, or sets a non-null `Character`.
