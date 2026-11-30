# Architecture

## Hotload boundary

`Base/Host/` is permanent: the BepInEx plugin, one registered Unity component, the module contract, and the reload controller. Changes there require `--install-host` and a game restart. `Base/Runtime/` compiles into the coordinator DLL. Each folder under `Modules/` builds its own feature DLL, loaded from bytes into a separate collectible `AssemblyLoadContext`. `LocalApi` compiles the `API/` sources; `NpcInspector` also compiles the shared NPC reader (`API/Npcs/NpcReader.cs`). Features share only the permanent host contract and existing game/framework assemblies, with no binary references to one another. Module files use the `.module` extension so BepInEx, which loads every `*.dll` under `BepInEx/plugins`, cannot load them into its permanent context.

The host forwards `Update`/`OnGUI` and swaps modules on Unity's main thread. It loads and initializes a candidate before disposing the old module. Invalid assemblies or failed initialization retain the previous module. A callback exception suspends that module until a new deployment or F7, preventing repeated failures every frame. Errors are recorded in the BepInEx log.

Module constructors and `Initialize` must only prepare managed state. Do not register module-defined types with IL2CPP, install permanent patches, or leave native delegates/event handlers referencing module code. Any future events, UI objects, or other resources owned by a module must be released in `Dispose`. New private DLL dependencies are not automatically hotloaded; each loader replaces one feature assembly and shares existing dependencies. Unloading is cooperative: lingering external references can retain an old context even though the replacement is running. See [Microsoft's assembly unloading documentation](https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability).

## Module contract and reload lifecycle

`Base/Host/NivalisModdingToolkit.csproj` produces the permanent `NivalisModdingToolkit.dll` (plugin GUID `garrettluskey.nivalis-modding-toolkit`; its version is the release version from `--version`, `0.0.0` for local builds), including `ToolkitPaths`, the single source of the modules, data and config locations. `Base/Runtime/NivalisModdingToolkit.Runtime.csproj` produces the coordinator, installed as `NivalisModdingToolkit.Runtime.module`; it owns the settings menu and one reload controller per installed feature (`FeatureCatalog` lists them). Each feature project references the host contract, not the coordinator or another feature. `Base/GameReferences.props` centralizes the existing game assembly references.

Feature outputs are `NpcInspector.Feature.dll`, `ClickToHello.Feature.dll`, `LocalApi.Feature.dll`, `SceneObjectEditor.Feature.dll`, and `NoClip.Feature.dll`, installed as `<name>.module`. Only features whose module file is installed when the runtime starts get a slot and a Modules-tab row, so the release (which omits Click-to-Hello) shows four rows; a feature file added later appears after F7 (or the next runtime deploy).

Exactly one concrete `IReloadableModule` entry point must exist per loaded DLL; feature entries implement `IFeatureModule` and receive plain managed `ModuleServices` before initialization. Constructors and initialization prepare state; `Update` creates live resources after the old instance is disposed. Modules that expose per-module settings implement `IModuleSettings`: the base runtime renders numeric `NumberSetting` descriptors provided through that contract, and modules validate and persist their own values in `ApplySettings` without registering UI delegates or native objects for the popup (see [Per-module settings](FEATURES.md#per-module-settings)).

Each enabled feature is checked once per second. A changed feature reloads independently, preserving its own captured state; other features retain their instances and listeners. Scene editor edits are explicitly rolled back on reload. Failed candidates retain the previous instance, and callback failures suspend only the affected loader. Disabling a feature disposes/unloads it; enabling starts it fresh. Disabled features load the latest DLL when re-enabled. `/health` includes `Version` (the release version, `dev` for local builds), and `Modules` and `ModuleBuilds` keyed by installed feature id (`inspector`, `api`, `editor`, `greeting`, `noclip`); a build ID is `null` while that feature is unloaded.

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
  Debug/                 Debug state snapshots, player teleport, and dialogue actions
  Npcs/                  NPC snapshots shared by the API and inspector
  Quests/                Quest snapshot, quest candidates, mod quest specs/validator/resolver
  Dialogue/              Conversation catalog, filters, and current display
  Items/                 Item catalog and player inventories
  Recipes/               Recipe definitions and discovery state
Quests/                  Quest pipeline guide, Phase 0 gates, role briefs, templates, save tool, quests
Package/                 Player README, icon, and Thunderstore manifest
Tests/
  Fixture/               Two compiled module versions for reload tests
  Integration/           Live-game API scripts and conditional native menu/editor checks
  *.cs                   xUnit unit and assembly-loading tests
docs/                    Contributor reference docs (API, Architecture, Features) and screenshots
tools/                   Maintainer tooling (CI reference-image publishing)
```

## Build, install, and packaging

Requires a .NET SDK, bash (Git Bash on Windows) and BepInEx 6 Unity IL2CPP x64 (tested with be.793). Launch the game once after installing BepInEx to generate `BepInEx/interop`. Then run (`./build.sh --help` lists every option):

```bash
./build.sh --deploy --install-host
# For a different installation:
./build.sh --game-dir 'D:/Games/Nivalis Nights' --deploy --install-host
```

The host installs to `BepInEx/plugins/NivalisModdingToolkit/NivalisModdingToolkit.dll`, and the runtime and features to its `modules/` folder as `*.module` files (BepInEx only loads `*.dll`, so it never loads them itself). For the first installation, save and close the game before running `--deploy --install-host`, then launch it again. The build script refuses to replace a changed host while the game is running.

For subsequent C# changes in `Modules/`, `API/`, or `Base/Runtime/`, run:

```bash
./build.sh --deploy
```

Or build and deploy just one feature (or `Runtime`) after the initial full install:

```bash
./build.sh --module NpcInspector --deploy
./build.sh --module ClickToHello --deploy
./build.sh --module LocalApi --deploy
./build.sh --module SceneObjectEditor --deploy
./build.sh --module NoClip --deploy
./build.sh --module Runtime --deploy
```

`--module All` is the default and builds/deploys the coordinator and all features. Unchanged modules are not republished. Changes to `API/Npcs/NpcReader.cs` require rebuilding both Inspector and LocalApi (use the default full build). Changes to the permanent host require a closed game and `--install-host`; first installation must include all modules. Existing settings and HTTP routes remain compatible.

The running host detects a changed module file by content hash. No restart or keypress is required. The overlay title and BepInEx log show the loaded build ID. Panel visibility and the inactive filter survive replacement of the NPC Inspector feature; rows are captured again and pagination resets. Reloading the base runtime (including F7) restarts all features and closes the inspector. The build script publishes only after a successful compilation, atomically replaces the module, and refuses changed host code unless `--install-host` is supplied.

Built against this installation's generated game bindings; game updates may require rebuilding. Uses the standard BepInEx `BasePlugin.AddComponent` pattern and Unity resource enumeration, without game-method patches or a ModKit dependency.

### Uninstall

Close the game and remove `BepInEx/plugins/NivalisModdingToolkit`. Reports, screenshots and deployed quests live in `BepInEx/NivalisModdingToolkit`, and settings in `BepInEx/config/NivalisModdingToolkit`; both may also be removed. The BepInEx loader can remain installed.

### Release package

`./build.sh --package --version X.Y.Z` builds the release features (runtime, NPC Inspector, Local API, Scene Object Editor, No-clip; not Click-to-Hello) stamped with that version and writes `artifacts/NivalisModdingToolkit-X.Y.Z.zip` (manual install) and, for versions without a pre-release suffix, `artifacts/NivalisModdingToolkit-X.Y.Z-thunderstore.zip` (Thunderstore package built from `Package/manifest.json`, `Package/icon.png` and `Package/README.md`; the manifest's `version_number` is stamped from `--version`). The zip extracts into the game folder: `BepInEx/plugins/NivalisModdingToolkit/` with the host, `modules/*.module` and the player [README](../Package/README.md). BepInEx itself is a linked requirement, not bundled. Pushing a `vX.Y.Z` tag on `main` builds and publishes it as a GitHub Release; see [RELEASING.md](../RELEASING.md).

## Testing

Run the [xUnit v2](https://xunit.net/docs/getting-started/v2/getting-started) suite from the repository root:

```bash
dotnet test -c Release
```

The solution groups the host, runtime, five features, and tests. `dotnet build -c Release` builds all projects. To target the CLR tests explicitly without a game installation:

```bash
dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release
```

The test build automatically compiles both fixture DLLs. Tests exercise actual assembly replacement, state transfer, unloadability, rejected candidates, callback failure/recovery, HTTP guards, dialogue filters, UI command parsing, PNG readiness/cancellation, and resource cleanup. The tests link the production CLR-only sources, so they do not load Unity or BepInEx. The `net6.0` target and xUnit v2 runner keep these checks on the game's BepInEx runtime.

`Tests/Integration/` contains opt-in Python API checks that require a running game and the Local API feature. They are separate from `dotnet test`; run them from the repo root as documented in [docs/API.md](API.md) and [docs/FEATURES.md](FEATURES.md).

### Opt-in in-game checks

In-game Unity checks are compiled into a module only when requested:

- **Modules menu check:** run `./build.sh --deploy --verify-menu` and open Settings. It checks pointer clicks and raycasts for all five rows, Reset, Apply, and persistence, then restores the original feature choices and selected tab. Results appear in the BepInEx log. Run `./build.sh --deploy` afterwards to return to the normal build.
- **Scene Object Editor check:** run `./build.sh --module SceneObjectEditor --verify-editor --deploy`. It runs reversible checks on temporary groups and a copy of a loaded static-batched crate (native props are never moved/deleted by tests), writes diagnostics to `BepInEx/NivalisModdingToolkit/editor-inspection.json` and `editor-prop-preview.png`, and logs `PASS Scene Object Editor live checks`. Redeploy without `--verify-editor` afterwards. See [Scene Object Editor](FEATURES.md#scene-object-editor) for details.
