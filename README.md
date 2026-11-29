# Night Crate Mod

A nighttime crate auction for Probably Stolen - Cyberpunk Shopkeeper Sim.

## Build and install

1. Set the game assembly paths in `NightCrateMod.csproj` to your game's `Probably Stolen_Data/Managed` folder.
2. Build with `dotnet build -c Release`.
3. In the game's `Mods` folder, create a `NightCrateMod` folder. Copy `manifest.xml`, `Textures/Paper/night_crate_auction.png`, and `bin/Release/netstandard2.1/NightCrateMod.dll` into it, keeping the `Textures/Paper` subfolders.
4. Start the game and enable Night Crate Mod in the mod menu.

The manifest currently targets game version `0.46D`.
