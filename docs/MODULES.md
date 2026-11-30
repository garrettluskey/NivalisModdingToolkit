# Writing a module

A module is a small .NET assembly that the Nivalis Modding Toolkit loads for you. Compared with a plain BepInEx plugin it gets:

- **Hot reload:** rebuild and overwrite the file while the game runs; the toolkit reloads just your module within about a second and hands it the state it captured.
- **A switch in Settings → Modules:** players turn your module on or off without uninstalling it.
- **Safe failure:** if your `Initialize` throws, the toolkit disposes that instance and keeps the previous one; if `Update` or `OnGUI` throws, only your module is suspended (and disposed at the next reload, F7 or switch-off). A suspended module's state is not carried to its rebuild: the next build starts with `state` null. The game and other modules keep running.

A complete, minimal module lives in [examples/HelloModule](../examples/HelloModule). Copy it to start.

## 1. Declare the module

Every module assembly carries one declaration. The toolkit reads it from the file without running your code:

```csharp
using NivalisModdingToolkit;

[assembly: ToolkitModule("yourteam.feature", "Your Feature", ToolkitContract.Version, EnabledByDefault = false)]
```

| Argument | Rules |
| --- | --- |
| id | Unique and stable: lowercase letters, digits, `.`, `_` or `-`, at most 64 characters. Prefix it with your team name. The player's switch is saved under this id. |
| label | The row text in Settings → Modules. |
| contract | Always pass `ToolkitContract.Version`, so the toolkit can refuse a module built for a contract it does not support. |
| `EnabledByDefault` | Whether the module starts switched on before the player changes it. Defaults to `false`. |
| `Order` | Optional. Where the module runs in each frame's Update relative to other modules, and its row position in Settings → Modules: lower runs earlier (and is disposed later), ties are ordered by id. Defaults to `0`. Use `Order >= 0`: negative values are reserved for built-ins that must run first. |

## 2. Implement `IFeatureModule`

Exactly one concrete class per assembly implements `IFeatureModule` (from `NivalisModdingToolkit.dll`), with a public parameterless constructor:

| Member | Called | Rules |
| --- | --- | --- |
| `Configure(ModuleServices)` | Once, before `Initialize` | Shared read-only toolkit services: `OverlayOpen` (true while any module's overlay is open, such as the NPC Inspector panel; pause your input while it is) and `HealthJson` (the `/health` document). `OverlayOpen` is the state after the modules ordered before yours updated this frame (later modules are seen as of the previous frame). Release your references to them in `Dispose`. |
| `Initialize(log, state)` | When loaded | Prepare managed state only; `state` is what the previous instance returned from `CaptureState` (null on a fresh start). |
| `CaptureState()` | Before a hot reload replaces you | Return a string for the next instance, or null. |
| `Update()` / `OnGUI()` | Every frame while switched on | Create game objects, hooks and other live resources here, after the old instance is gone. |
| `Dispose()` | Switch-off, hot reload, F7, or after your `Initialize` throws | Release everything you created: game objects, event handlers, UI, files. Tolerate partial setup, since `Initialize` may have stopped halfway. A failing `Update`/`OnGUI` only suspends the module; `Dispose` then runs at the next reload, F7 or switch-off. |

A module that shows a panel which should pause other modules' input can also implement `IModuleOverlay`: while its `OverlayOpen` returns true, every module's `ModuleServices.OverlayOpen` is true. The toolkit polls it between module updates, never from inside another module's call; an `OverlayOpen` that throws suspends your module like a failing `Update`.

Hard rules, because modules are unloaded and replaced while the game runs:

- Do not register your types with IL2CPP (`ClassInjector`), install Harmony patches, or leave native delegates or event handlers pointing at your code after `Dispose`.
- Ship one assembly. Private dependency DLLs are not hot-loaded; use what the game, BepInEx and the toolkit already provide.
- Use the toolkit contract only: do not reference other modules or the toolkit's runtime.

The contract version is `ToolkitContract.Version` (currently 1). A module built for a version the installed toolkit does not support is skipped with a log message instead of loaded.

## 3. Build

Target `net6.0` and reference the game's interop assemblies and BepInEx from your install (see [Base/GameReferences.props](../Base/GameReferences.props) for the list), plus the toolkit's `NivalisModdingToolkit.dll`, compile-only:

```xml
<Reference Include="NivalisModdingToolkit">
  <HintPath>path/to/BepInEx/plugins/NivalisModdingToolkit/NivalisModdingToolkit.dll</HintPath>
  <Private>false</Private>
</Reference>
```

Never ship `NivalisModdingToolkit.dll` with your module. The example builds the same way: `dotnet build examples/HelloModule -c Release -p:ToolkitDll=<that path>` (inside this repository the `-p:ToolkitDll` part is optional).

## 4. Install and iterate

Copy the built DLL anywhere under `BepInEx/plugins` with the `.module` extension, for example:

```text
BepInEx/plugins/YourFeature/modules/YourFeature.module
```

The toolkit looks for `*.module` files in its own `modules` folder and anywhere under `BepInEx/plugins`. BepInEx itself only loads `*.dll`, so it never loads your module directly.

- **First time:** press **F7** (or restart the game) so the toolkit rescans; your module appears in Settings → Modules. Switch it on and press **Apply**.
- **After each rebuild:** overwrite the `.module` file. While the module is switched on it reloads within about a second, after the toolkit re-checks the rebuilt file: it must still declare the same id and a supported contract, otherwise the running instance stays and the reason is logged. Label, `EnabledByDefault` and `Order` changes apply after F7.
- **Check it:** `curl -s http://127.0.0.1:18940/health` lists loaded modules under `Modules`/`ModuleBuilds` and refused files with a reason under `SkippedModules`, and a rebuilt file that was not reloaded (unreadable, or no longer matching its declaration) with the reason under `ModuleProblems`; the same reasons are in `BepInEx/LogOutput.log`. `ApiVersion` is the version of the `/health` document format; `ContractVersion` is the module contract (`ToolkitContract.Version`).

## 5. Publish on Thunderstore

Package your module like any Thunderstore mod: `manifest.json`, a 256x256 `icon.png` and `README.md` at the zip root, and your module under `plugins/`:

```text
manifest.json
icon.png
README.md
plugins/modules/YourFeature.module
```

Mod managers install `plugins/` into `BepInEx/plugins/<Team>-<Package>/`, where the toolkit finds the module. Declare the toolkit as a dependency in `manifest.json` so it is installed with your package (it brings BepInEx with it); use the toolkit version you built against or newer:

```json
"dependencies": ["AnotherJoke-Nivalis_Modding_Toolkit-0.0.3"]
```

Thunderstore names allow only letters, digits and `_` (shown as spaces), and `version_number` must be `X.Y.Z`. See [RELEASING.md](../RELEASING.md) for how this repository builds its own package.
