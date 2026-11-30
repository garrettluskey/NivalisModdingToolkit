# Nivalis Modding Toolkit

BepInEx 6 IL2CPP plugin for *Nivalis Nights* mod authors: an NPC inspector, a local HTTP API (game data, screenshots, UI navigation, debug actions), a session-only scene object editor, and no-clip. The repository also contains the development-only Click-to-Hello feature (crowd greetings and mod-quest playback) and quest authoring pipeline, which are excluded from releases.

- **Players:** see [Package/README.md](Package/README.md) (ships in the release zip).
- **Maintainers:** see [RELEASING.md](RELEASING.md).

## Prerequisites

- .NET SDK (targets `net6.0`)
- `bash` (Git Bash on Windows)
- *Nivalis Nights* with BepInEx 6 Unity IL2CPP x64 (tested with `be.793`); launch the game once after installing BepInEx to generate `BepInEx/interop`
- Docker (only needed to refresh the private CI reference image; see [RELEASING.md](RELEASING.md))

## Quick start

Run `./build.sh --help` for all options. Pass `--game-dir '<path>'` if the game is not in the default Steam library.

```bash
# Build all projects
./build.sh

# First install into the game (save and close the game first)
./build.sh --deploy --install-host

# Hot-reload subsequent changes in Base/Runtime/, Modules/, or API/ into the running game
./build.sh --deploy
./build.sh --module LocalApi --deploy   # or NpcInspector, ClickToHello, SceneObjectEditor, NoClip, Runtime

# Run the CLR unit and assembly-loading tests (no game installation required)
dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release

# Opt-in in-game Unity verification checks (redeploy without the flag afterwards)
./build.sh --deploy --verify-menu
./build.sh --module SceneObjectEditor --verify-editor --deploy

# Build manual-install and Thunderstore release zips under artifacts/
./build.sh --package --version X.Y.Z
```

## Architecture and hotload rules

```text
Base/
  Host/        Permanent BepInEx plugin, reload controller, and module contracts
  Runtime/     Hotloaded coordinator, feature settings, and Settings -> Modules tab
Modules/       Independent hotloaded features (NpcInspector, LocalApi, SceneObjectEditor, NoClip, ClickToHello)
API/           HTTP transport, UI/debug automation, and game-data snapshots
Quests/        Development-only quest authoring pipeline, specs, and Phase 0 gates
Package/       Player README, icon, and Thunderstore manifest
Tests/         xUnit v2 CLR tests, reload fixtures, and live-game Python smoke scripts
docs/          Detailed API, architecture, and feature documentation
```

Hotload rules every contributor must follow:

- **`Base/Host/` is permanent:** it holds the BepInEx plugin, one registered Unity component, the module contract, and the reload controller. Changes there require closing the game and running `--deploy --install-host`.
- **Isolated `*.module` assemblies:** `Base/Runtime/` and each folder under `Modules/` deploy to `BepInEx/plugins/NivalisModdingToolkit/modules/` as `*.module` files (so BepInEx ignores them) and load from bytes into separate collectible `AssemblyLoadContext`s. Features reference only the host contract, never one another.
- **Managed-only construction:** module constructors and `Initialize` must only prepare managed state. Never register module-defined types with IL2CPP, install permanent patches, or leave native delegates/event handlers referencing module code.
- **Clean disposal:** create live resources in `Update` after the previous instance is disposed, and release every event handler, UI object, and resource in `Dispose`.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full module contract, reload lifecycle, repository layout, uninstall paths, and test suite details.

## Local HTTP API

The `LocalApi` module serves a loopback-only JSON API at `http://127.0.0.1:18940/` for reading live game data, capturing PNG screenshots, driving menus, and running debug actions. See [docs/API.md](docs/API.md) for the complete endpoint reference.

## Code standards

- Use guard clauses to reduce branching.
- Apply dependency inversion.
- Write a 1–2 line comment on every class and function describing its responsibility (if it takes longer to explain, split it).

## Pull requests and releases

1. Branch from `main` and open a pull request against `main`.
2. Ensure `dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release` passes.
3. Releases are cut by the maintainer by tagging `main` (`vX.Y.Z`); see [RELEASING.md](RELEASING.md).

## Documentation

- [docs/FEATURES.md](docs/FEATURES.md) — Detailed per-feature behaviour (NPC Inspector, Settings → Modules, per-module settings, No-clip, Scene Object Editor, Click-to-Hello, and Phase 1 quest playback).
- [docs/API.md](docs/API.md) — Local HTTP API reference (endpoints, game-data getters, screenshots, menu navigation, debug actions, and smoke tests).
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — Hotload boundary, module contract, full repository layout, build/install/packaging, and testing.
- [Quests/README.md](Quests/README.md) — Quest authoring pipeline for the development-only Click-to-Hello feature (and [Quests/PHASE0.md](Quests/PHASE0.md) for feasibility gates).
- [Package/README.md](Package/README.md) — Player-facing install and usage guide.
- [RELEASING.md](RELEASING.md) — Maintainer release workflow and CI reference-image guide.
