# Features

Detailed behavior, controls, and limits for each toolkit module.

## NPC Inspector

Launch the game with the plugin installed and load a save.

- **F8** opens/closes the list. Opening captures and exports a new snapshot.
- **F9** refreshes and exports, even with the list closed.
- **Page Up / Page Down** browse the snapshot, nearest to the main camera first.
- **F10**, while the list is open, includes/excludes inactive objects (such as pooled NPCs) and refreshes.
- **F7** forces a code reload (also retries a failed module). Successful deployments reload automatically within one second.

Full results are written to `BepInEx/NivalisModdingToolkit/npcs.json` under the game folder; each refresh replaces that file. Errors and export confirmations go to `BepInEx\LogOutput.log`.

The snapshot covers `Nivalis.Character` objects in **all loaded scenes**, including persistent objects, because Unity can split a district across scenes. It excludes prefab assets and, by default, inactive GameObjects. It is a snapshot, not a live tracker; refresh after moving or changing districts. The main menu may have zero NPCs.

Rows include object name, session-local instance ID, scene/handle, hierarchy path, simulation category, active/enabled flags, position, camera distance, dialogue-component presence, and head-transform path. Object names are not verified story/display names. `Real`, `FakeWithMove`, and `FakeWithoutMove` are game simulation categories, not named/unnamed classifications. Dialogue-component presence also does not prove a character has available dialogue. Instance IDs and hierarchy paths are diagnostic references, not persistent save identifiers.

NPC inspection does not modify game state or saves. The click prototype temporarily changes an NPC's overhead display. API menu commands invoke native controls and have the same effects as using those menus. Opening the inspector overlay does not pause the game or capture its controls. The tool writes its JSON report, requested screenshots, and log entries.

## Settings → Modules

![The Modules tab in the game's Settings menu](images/module-settings.png)

The native Settings menu has a **Modules** tab with separate switches for:

- **NPC Inspector**: enables the F8/F9/F10 inspector controls and overlay.
- **Local API**: starts/stops the loopback HTTP listener, including screenshot capture and menu navigation.
- **Click-to-Hello**: enables/disables crowd greetings and clears the current greeting when disabled (development-only; omitted from release zips).
- **Scene Object Editor (F6)**: enables the separate scene editing module. Off by default; F6 explicitly opens editing mode after enabling it.
- **No-clip (F5)**: enables the free-flight toggle described below. Off by default.

**Apply** saves and activates the choices. **Reset** discards pending edits. **Restore Default** enables Inspector, Local API, and Click-to-Hello, and disables Scene Object Editor and No-clip; press Apply to activate the defaults. Switching away from the tab and returning discards unapplied module edits. Each feature has a separate hotloaded DLL.

Choices are stored in `BepInEx/config/NivalisModdingToolkit/modules.json` and survive restarts and hotreloads. The Modules tab stays available even when every feature is disabled. The tab uses cloned native tab/checkbox/button styles and the game's tab controller. Its Unity event listeners and controls are removed during module replacement, before installing the new tab. A hotreload returns a selected Modules tab to Gameplay and discards unapplied changes.

## Per-module settings

Each module row includes a Settings button. It is enabled when the loaded module implements `IModuleSettings`; modules with no settings (NPC Inspector and Local API today), or disabled/unloaded modules, show a disabled button. Enable a module with the main Apply button before editing its settings.

Click-to-Hello exposes **Click range** (1–20 metres, default 8) and **Bubble duration** (1–10 seconds, default 3). Use the popup's minus/plus buttons, then Apply to save and use the values. Cancel discards the draft. Applying these settings is independent of the main feature-enable toggles. Duration changes affect new greetings; an already visible bubble keeps its existing expiry.

Values persist in `BepInEx/config/NivalisModdingToolkit/click-to-hello.json` and survive reloads/restarts. Closing Settings, changing tabs, or reloading/disabling the owning module closes the popup and discards pending edits. The popup blocks background menu controls and restores them on close.

The base runtime renders numeric `NumberSetting` descriptors provided through the permanent `IModuleSettings` contract. Modules validate and persist their own values in `ApplySettings`; they do not register UI delegates or native objects for this popup. Other setting types can extend this contract when needed.

## No-clip

Enable **Settings → Modules → No-clip (F5)** and Apply. On foot and outside dialogue, **F5** toggles flight; it is refused while a dialogue is open or while driving a boat. While flying, WASD moves through walls and floors without gravity, **E** rises and **Q** descends (E is also the interact key). A label at the top of the screen shows while it is on.

This is the game's own unused developer mode (`PlayerCharacterController.State = NoClip`, which `ToggleNoClip` flips and nothing in the game calls): it turns the player's CharacterController off and moves the transform directly. The mod sets only that state and takes the same `PreventSaving` lock the dialogue window uses, so **saving and autosaves are blocked while flying** and a save can never record the player inside geometry or mid-air. F5 again, disabling the module, or F7 returns to normal movement and unblocks saving; landing inside geometry can leave you stuck, so turn flight back on and move clear. A hotreload of this feature keeps you flying. If the game itself leaves the state (new gameplay load), the mod releases its lock and never switches a different controller.

## Scene Object Editor

Enable **Settings → Modules → Scene Object Editor (F6)** and Apply. Close Settings, then press **F6** to open the editor. The native panel owns the pause/cursor request, and game input actions are suspended while editing. F6, Escape, or **Close editor** releases those controls so you can walk to another viewpoint. Opening a menu/dialogue, the inspector, or losing game focus closes editing mode; edits remain until reset.

| Control | Action |
|---|---|
| Left-click outside the panel | Select an existing environmental prop within 30 m. Uses colliders, with mesh-bounds picking for decorative meshes without colliders. |
| Parent / Child buttons, or ] / [ | Expand or narrow the selection along the clicked prop's hierarchy. LOD groups are selected as complete props by default. |
| Place cube / Place sphere | Create a 1 m primitive at the camera-centre surface, or 3 m ahead. |
| Ctrl+D / Copy | Copy the selected prop's meshes and collider shapes, offset 0.5 m along world X. |
| P, pointing outside the panel | Place the selection against the pointed surface, or 3 m ahead. |
| Arrow keys | Move one step along world X/Z. |
| Page Up / Page Down | Move one step vertically. |
| Step button | Cycle 0.25 m, 1 m, and 0.05 m increments. |
| Rotate button | Rotate 15 degrees around world Y. |
| Delete / Delete button | Hide the selected object and its collider reversibly. |
| Ctrl+Z / Undo | Reverse the most recent edit. |
| Reset session | Reverse every edit and remove editor-created objects. |

Existing environmental props such as crates, equipment, and container groups are supported, including **nested meshes, LOD groups, and CPU-unreadable static batches**. Parent/Child selection lets you choose an individual mesh or its larger prop group; a yellow screen-space bounds rectangle shows the selected extent. Groups are limited to 256 transforms, 128 mesh renderers, and 30 m bounds. Scene-container names beginning with `_` stop parent traversal. Characters, rigidbodies, animation, skinned meshes, cameras, and gameplay scripts within the selected subtree remain protected. A scene/streaming script on an ancestor no longer excludes every decorative prop beneath it.

Moving a native prop creates a script-free visual/collider replacement and reversibly hides the original renderers/colliders. The original GameObjects, transforms, scripts, and static batch assets stay intact. Static geometry is drawn using its original mesh, renderer matrix, materials, and individual submesh ranges; copying never duplicates the entire combined city mesh. Copies use the highest LOD and preserve box/sphere/capsule/mesh collider shapes, with a bounds box when no collider exists. Trigger logic, gameplay scripts, native object identity, LOD switching, and baked lighting are not reproduced; lighting and performance can differ from native batching. Picked meshes without colliders use approximate bounds selection.

Edits are **session-only** and are all reversed when this feature is disabled/reloaded, the coordinator reloads (including F7), or the active scene changes. Closing F6 alone keeps edits and their colliders. No save data is written. The 256-edit limit retains every inverse instead of silently dropping undo history; Undo or Reset frees capacity. To edit a parent overlapping a previous edit, undo that earlier edit first.

After deploying the coordinator once with `./build.sh --deploy`, update this feature independently with `./build.sh --module SceneObjectEditor --deploy`. No permanent host change or game restart is required. Opt-in `./build.sh --module SceneObjectEditor --verify-editor --deploy` runs reversible checks on temporary groups and a copy of a loaded static-batched crate; native props are never moved/deleted by tests. During dialogue, copies remain offscreen and input tests are skipped. The test writes read-only hierarchy diagnostics and an isolated prop preview to `BepInEx/NivalisModdingToolkit/editor-inspection.json` and `editor-prop-preview.png`. Check `PASS Scene Object Editor live checks` in the BepInEx log, then redeploy without `--verify-editor`.

## Click greeting prototype

Development-only feature (`ClickToHello`, not included in release packages).

With menus and the inspector closed, aim at a nearby fake NPC and **left-click**. Background characters without the game's `hasStory` flag show **Hello** for three seconds using the game's `CharacterNameDisplay.UpdateDialogueDisplay` overhead text. Locked mouse-look targets screen centre; otherwise it uses the mouse position. Range is eight world units.

Walking background characters may be classified as `Real`; simulation type is not used to decide whether they can be greeted.

Picking scans the game's character registry, rather than all loaded resources, and uses a body-sized volume based on the NPC's feet and head, allowing crowd characters without colliders to be selected. Solid colliders between the camera and that volume block selection. Vendors (including pooled vendor instances) and characters already in a conversation are excluded. Only one greeting is shown at a time; another click replaces it. Closing/reloading the module removes its greeting, without clearing text that ambient dialogue has taken over.

## Quest pipeline (Phase 1, mod-owned)

Development-only feature (not included in release packages).

Deployed mod quests play through Click-to-Hello in the game's own dialogue menu. Clicking the NPC whose step is current opens the menu with that NPC's name and the step's lines one page at a time, then the step's replies (or Continue). The step advances only when a reply is picked; closing or interrupting the menu changes nothing. The menu never opens over another menu or native dialogue, pauses time and blocks menu shortcuts and saving through the window's own locks, and never touches story trees, quests or saves (see [`Quests/PHASE0.md`](../Quests/PHASE0.md) G3). Crowd NPCs with nothing quest-related to say still get the overhead **Hello**.

[`Quests/README.md`](../Quests/README.md) defines the agent pipeline. New quests use `context.md`, one executable `A4-spec.json` and a compact `review.md` for independent reviews and verification. [`Quests/PHASE0.md`](../Quests/PHASE0.md) records identity/save evidence and the remaining live verification, save-scoped progress, and native quest integration gates.

- `GET /quest-candidates` lists active characters, nearest to the player first. Each row has a session-local `InstanceId` (diagnostic only), `PrefabKey`, scene, position, and the Person asset/technical name when assigned. `Identity` is either a `person` with the save-persisted `PersonGuid`, or a `selector` (prefab + scene) for pooled crowd NPCs without a Person. `Eligible`/`Rejection` apply the same crowd rule as Click-to-Hello: no vendors, `hasStory` NPCs, characters in conversation, or characters without a name display/head.
- `GET /mod-quests` reads `BepInEx/NivalisModdingToolkit/quests/*.json`, validates each spec with the offline validator, and resolves each role against loaded characters. Selector roles pick the nearest eligible match and stay pinned until reload, an active-scene change, or the pinned NPC becomes ineligible. It is read-only. Click-to-Hello provides generic session-only playback. `Playable` describes the current step; it does not certify live acceptance. See [Quests/README.md](../Quests/README.md) for the talk/reset test hook and lifecycle limits.
- `./build.sh --quest <slug> --deploy` runs the quest-spec tests. It then atomically copies `Quests/<slug>/A4-spec.json` to `BepInEx/NivalisModdingToolkit/quests/<slug>.json` if changed; modules are not built.
- `Quests/tools/save-baseline.sh` records a hashed manifest (`manifest.tsv`) and backup of the save folder in `G:/.tmp/nivalis-saves`, or compares the folder against a manifest (`--compare`). It never writes into the Steam-cloud-synced save folder. Differences are not attributed, because autosaves also write there.

`dotnet test` validates every `Quests/*/A4-spec.json`. The validator rejects session-local IDs, unresolved identities, unknown fields (including retired evidence blocks), invalid flow, and any `native-*`, item, or money capability. `NativeWriteGuardTests` fails if mod code references native save or quest writers. `python Tests/Integration/quest_pipeline_smoke.py` checks both endpoints live.
