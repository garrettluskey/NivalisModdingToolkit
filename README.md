# Nivalis Modding Toolkit

BepInEx plugin for Nivalis Nights mod authors: an NPC inspector, a local API for game data/screenshots/menu navigation/debug actions, a scene object editor and no-clip. The repository also holds the development-only Click-to-Hello feature (crowd greetings and mod-quest playback) and the quest authoring pipeline, which are not part of the release.

Players: see [Package/README.md](Package/README.md), which ships in the release zip. Maintainers: see [RELEASING.md](RELEASING.md). Module authors (other mods can add their own hot-reloading modules): see [docs/MODULES.md](docs/MODULES.md) and [examples/HelloModule](examples/HelloModule).

## Click greeting prototype

With menus and the inspector closed, aim at a nearby fake NPC and **left-click**. Background characters without the game's `hasStory` flag show **Hello** for three seconds using the game's `CharacterNameDisplay.UpdateDialogueDisplay` overhead text. Locked mouse-look targets screen centre; otherwise it uses the mouse position. Range is eight world units.

Walking background characters may be classified as `Real`; simulation type is not used to decide whether they can be greeted.

Picking scans the game's character registry, rather than all loaded resources, and uses a body-sized volume based on the NPC's feet and head, allowing crowd characters without colliders to be selected. Solid colliders between the camera and that volume block selection. Vendors (including pooled vendor instances) and characters already in a conversation are excluded. Only one greeting is shown at a time; another click replaces it. Closing/reloading the module removes its greeting, without clearing text that ambient dialogue has taken over.

## Use

Launch the game with the plugin installed and load a save.

- **F8** opens/closes the list. Opening captures and exports a new snapshot.
- **F9** refreshes and exports, even with the list closed.
- **Page Up / Page Down** browse the snapshot, nearest to the main camera first.
- **F10**, while the list is open, includes/excludes inactive objects (such as pooled NPCs) and refreshes.
- **F7** forces a code reload (also retries a failed module). Successful deployments reload automatically within one second.

## Settings → Modules

![The Modules tab in the game's Settings menu](docs/images/module-settings.png)

The native Settings menu has a **Modules** tab with separate switches for:

- **NPC Inspector**: enables the F8/F9/F10 inspector controls and overlay.
- **Local API**: starts/stops the loopback HTTP listener, including screenshot capture and menu navigation.
- **Click-to-Hello**: enables/disables crowd greetings and clears the current greeting when disabled.
- **Scene Object Editor (F6)**: enables the separate scene editing module. Off by default; F6 explicitly opens editing mode after enabling it.
- **No-clip (F5)**: enables the free-flight toggle described below. Off by default.

**Apply** saves and activates the choices. **Reset** discards pending edits. **Restore Default** returns each installed module to the default it declares. Saved switches of modules that are not installed are kept. Press Apply to activate the defaults. Switching away from the tab and returning discards unapplied module edits. Each feature has a separate hotloaded DLL.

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

Choices are stored in `BepInEx/config/NivalisModdingToolkit/modules.json` and survive restarts and hotreloads. The Modules tab stays available even when every feature is disabled. The tab uses cloned native tab/checkbox/button styles and the game's tab controller. Its Unity event listeners and controls are removed during module replacement, before installing the new tab. A hotreload returns a selected Modules tab to Gameplay and discards unapplied changes.

Full results: `BepInEx/NivalisModdingToolkit/npcs.json` under the game folder. Each refresh replaces that file. Errors and export confirmations go to `BepInEx\LogOutput.log`.

The snapshot covers `Nivalis.Character` objects in **all loaded scenes**, including persistent objects, because Unity can split a district across scenes. It excludes prefab assets and, by default, inactive GameObjects. It is a snapshot, not a live tracker; refresh after moving or changing districts. The main menu may have zero NPCs.

Rows include object name, session-local instance ID, scene/handle, hierarchy path, simulation category, active/enabled flags, position, camera distance, dialogue-component presence, and head-transform path. Object names are not verified story/display names. `Real`, `FakeWithMove`, and `FakeWithoutMove` are game simulation categories, not named/unnamed classifications. Dialogue-component presence also does not prove a character has available dialogue. Instance IDs and hierarchy paths are diagnostic references, not persistent save identifiers.

NPC inspection does not modify game state or saves. The click prototype temporarily changes an NPC's overhead display. API menu commands invoke native controls and have the same effects as using those menus. Opening the inspector overlay does not pause the game or capture its controls. The tool writes its JSON report, requested screenshots, and log entries.

## Local HTTP API

The module starts an API at `http://127.0.0.1:18940/`, available even with the inspector panel closed:

- `GET /health`: status, API version, module build ID, active scene, and panel visibility.
- `GET /npcs`: fresh snapshot of active NPCs in all loaded scenes.
- `GET /npcs?includeInactive=true`: also includes inactive scene objects, including pooled NPCs.
- `GET /quests`: retained runtime quests and their current objectives/progress.
- `GET /quest-candidates`: NPC identity (Person GUID or prefab selector) and crowd eligibility, for quest authoring.
- `GET /mod-quests`: deployed mod-owned quest specs, their validation, and live NPC role resolution.
- `GET /dialogue`: browse conversation definitions and their explicit quest references.
- `GET /dialogue/current`: current player conversation display and ambient overhead speech.
- `GET /items`: loaded item definitions and existing player inventory contents.
- `GET /recipes`: loaded recipe definitions and available recipe state.
- `GET /screenshot`: captures the game and its UI as a PNG response.
- `GET /ui`: describes visible menu controls and creates a snapshot for navigation.
- `POST /ui/action`: performs one menu command against a snapshot, as described below.

The bash examples use `curl` and [`jq`](https://jqlang.org/) (Git Bash ships curl; on Windows install jq with `winget install jqlang.jq`).

```bash
curl -s --max-time 10 http://127.0.0.1:18940/npcs | jq '.Npcs[] | {InstanceId, ObjectName, CharacterType, Position}'
```

```python
import json
from urllib.request import urlopen

with urlopen('http://127.0.0.1:18940/npcs', timeout=10) as response:
    npcs = json.load(response)['Npcs']
```

The API uses the same snapshot fields as the JSON export, with PascalCase keys. Each request captures new data on Unity's main thread; HTTP responses are written asynchronously. API captures do not change the panel's filter/page or overwrite `npcs.json`. `includeInactive` defaults to false independently of the panel setting. `Skipped` reports objects that could not be inspected. Instance IDs are session-local; the NPC population can change between calls.

Responses: 200 success, 400 invalid arguments, 403 disallowed browser origin or missing command header, 404 unknown route, 405 wrong HTTP method, 409 stale/unavailable UI target, 500 internal error, 504 screenshot timeout. Errors return an `Error` string. No CORS permissions are granted. The listener binds only to IPv4 loopback and requires no login; local programs can use it. Requests need the game to keep processing Update callbacks, so use client timeouts if the game is suspended or loading. A main-menu NPC snapshot may be empty.

Reload closes the old listener and opens the replacement on the same address; an in-flight request may need retrying. If port 18940 is occupied, the inspector stays usable and logs the API failure; free the port and press F7. Closing the game stops the API.

With the game running, `python Tests/Integration/api_smoke.py` checks live responses and request validation.

## Game-data getters

Quests, Dialogue, Items, and Recipes are read-only GET endpoints under the existing **Local API** switch. Each returns `CapturedAt`, `Scope`, `Available`, and `Skipped`. `Available=false` distinguishes an absent/uninitialized data source from an available source with no records. Record-level failures are logged and counted rather than hiding the rest of the snapshot. These endpoints do not start conversations, evaluate dialogue choices, advance quests, grant items, or craft recipes.

`/quests` returns `Count` and `Quests` from the quest manager's active and completed runtime collections. Records include IDs, native state, number, pinned status, title/description, and active/completed/paused objectives. Dialogue objectives also expose their native `DialogueId` and `CompleteOnDialogueEnd` flag. Objective progress preserves the game's display labels/values; it is not a computed completion percentage. `SkippedObjectives` counts objective read failures separately. Unstarted quest definitions are outside this endpoint's scope.

The native model separates authored `Quest`/`SubQuest` definitions and `QuestConnection` flow from save-specific `RuntimeQuest`/`ProgressTracker` state. Keep those separate when planning custom content: quest/objective IDs and dialogue/tree/node IDs are references, while pinned status, active/completed/paused objectives, and tracker progress belong to the save. This getter does not yet serialize the full quest-definition connection graph.

`/dialogue` browses definitions from the existing dialogue manager's conversation/tree indexes and loaded ambient conversation assets. It returns `Conversations` with stable native IDs where available, names, assigned speaker technical IDs, story-arc metadata, tree IDs, conversation transitions, and explicit quest references. Native story conversations can be condition-only nodes; `IsConditionNode` exposes that flag where applicable. Catalog availability does not mean a conversation is currently playable. Conditions are not evaluated, and unloaded bundles may contain additional definitions.

| Query parameter | Meaning |
|---|---|
| `search` | Case-insensitive substring of ID, name, description, or story-arc name; not full dialogue text. |
| `id` | Exact catalog ID, case-insensitive. |
| `speaker` | Substring of an assigned speaker's native technical ID/name, as returned in `SpeakerTechnicalNames`. |
| `questId` | Exact native quest GUID or Articy quest ID. Follows explicit objective references and quest-start/end actions. |
| `kind` | `all` (default), `story`, `standalone`, or `ambient`. |
| `offset`, `limit` | Page position and size; summaries default to 25, maximum 100. |
| `includeNodes` | `true` returns stored graph details; defaults to false. Graph pages default to 5, maximum 10. |

`CatalogCount` is the indexed source count, `Total` is the number matching filters, and `Count` is the returned page size. `HasMore` indicates another page. Invalid, duplicate, or unknown filters return 400.

```bash
# Browse a page, then inspect one returned definition.
base=http://127.0.0.1:18940
id=$(curl -s "$base/dialogue?kind=story&limit=25" | jq -r '.Conversations[0].Id | @uri')
curl -s "$base/dialogue?id=$id&includeNodes=true"

# Browse dialogue linked to a quest returned by /quests.
quest_id=$(curl -s "$base/quests" | jq -r '.Quests[0].Id | @uri')
curl -s "$base/dialogue?questId=$quest_id&includeNodes=true&limit=5"
```

Graph detail includes roots, nodes, pronoun-specific text, choices, outgoing links, condition metadata, and action descriptors. Quest references preserve `RelationKind` (`dialogue-objective`, `quest-start`, `quest-end`), `TargetKind`, `TargetId`, and the objective ID when applicable. A native ID can identify both a conversation and its tree, so `TargetKind` can contain combined kinds. Summary-only requests include root objective links; `questId` filtering or `includeNodes=true` also walks reachable nodes and quest actions. `QuestFilterComplete` reports incomplete traversal during quest filtering.

Each graph reports `Complete`, `Truncated`, `UnsupportedTypes`, and its 1,000-node limit. These describe traversal coverage, not a lossless editable serialization of all native behavior. IDs marked as session fallbacks and ambient line indices are not persistent authoring IDs. This API is read-only; creating/updating custom dialogue remains future work. `python Tests/Integration/dialogue_catalog_smoke.py` verifies catalog filters and graph response structure.

`/dialogue/current` separates `PlayerDialogue` from `OverheadBubbles`. The player section reports UI availability/open/visible state, phone-call state, and the currently presented speaker, text, line/tree IDs, and choices. Each choice includes its cached condition flag, displayed text/visibility, interactivity, and button instance ID when present. These IDs can be matched with a fresh `/ui` snapshot; this getter does not select a choice. The overhead section reports active speech bubbles with their character IDs, scene, position, text, and conversation flags. This endpoint reads current display state, not the complete story graph or dialogue history.

`/items` returns `Count` and `Items` for currently loaded item assets, including asset IDs/GUIDs, localized display text, raw base prices, and item flags. This is not an exhaustive catalog of every asset on disk. `PlayerInventories`, `InventoryAvailable`, and `InventoryCount` describe existing player inventory components in loaded scenes, separately from the catalog. Each inventory reports initialization, raw money, and item quantities/stack counts. Shop, venue, and other storage containers are excluded. Raw prices/money use the game's stored units; asset instance IDs are session-local.

`/recipes` returns `Count` and `Recipes` for currently loaded meal and ingredient recipe assets. `Kind` distinguishes the two. Records include authored/default inputs, output items and amounts, meal slot/processing/tag constraints, and applicable flags, unlock costs/prerequisites, or cooking time. Customized venue/runtime recipe variants are excluded. `KnownStateAvailable` reports whether the existing meal discovery list is available; a meal's `Known` is its membership in that list. Ingredient recipes and unavailable discovery state use `Known=null`. Loaded recipes are not automatically classified as known/unlocked, and all raw quantities/timing/costs retain native units.

```bash
base=http://127.0.0.1:18940
for endpoint in quests dialogue items recipes; do curl -s "$base/$endpoint" > "$endpoint.json"; done
```

`python Tests/Integration/data_smoke.py` checks all four response envelopes and rejects mutation/cross-origin requests. The endpoint-specific smoke scripts check their detailed structures. All game reads occur on Unity's main thread; snapshots can change naturally as the game progresses.

## Screenshots and menu navigation

These capabilities are API-only and use the existing **Local API** switch. They live in the hotloaded module; no host changes or additional hotkeys are needed.

```bash
base=http://127.0.0.1:18940
curl -s --max-time 15 "$base/screenshot" -o game.png
view=$(curl -s "$base/ui")
jq '.Controls[] | {Id, Name, Label, Selected, CanSelect, CanClick}' <<<"$view"

# Open the native Settings menu using the observation just read.
curl -s -X POST -d '' -H 'X-Nivalis-Toolkit: 1' "$base/ui/action?action=open-settings&snapshot=$(jq -r .SnapshotId <<<"$view")"
```

Screenshot responses are `image/png` at the game's rendering resolution. [Unity's screenshot API](https://docs.unity.cn/2020.1/Documentation/ScriptReference/ScreenCapture.CaptureScreenshot.html) captures the game frame; it does not capture other desktop windows. The mod retains each capture under `BepInEx/NivalisModdingToolkit/screenshots` with a unique filename. It waits for a complete PNG, with an eight-second deadline, without blocking Update while waiting for the file. Requests are handled sequentially, so a pending screenshot can delay other API requests. Reloading/disabling the API cancels pending waits.

`GET /ui` returns `SnapshotId`, rendering dimensions, visible panels, and `Controls`. Each control includes its session-local `Id`, native type, name, text label, selection/interactivity state, optional toggle `IsOn`, bounds, and `CanSelect`/`CanClick`. Coordinates use screenshot pixels with the origin at the top left. A listed control can be disabled, clipped, or covered; act only when the corresponding capability is true. The API verifies native raycast results again before acting.

Every command uses `POST /ui/action` with query parameters and the header **`X-Nivalis-Toolkit: 1`**. The body is unused. Supply `snapshot=<SnapshotId>` from a fresh `GET /ui` and one of:

| `action` | Additional parameters | Behavior |
|---|---|---|
| `open-settings` | None | Opens the native Settings panel. |
| `close-settings` | None | Requests the normal native close behavior, including any unsaved-change prompt. |
| `click` | `id=<control Id>` | Selects and dispatches a pointer click to an unblocked control. |
| `select` | `id=<control Id>` | Focuses an unblocked control without activating it. |
| `submit` | None | Sends Submit to the selection observed in the snapshot. |
| `move` | `direction=up`, `down`, `left`, or `right` | Sends native directional navigation to the observed selection. |
| `cancel` | None | Sends Cancel through the selected control's handler hierarchy; returns 409 if unsupported. |

A snapshot permits one command attempt. Another UI snapshot, a command attempt, module replacement, or an active-scene change makes older snapshots stale. Re-read `/ui` after each command and wait for controls to become ready during fades. `submit`, `move`, and `cancel` also reject a selection changed since the observation. The native navigation graph can leave focus unchanged or point behind another menu; blocked destinations are rejected and the original focus is restored. Explicit `select` by control ID is available when directional navigation is unsuitable.

Commands are issued on Unity's main thread and preserve native button/toggle behavior. Turning **Local API** off through a menu stops the listener, so that action's HTTP connection can close before a reply. The Modules tab remains usable locally to turn it back on.

`python Tests/Integration/ui_smoke.py` checks request guards and captures a PNG. With no pending settings edits, `python Tests/Integration/ui_smoke.py --navigate-settings` additionally exercises Settings/Modules navigation and restores the original tab and visibility. Captures default to `.tools/api-screenshot.png`; use `--output <path>` to choose the test artifact location.

## Build and install

Requires a .NET SDK, bash (Git Bash on Windows) and BepInEx 6 Unity IL2CPP x64 (tested with be.793). Launch the game once after installing BepInEx to generate `BepInEx/interop`. Then run (`./build.sh --help` lists every option):

```bash
./build.sh --deploy --install-host
# For a different installation:
./build.sh --game-dir 'D:/Games/Nivalis Nights' --deploy --install-host
```

The host installs to `BepInEx/plugins/NivalisModdingToolkit/NivalisModdingToolkit.dll`, and the runtime and features to its `modules/` folder as `*.module` files (BepInEx only loads `*.dll`, so it never loads them itself). For the first installation, save and close the game before running `--deploy --install-host`, then launch it again. The build script refuses to replace a changed host while the game is running. For subsequent C# changes in `Modules/`, `API/`, or `Base/Runtime/`, run:

```bash
./build.sh --deploy
```

The running host detects a changed module file by content hash. No restart or keypress is required. The overlay title and BepInEx log show the loaded build ID. Panel visibility and the inactive filter survive replacement of the NPC Inspector feature; rows are captured again and pagination resets. Reloading the base runtime (including F7) restarts all features and closes the inspector. The build script publishes only after a successful compilation, atomically replaces the module, and refuses changed host code unless `--install-host` is supplied.

To uninstall, close the game and remove `BepInEx/plugins/NivalisModdingToolkit`. Reports, screenshots and deployed quests live in `BepInEx/NivalisModdingToolkit`, and settings in `BepInEx/config/NivalisModdingToolkit`; both may also be removed. The BepInEx loader can remain installed.

Built against this installation's generated game bindings; game updates may require rebuilding. Uses the standard BepInEx `BasePlugin.AddComponent` pattern and Unity resource enumeration, without game-method patches or a ModKit dependency.

## Hotload boundary

`Base/Host/` is permanent: the BepInEx plugin, one registered Unity component, the module contract, and the reload controller. Changes there require `--install-host` and a restart. `Base/Runtime/` compiles into the coordinator DLL. Each folder under `Modules/` builds its own feature DLL, loaded from bytes into a separate collectible `AssemblyLoadContext`. LocalApi compiles the API sources; NpcInspector also compiles the shared NPC reader. Features share only the permanent host contract and existing game/framework assemblies, with no binary references to one another. Module files use the `.module` extension so BepInEx, which loads every `*.dll` under `BepInEx/plugins`, cannot load them into its permanent context.

The host forwards Update/OnGUI and swaps modules on Unity's main thread. It loads and initializes a candidate before disposing the old module. Invalid assemblies or failed initialization retain the previous module. A callback exception suspends that module until a new deployment or F7, preventing repeated failures every frame. Errors are recorded in the BepInEx log.

Module constructors and Initialize must only prepare managed state. Do not register module-defined types with IL2CPP, install permanent patches, or leave native delegates/event handlers referencing module code. Any future events, UI objects, or other resources owned by a module must be released in Dispose. New private DLL dependencies are not automatically hotloaded; each loader replaces one feature assembly and shares existing dependencies. Unloading is cooperative: lingering external references can retain an old context even though the replacement is running. See [Microsoft's assembly unloading documentation](https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability).

## Repository layout

```text
Base/
  Host/                  Permanent BepInEx plugin, reload controller, and module interface
  Runtime/               Hotloaded entry point, feature settings, Modules menu, and cleanup
Modules/
  NpcInspector/          NPC overlay and keyboard controls
  ClickToHello/          Click targeting, overhead greetings, quest playback in the dialogue menu
  LocalApi/              API feature entry point and project
  SceneObjectEditor/     Session-only prop editing, input ownership, and undo
  NoClip/                F5 free flight over the game's developer NoClip state, with saving blocked
API/
  Transport/             Local HTTP listener and request routing
  Automation/            Menu navigation and screenshots
  Npcs/                  NPC snapshots shared by the API and inspector
  Quests/                Quest snapshot, quest candidates, mod quest specs/validator/resolver
  Dialogue/              Conversation catalog, filters, and current display
  Items/                 Item catalog and player inventories
  Recipes/               Recipe definitions and discovery state
Quests/                  Quest pipeline guide, Phase 0 gates, role briefs, templates, save tool, quests
Tests/
  Fixture/               Two compiled module versions for reload tests
  Integration/           Live-game API scripts and conditional native menu check
  *.cs                   xUnit unit and assembly-loading tests
```

`Base/Host/NivalisModdingToolkit.csproj` produces the permanent `NivalisModdingToolkit.dll` (plugin GUID `garrettluskey.nivalis-modding-toolkit`; its version is the release version from `--version`, `0.0.0` for local builds), including `ToolkitPaths`, the single source of the modules, data and config locations. `Base/Runtime/NivalisModdingToolkit.Runtime.csproj` produces the coordinator, installed as `NivalisModdingToolkit.Runtime.module`; it owns the settings menu and one reload controller per discovered module (`ModuleDiscovery` finds them, `ModuleCatalog` accepts them and orders them by their declared `Order`, then id). Each feature project references the host contract, not the coordinator or another feature. `Base/GameReferences.props` centralizes the existing game assembly references.

Feature outputs are `NpcInspector.Feature.dll`, `ClickToHello.Feature.dll`, `LocalApi.Feature.dll`, `SceneObjectEditor.Feature.dll`, and `NoClip.Feature.dll`, installed as `<name>.module`, each accepted one getting a slot and a Modules-tab row; [docs/MODULES.md](docs/MODULES.md) covers how modules declare themselves, where they are found, the order they run in and why a file is refused (logged and listed in `/health` `SkippedModules`). The release (which omits Click-to-Hello) shows four rows; a module file added later appears after F7 (or the next runtime deploy). Switches are saved per module id in `BepInEx/config/NivalisModdingToolkit/modules.json`. Exactly one concrete `IReloadableModule` entry point must exist per loaded DLL; feature entries implement `IFeatureModule` and receive plain managed `ModuleServices` before initialization. Constructors and initialization prepare state; Update creates live resources after the old instance is disposed.

Each enabled feature is checked once per second. A changed feature reloads independently, preserving its own captured state, once its rebuilt file is re-checked. The rebuilt file must pass the same checks as discovery and still declare the same id. Otherwise the current instance stays and the reason is logged once. Other features retain their instances and listeners. Scene editor edits are explicitly rolled back on reload. Failed candidates retain the previous instance, and callback failures suspend only the affected loader. Disabling a feature disposes/unloads it; enabling starts it fresh. Disabled features load the latest DLL when re-enabled. `/health` includes `Version` (the release version, `dev` for local builds), and `Modules` and `ModuleBuilds` keyed by module id (built-ins: `inspector`, `api`, `sceneeditor`, `greeting`, `noclip`), plus `ContractVersion`, `SkippedModules` and `ModuleProblems` (why a module's rebuilt file was not reloaded, keyed by id); a build ID is null while that module is unloaded.

After the initial full install, build and deploy just one feature:

```bash
./build.sh --module NpcInspector --deploy
./build.sh --module ClickToHello --deploy
./build.sh --module LocalApi --deploy
./build.sh --module SceneObjectEditor --deploy
./build.sh --module NoClip --deploy
```

`--module All` is the default and builds/deploys the coordinator and all features. Unchanged modules are not republished. Changes to `API/Npcs/NpcReader.cs` require rebuilding both Inspector and LocalApi (use the default full build). Changes to the permanent host require a closed game and `--install-host`; first installation must include all modules. Existing settings and HTTP routes remain compatible.

## Per-module settings

Each module row includes a Settings button. It is enabled when the loaded module implements `IModuleSettings`; modules with no settings (NPC Inspector and Local API today), or disabled/unloaded modules, show a disabled button. Enable a module with the main Apply button before editing its settings.

Click-to-Hello exposes **Click range** (1–20 metres, default 8) and **Bubble duration** (1–10 seconds, default 3). Use the popup's minus/plus buttons, then Apply to save and use the values. Cancel discards the draft. Applying these settings is independent of the main feature-enable toggles. Duration changes affect new greetings; an already visible bubble keeps its existing expiry.

Values persist in `BepInEx/config/NivalisModdingToolkit/click-to-hello.json` and survive reloads/restarts. Closing Settings, changing tabs, or reloading/disabling the owning module closes the popup and discards pending edits. The popup blocks background menu controls and restores them on close.

The base runtime renders numeric `NumberSetting` descriptors provided through the permanent `IModuleSettings` contract. Modules validate and persist their own values in `ApplySettings`; they do not register UI delegates or native objects for this popup. Other setting types can extend this contract when needed.

## Debug API

The Local API module exposes `GET /debug` and `POST /debug/action` at `http://127.0.0.1:18940`. Debug actions run on Unity's main thread and require `X-Nivalis-Toolkit: 1`, like menu actions. Parameters are query parameters; no JSON body is needed.

Read `/debug` before each action. It returns a single-use `SnapshotId`, the player's world position, dialogue-open state, and loaded NPCs with available dialogue interactions (`DialogueTargets`). Send that ID as `snapshot`. An attempted action consumes the snapshot; stale observations return 409. After a lost reply, inspect current state before deciding whether to act again.

| `action` | Additional parameters | Behavior |
| --- | --- | --- |
| `teleport` | `x`, `y`, `z` | Native player teleport to finite world coordinates, preserving rotation. Requires an on-foot player outside dialogue. |
| `start-dialogue` | `characterId` from `DialogueTargets` | Requests the NPC's currently available conversation through its native interaction. |
| `advance-dialogue` | None | Invokes the visible dialogue continue control, which may finish revealing text or advance the line. |
| `choose-dialogue` | `choice` | Invokes an enabled, visible choice by its zero-based index from `/dialogue/current`. |

Read `/dialogue/current` for text and choices; read `/debug` immediately before submitting an action. Navigation rejects blocked controls and changed dialogue steps. A `requested` response means the native handler was invoked; inspect `/dialogue/current` afterwards for the resulting state.

```bash
base=http://127.0.0.1:18940
state=$(curl -s "$base/debug")
# Select a CharacterId from .DialogueTargets:
character_id=$(jq -r '.DialogueTargets[0].CharacterId' <<<"$state")
curl -s -X POST -d '' -H 'X-Nivalis-Toolkit: 1' \
  "$base/debug/action?action=start-dialogue&snapshot=$(jq -r .SnapshotId <<<"$state")&characterId=$character_id"
curl -s "$base/dialogue/current"
```

Teleport operates in the loaded world: it does not load another district, validate terrain, or snap to ground. Starting dialogue uses an existing available NPC conversation; it does not force arbitrary catalog IDs or bypass story conditions. Dialogue can execute normal quest consequences and affect saves. These endpoints are API-only and hotload with LocalApi.

## Quest pipeline (Phase 1, mod-owned)

Deployed mod quests play through Click-to-Hello in the game's own dialogue menu. Clicking the NPC whose step is current opens the menu with that NPC's name and the step's lines one page at a time, then the step's replies (or Continue). The step advances only when a reply is picked; closing or interrupting the menu changes nothing. The menu never opens over another menu or native dialogue, pauses time and blocks menu shortcuts and saving through the window's own locks, and never touches story trees, quests or saves (see `Quests/PHASE0.md` G3). Crowd NPCs with nothing quest-related to say still get the overhead **Hello**.

[`Quests/README.md`](Quests/README.md) defines the agent pipeline. New quests use context.md, one executable A4-spec.json and a compact review.md for independent reviews and verification. [`Quests/PHASE0.md`](Quests/PHASE0.md) records identity/save evidence and the remaining live verification, save-scoped progress, and native quest integration gates.

- `GET /quest-candidates` lists active characters, nearest to the player first. Each row has a session-local `InstanceId` (diagnostic only), `PrefabKey`, scene, position, and the Person asset/technical name when assigned. `Identity` is either a `person` with the save-persisted `PersonGuid`, or a `selector` (prefab + scene) for pooled crowd NPCs without a Person. `Eligible`/`Rejection` apply the same crowd rule as Click-to-Hello: no vendors, `hasStory` NPCs, characters in conversation, or characters without a name display/head.
- `GET /mod-quests` reads `BepInEx/NivalisModdingToolkit/quests/*.json`, validates each spec with the offline validator, and resolves each role against loaded characters. Selector roles pick the nearest eligible match and stay pinned until reload, an active-scene change, or the pinned NPC becomes ineligible. It is read-only. Click-to-Hello provides generic session-only playback. `Playable` describes the current step; it does not certify live acceptance. See the pipeline guide for the talk/reset test hook and lifecycle limits.
- `./build.sh --quest <slug> --deploy` runs the quest-spec tests. It then atomically copies `Quests/<slug>/A4-spec.json` to `BepInEx/NivalisModdingToolkit/quests/<slug>.json` if changed; modules are not built.
- `Quests/tools/save-baseline.sh` records a hashed manifest (`manifest.tsv`) and backup of the save folder in `G:/.tmp/nivalis-saves`, or compares the folder against a manifest (`--compare`). It never writes into the Steam-cloud-synced save folder. Differences are not attributed, because autosaves also write there.

`dotnet test` validates every `Quests/*/A4-spec.json`. The validator rejects session-local IDs, unresolved identities, unknown fields (including retired evidence blocks), invalid flow, and any `native-*`, item, or money capability. `NativeWriteGuardTests` fails if mod code references native save or quest writers. `python Tests/Integration/quest_pipeline_smoke.py` checks both endpoints live.

## Release package

`./build.sh --package --version X.Y.Z` builds the release features (runtime, NPC Inspector, Local API, Scene Object Editor, No-clip; not Click-to-Hello) stamped with that version and writes `artifacts/NivalisModdingToolkit-X.Y.Z.zip` (manual install) and, for versions without a pre-release suffix, `artifacts/NivalisModdingToolkit-X.Y.Z-thunderstore.zip` (Thunderstore package built from `Package/manifest.json`, `Package/icon.png` and `Package/README.md`; the manifest's `version_number` is stamped from `--version`). The zip extracts into the game folder: `BepInEx/plugins/NivalisModdingToolkit/` with the host, `modules/*.module` and the player [README](Package/README.md). BepInEx itself is a linked requirement, not bundled. Pushing a `vX.Y.Z` tag on main builds and publishes it as a GitHub Release; see [RELEASING.md](RELEASING.md).

## Tests

Run the [xUnit v2](https://xunit.net/docs/getting-started/v2/getting-started) suite from the repository root:

```bash
dotnet test -c Release
```

The solution groups the host, runtime, five features, and tests. `dotnet build -c Release` builds all projects. To target the CLR tests explicitly without a game installation:

```bash
dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release
```

The test build automatically compiles the three fixture DLLs. Tests exercise actual assembly replacement, state transfer, unloadability, rejected candidates, callback failure/recovery, HTTP guards, dialogue filters, UI command parsing, PNG readiness/cancellation, and resource cleanup. The tests link the production CLR-only sources, so they do not load Unity or BepInEx. The net6.0 target and xUnit v2 runner keep these checks on the game's BepInEx runtime.

`Tests/Integration/` contains opt-in Python API checks that require a running game and the Local API feature. They are separate from `dotnet test`; run them from the repo root as documented above. The native menu check must run inside Unity and is compiled into the module only when requested.

For the native Modules UI integration check, run `./build.sh --deploy --verify-menu` and open Settings. It checks pointer clicks and raycasts for all five rows, Reset, Apply, and persistence, then restores the original feature choices and selected tab. Results appear in the BepInEx log. Run `./build.sh --deploy` afterwards to return to the normal build.
