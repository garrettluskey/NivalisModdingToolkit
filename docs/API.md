# Local HTTP API

The `LocalApi` module starts an HTTP JSON API at `http://127.0.0.1:18940/`, available even with the inspector panel closed. Enable or disable it from **Settings → Modules → Local API** (see [docs/FEATURES.md](FEATURES.md#settings--modules)).

## Endpoints

- `GET /health`: status, API version, module build ID, active scene, and panel visibility. Includes `Version` (the release version, `dev` for local builds), and `Modules` and `ModuleBuilds` keyed by installed feature id (`inspector`, `api`, `editor`, `greeting`, `noclip`); a build ID is `null` while that feature is unloaded.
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
- `POST /ui/action`: performs one menu command against a snapshot, as described in [Screenshots and menu navigation](#screenshots-and-menu-navigation).
- `GET /debug`: returns player world position, dialogue-open state, dialogue targets, and a single-use snapshot for debug actions.
- `POST /debug/action`: performs one debug action against a snapshot, as described in [Debug API](#debug-api).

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

## Quest endpoints

- `GET /quest-candidates` lists active characters, nearest to the player first. Each row has a session-local `InstanceId` (diagnostic only), `PrefabKey`, scene, position, and the Person asset/technical name when assigned. `Identity` is either a `person` with the save-persisted `PersonGuid`, or a `selector` (prefab + scene) for pooled crowd NPCs without a Person. `Eligible`/`Rejection` apply the same crowd rule as Click-to-Hello: no vendors, `hasStory` NPCs, characters in conversation, or characters without a name display/head.
- `GET /mod-quests` reads `BepInEx/NivalisModdingToolkit/quests/*.json`, validates each spec with the offline validator, and resolves each role against loaded characters. Selector roles pick the nearest eligible match and stay pinned until reload, an active-scene change, or the pinned NPC becomes ineligible. It is read-only. Click-to-Hello provides generic session-only playback. `Playable` describes the current step; it does not certify live acceptance.

`python Tests/Integration/quest_pipeline_smoke.py` checks both endpoints live. See [Quest pipeline (Phase 1, mod-owned)](FEATURES.md#quest-pipeline-phase-1-mod-owned) and [Quests/README.md](../Quests/README.md) for the authoring pipeline, playback rules, and the `/mod-quests/action` talk/reset test hook.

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

Commands are issued on Unity's main thread and preserve native button/toggle behavior (invoking native controls has the same effects as using those menus directly). Turning **Local API** off through a menu stops the listener, so that action's HTTP connection can close before a reply. The Modules tab remains usable locally to turn it back on.

`python Tests/Integration/ui_smoke.py` checks request guards and captures a PNG. With no pending settings edits, `python Tests/Integration/ui_smoke.py --navigate-settings` additionally exercises Settings/Modules navigation and restores the original tab and visibility. Captures default to `.tools/api-screenshot.png`; use `--output <path>` to choose the test artifact location.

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
