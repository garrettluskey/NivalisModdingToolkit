# Nivalis Modding Toolkit

In-game tools for people making mods and content for Nivalis Nights: an NPC inspector, a local HTTP API for automation, a scene object editor and no-clip flight. Every tool can be switched on or off in **Settings → Modules**.

## Requirements

- Nivalis Nights on Windows (tested with Steam build 26799517).
- [BepInEx 6 Bleeding Edge, Unity IL2CPP x64](https://builds.bepinex.dev/projects/bepinex_be), build **be.793** (`BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793`). Follow the [BepInEx IL2CPP install guide](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html) and launch the game once so BepInEx can generate its files.

## Install

Extract the zip into the game folder (the folder containing `Nivalis Nights.exe`), so that you get:

```text
BepInEx/plugins/NivalisModdingToolkit/NivalisModdingToolkit.dll
BepInEx/plugins/NivalisModdingToolkit/modules/*.module
```

Launch the game and open **Settings → Modules** to choose which tools are active, then press **Apply**.

## Tools

| Tool | Default | What it does |
|---|---|---|
| NPC Inspector | on | **F8** lists loaded NPCs nearest first; **F9** refreshes; **Page Up/Down** pages; **F10** includes inactive NPCs. Exports `BepInEx/NivalisModdingToolkit/npcs.json`. |
| Local API | on | HTTP API on `http://127.0.0.1:18940` for NPCs, quests, dialogue, items, recipes, screenshots, menu navigation and debug actions (teleport, start/advance dialogue). Only local programs can reach it; actions need the header `X-Nivalis-Toolkit: 1`. Turn it off if you don't use it. |
| Scene Object Editor | off | **F6** opens a session-only prop editor: select, move, copy, hide and undo. Every edit is reverted when the editor is disabled, reloaded or the scene changes; nothing is saved. |
| No-clip | off | **F5** toggles free flight through walls; **E** up, **Q** down. Saving is blocked while flying. |

**F7** reloads the toolkit. Settings live in `BepInEx/config/NivalisModdingToolkit/`; reports and screenshots in `BepInEx/NivalisModdingToolkit/`.

## Saves

The toolkit does not write to your saves. Debug actions that start or advance the game's own dialogue (Local API) do what the game would do, including quest and save consequences; use them on a test save.

## Uninstall

Delete `BepInEx/plugins/NivalisModdingToolkit`, and optionally `BepInEx/NivalisModdingToolkit` and `BepInEx/config/NivalisModdingToolkit`.

## Credits

- Nivalis Modding Toolkit by Garrett Luskey — https://github.com/garrettluskey/NivalisModdingToolkit
- [BepInEx](https://github.com/BepInEx/BepInEx) and [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) by the BepInEx team.
- Nivalis Nights is developed by ION LANDS and published by 505 Games. This is an unofficial fan-made mod, not affiliated with or endorsed by them.
