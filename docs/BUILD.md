# Building Poe2Market

Write the GameHelper directory to gamehelper.txt in UTF-8. Run dotnet build -c Release using .NET 10 SDK. Run dotnet run --project tests/Tests.csproj with a LootValue cache. Append -- --live for one online test. The stat index uses identifiers from https://www.pathofexile.com/api/trade2/data/stats and may require updates.

## Automated releases

Update the project Version and plugin.json together. Push a matching vX.Y.Z tag. Actions uses the official GameHelper 3.1.0 ZIP pinned by SHA-256 and publishes the DLL package, plugin.json and SHA256SUMS.txt.
