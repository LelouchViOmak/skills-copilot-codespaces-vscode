# Night Crate Mod

A multi-round afterhours auction for Probably Stolen - Cyberpunk Shopkeeper Sim, built for game version 0.46D.

[Download the source package](NightCrateMod-source.zip).

## What is new

- Play three rotating sealed-bid rounds each visit; recognized bidders unlock a fourth VIP round.
- Compete against three rivals with distinct cautious, fair-market, and aggressive bidding styles.
- Choose a careful, market, or high bid, or pass. Losing costs nothing; a winning bid is charged only after the afterhours bag accepts the item.
- Earn reputation on your first winning bid each in-game day. Reputation is saved with the current run: three points unlock a VIP round, and seven points provide better VIP lots and detailed rival intel.
- Random weapon, medical, and tool shipments change matching lot estimates. Quiet floors, corporate buyers, and supply shortages change the rival pressure or market estimate.
- Leave safely from the auction or any result/notice panel. Unclaimed lots are discarded when leaving.
- Custom location-card, scene, and lot illustrations are included in `Textures/Paper`.

## Build and install

1. Set the game assembly paths in [`NightCrateMod.csproj`](NightCrateMod.csproj) to your game's `Probably Stolen_Data/Managed` folder.
2. Build with `dotnet build -c Release`.
3. In the game's `Mods` folder, create a `NightCrateMod` folder. Copy `manifest.xml`, `bin/Release/netstandard2.1/NightCrateMod.dll`, and the entire `Textures` folder into it, keeping the `Textures/Paper` subfolder.
4. Start the game and enable Night Crate Mod in the mod menu.

The manifest targets game version `0.46D`. The test project exercises the bid, rival, and reputation rules without requiring game assemblies:

```sh
dotnet run --project Tests/NightCrateMod.Tests.csproj
```
