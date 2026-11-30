# Hello Module (example)

The smallest useful toolkit module: when switched on it shows a label in the bottom-left corner and counts how often it has been hot-reloaded. Use it as a template; [docs/MODULES.md](../../docs/MODULES.md) explains every part.

```bash
# Inside this repository
dotnet build examples/HelloModule -c Release

# Outside it, against an installed toolkit
dotnet build -c Release -p:ToolkitDll="<game>/BepInEx/plugins/NivalisModdingToolkit/NivalisModdingToolkit.dll" -p:GameDir="<game>"

# Install (any folder under BepInEx/plugins works), then press F7 in game and switch it on in Settings -> Modules
mkdir -p "<game>/BepInEx/plugins/HelloModule/modules"
cp examples/HelloModule/bin/Release/net6.0/Example.HelloModule.dll "<game>/BepInEx/plugins/HelloModule/modules/Example.HelloModule.module"
```

Rebuild and copy again while the game runs: the label's reload counter goes up without restarting the game.
