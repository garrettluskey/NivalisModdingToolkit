# Nivalis NPC Inspector

BepInEx plugin with a read-only NPC inspector/API and a click-to-greet overhead dialogue prototype.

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

The native Settings menu has a **Modules** tab with separate switches for:

- **NPC Inspector**: enables the F8/F9/F10 inspector controls and overlay.
- **Local API**: starts/stops the loopback HTTP listener.
- **Click-to-Hello**: enables/disables crowd greetings and clears the current greeting when disabled.

**Apply** saves and activates the choices. **Reset** discards pending edits. **Restore Default** checks all three options; press Apply to activate the defaults. Switching away from the tab and returning discards unapplied module edits. These switches control features within the same hotloaded DLL, not separate plugin files.

Choices are stored in `BepInEx/config/npc-modules.json` and survive restarts and hotreloads. The Modules tab stays available even when every feature is disabled. The tab uses cloned native tab/checkbox/button styles and the game's tab controller. Its Unity event listeners and controls are removed during module replacement, before installing the new tab. A hotreload returns a selected Modules tab to Gameplay and discards unapplied changes.

Full results: `BepInEx\NpcInspector\npcs.json` under the game folder. Each refresh replaces that file. Errors and export confirmations go to `BepInEx\LogOutput.log`.

The snapshot covers `Nivalis.Character` objects in **all loaded scenes**, including persistent objects, because Unity can split a district across scenes. It excludes prefab assets and, by default, inactive GameObjects. It is a snapshot, not a live tracker; refresh after moving or changing districts. The main menu may have zero NPCs.

Rows include object name, session-local instance ID, scene/handle, hierarchy path, simulation category, active/enabled flags, position, camera distance, dialogue-component presence, and head-transform path. Object names are not verified story/display names. `Real`, `FakeWithMove`, and `FakeWithoutMove` are game simulation categories, not named/unnamed classifications. Dialogue-component presence also does not prove a character has available dialogue. Instance IDs and hierarchy paths are diagnostic references, not persistent save identifiers.

Inspection and the API do not modify game state or saves. The click prototype temporarily changes an NPC's overhead display. Opening the overlay does not pause the game or capture its controls. The tool writes its JSON report and log entries.

## Local HTTP API

The module starts a read-only API at `http://127.0.0.1:18940/`, available even with the inspector panel closed:

- `GET /health`: status, API version, module build ID, active scene, and panel visibility.
- `GET /npcs`: fresh snapshot of active NPCs in all loaded scenes.
- `GET /npcs?includeInactive=true`: also includes inactive scene objects, including pooled NPCs.

```powershell
$snapshot = Invoke-RestMethod 'http://127.0.0.1:18940/npcs' -TimeoutSec 10
$snapshot.Npcs | Select-Object InstanceId, ObjectName, CharacterType, Position
```

```python
import json
from urllib.request import urlopen

with urlopen('http://127.0.0.1:18940/npcs', timeout=10) as response:
    npcs = json.load(response)['Npcs']
```

The API uses the same snapshot fields as the JSON export, with PascalCase keys. Each request captures new data on Unity's main thread; HTTP responses are written asynchronously. API captures do not change the panel's filter/page or overwrite `npcs.json`. `includeInactive` defaults to false independently of the panel setting. `Skipped` reports objects that could not be inspected. Instance IDs are session-local; the NPC population can change between calls.

Responses: 200 success, 400 invalid boolean, 403 disallowed browser origin, 404 unknown route, 405 non-GET method, 500 capture error. Errors return an `Error` string. No CORS permissions are granted. The listener binds only to IPv4 loopback and requires no token; local programs can read it. Requests need the game to keep processing Update callbacks, so use client timeouts if the game is suspended or loading. A main-menu snapshot may be empty.

Reload closes the old listener and opens the replacement on the same address; an in-flight request may need retrying. If port 18940 is occupied, the inspector stays usable and logs the API failure; free the port and press F7. Closing the game stops the API.

With the game running, `python Tests/api_smoke.py` checks live responses and request validation.

## Build and install

Requires a .NET SDK and BepInEx 6 Unity IL2CPP x64. Launch the game once after installing BepInEx to generate `BepInEx\interop`. Then run:

```powershell
.\build.ps1 -Deploy -InstallHost
# For a different installation:
.\build.ps1 -GameDir 'D:\Games\Nivalis Nights' -Deploy -InstallHost
```

Restart once after installing the permanent host. For subsequent C# changes in `Module/Inspector.cs`, run:

```powershell
.\build.ps1 -Deploy
```

The running host detects the changed DLL by content hash. No restart or keypress is required. The overlay title and BepInEx log show the loaded build ID. Panel visibility and the inactive filter survive reload; rows are captured again and pagination resets. The build script publishes only after a successful compilation, atomically replaces the module, and refuses changed host code unless `-InstallHost` is supplied.

To uninstall this plugin, close the game and remove `BepInEx\plugins\NpcInspector`. Its module and reports live in `BepInEx\NpcInspector` and may also be removed. The BepInEx loader can remain installed.

Built against this installation's generated game bindings; game updates may require rebuilding. Uses the standard BepInEx `BasePlugin.AddComponent` pattern and Unity resource enumeration, without game-method patches or a ModKit dependency.

## Hotload boundary

`Host/` is permanent: the BepInEx plugin, one registered Unity component, the module contract, and the reload controller. Changes there require `-InstallHost` and a restart. `Module/` is ordinary C# loaded from bytes into a fresh collectible `AssemblyLoadContext`; it reuses the game's existing interop assemblies. Keep the module DLL outside `BepInEx/plugins` so BepInEx cannot load it into its permanent context.

The host forwards Update/OnGUI and swaps modules on Unity's main thread. It loads and initializes a candidate before disposing the old module. Invalid assemblies or failed initialization retain the previous module. A callback exception suspends that module until a new deployment or F7, preventing repeated failures every frame. Errors are recorded in the BepInEx log.

Module constructors and Initialize must only prepare managed state. Do not register module-defined types with IL2CPP, install permanent patches, or leave native delegates/event handlers referencing module code. Any future events, UI objects, or other resources owned by a module must be released in Dispose. New private DLL dependencies are not automatically hotloaded; this implementation reloads one module and shares existing dependencies. Unloading is cooperative: lingering external references can retain an old context even though the replacement is running. See [Microsoft's assembly unloading documentation](https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability).

## Reload tests

The standalone test harness exercises real assembly loading, state transfer, collection, rejection, callback failure, and recovery without starting Unity:

```powershell
dotnet build Tests/Fixture/Fixture.csproj -c Release
dotnet build Tests/Fixture/Fixture.csproj -c Release -p:DefineConstants=V2 -o .tools/test-v2
dotnet Tests/bin/Release/net6.0/ReloadTests.dll Tests/Fixture/bin/Release/net6.0/Fixture.dll .tools/test-v2/Fixture.dll
```

The net6.0 target matches the game's BepInEx runtime.

For the native Modules UI integration check, run `.\build.ps1 -Deploy -VerifyMenu` and open Settings. It checks pointer clicks and raycasts for all three rows, Reset, Apply, and persistence, then restores the original feature choices and selected tab. Results appear in the BepInEx log. Run `.\build.ps1 -Deploy` afterwards to return to the normal build.
