# Building Poe2Market

Write the GameHelper directory to gamehelper.txt in UTF-8. Run dotnet build -c Release using .NET 10 SDK. Run dotnet run --project tests/Tests.csproj with a LootValue cache. Append -- --live for one online test. The stat index uses identifiers from https://www.pathofexile.com/api/trade2/data/stats and may require updates.

## Automated releases

Set the Actions secret GAMEHELPER_SDK_URL to an HTTPS ZIP of the required GameHelper build references with GameHelper.dll at its root. Set the Actions variable GAMEHELPER_SDK_SHA256 to the archive digest. The workflow runs on version tags and skips builds until the digest is configured. Keep personal data out of the build references.
