# Nivalis Modding Toolkit

A BepInEx plugin with in-game tools for *Nivalis Nights* mod makers, including an NPC inspector, a local HTTP API, a session-only scene object editor, and no-clip flight. Switch each tool on or off in the game's **Settings → Modules** tab (press **Apply**), and press **F7** to reload the toolkit.

## Tools

| Tool | Default | What it does |
| --- | --- | --- |
| **NPC Inspector** | On | **F8** opens/closes a list of loaded NPCs (nearest first), **F9** refreshes, **Page Up** / **Page Down** pages through, and **F10** includes inactive NPCs. Exports `BepInEx/NivalisModdingToolkit/npcs.json`. |
| **Local API** | On | HTTP API at `http://127.0.0.1:18940` for NPCs, quests, dialogue, items, recipes, screenshots, menu navigation, and debug actions (teleport, start/advance dialogue). Listens only on this PC (localhost); actions need the header `X-Nivalis-Toolkit: 1`. Consider turning it off if you don't use it. |
| **Scene Object Editor** | Off | **F6** opens a session-only prop editor (select, move, copy, hide, undo). Every edit is reverted when the editor is disabled or reloaded, or when the scene changes; nothing is saved. |
| **No-clip** | Off | **F5** toggles free flight through walls; **E** rises (**E** is also the game's interact key), **Q** descends. Saving and autosaves are blocked while flying, and flight ends automatically if you start a dialogue or board a boat. |

## Installation

Tested with *Nivalis Nights* Steam build **26799517** on Windows.

### Mod Manager

Using **r2modman**, **Gale**, or **Thunderstore Mod Manager**:

1. Install **NivalisModdingToolkit**. The manager automatically installs its dependency, **BepInExPack IL2CPP 6.0.788**.
2. Launch the game through your mod manager.

### Manual Install

1. Install [BepInEx 6 Bleeding Edge, Unity IL2CPP x64](https://builds.bepinex.dev/projects/bepinex_be) following the [BepInEx IL2CPP installation guide](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html), then launch the game once. The toolkit was developed and tested with build **be.793**.
2. Download `NivalisModdingToolkit-X.Y.Z.zip` (not the `-thunderstore` one, which is for mod managers) from [GitHub Releases](https://github.com/garrettluskey/NivalisModdingToolkit/releases) and extract it into the game folder (the folder containing `Nivalis Nights.exe`) so you get:

   ```text
   BepInEx/plugins/NivalisModdingToolkit/NivalisModdingToolkit.dll
   BepInEx/plugins/NivalisModdingToolkit/modules/*.module
   ```

3. Launch the game, open **Settings → Modules** to choose your tools, and press **Apply**.

## Files & Saves

- **Settings:** `BepInEx/config/NivalisModdingToolkit/`
- **Reports & screenshots:** `BepInEx/NivalisModdingToolkit/`
- **Saves:** The toolkit does not write to your saves itself, and No-clip blocks saving and autosaves while flying. Local API debug actions that start or advance the game's own dialogue do exactly what the game would do, including quest and save consequences, so use them on a test save.

## Uninstall

- **Mod manager:** Remove **NivalisModdingToolkit** in your mod manager.
- **Manual:** Delete `BepInEx/plugins/NivalisModdingToolkit`, and optionally `BepInEx/NivalisModdingToolkit` and `BepInEx/config/NivalisModdingToolkit`.

## Source & Docs

Source code, issue tracker, and developer docs: [github.com/garrettluskey/NivalisModdingToolkit](https://github.com/garrettluskey/NivalisModdingToolkit)

## Credits

- **Nivalis Modding Toolkit** by Garrett Luskey
- **[BepInEx](https://github.com/BepInEx/BepInEx)** and **[Il2CppInterop](https://github.com/BepInEx/Il2CppInterop)** by the BepInEx team
- *Nivalis Nights* is developed by ION LANDS and published by 505 Games. This is an unofficial fan-made mod, not affiliated with or endorsed by them.
