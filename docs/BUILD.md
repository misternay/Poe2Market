# Building Poe2Market

Use Windows, .NET 10 SDK and a GameHelper 3.1.0 installation. From the repository root, set the GameHelper path and run the build and tests.

```powershell
'D:\GameHelper' | Set-Content gamehelper.txt -Encoding UTF8
dotnet build -c Release -p:SkipInstall=true
dotnet run --project tests/Tests.csproj -c Release
```

The default suite uses a bundled mock price cache. If the GameHelper installation has a LootValue cache, append `-- --live` for a Trade smoke test using the live league and rates.

Start in `Poe2MarketCore.cs` for the GameHelper lifecycle. `Input/` handles clipboard capture and hotkeys. `Items/` parses copied items, `Trade/` builds stat queries and enforces pacing, and `Pricing/` handles requests, cached prices and estimates. `Search/` coordinates a price check for the overlay in `UI/`. The item and stat indexes are embedded from `Resources/`.

The stat index uses IDs from the [official Trade stat endpoint](https://www.pathofexile.com/api/trade2/data/stats).

## Automated releases

Update the project Version and plugin.json together. Push a matching vX.Y.Z tag. Actions builds against the official GameHelper 3.1.0 ZIP pinned by SHA-256, runs the offline suite and publishes the DLL package, plugin.json and SHA256SUMS.txt.
