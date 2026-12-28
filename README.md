# Poe2Market

Price English equipment in GameHelper using Instant Buyout, configurable shortcuts and roll comparisons. LootValue supplies optional conversion rates. Heavy Belt base stats use implicit filters.

[Download Windows x64](https://github.com/misternay/Poe2Market/releases/latest) · [ภาษาไทย](README.th.md)

Choose **Poe2Market-v1.5.4.zip** under Assets. Extract into GameHelper/Plugins, reload all plugins and enable Poe2Market.

Default listing type is Instant Buyout (Trade status: securable). Change Listing type in the plugin settings or Trade filters.

Enable Poe2Market. Hover English equipment in the foreground game and press Ctrl+C once. This automatically sends the item filters to Trade. The price appears beside the cursor for seven seconds. Left-click or press Esc to hide it. For manual mode, disable Ctrl+C quick price overlay and enable Show item price window. Use Test price to check a sample Ruby Ring without reading the clipboard. Verify league, copy English equipment text with Ctrl+C, then select Read item + price. The plugin sends the selected trade filters to PoE2 Trade. Expand Trade filters to adjust the league, base or minimum rolls, then click Check selected mods. Copy Trade search link uses the returned search ID. Search starts immediately unless Trade has rate-limited requests. Suggested is the median of up to ten low asking prices, with a minimum of three comparable offers. Review the filters and sample before selling. One or two offers are shown without a recommendation. Local status.json records the last lookup status, selected Trade filters and counts without the raw clipboard text. No trades are submitted. Availability depends on the trade website.

Write the GameHelper directory to gamehelper.txt in UTF-8. Run dotnet build -c Release using .NET 10 SDK. Run dotnet run --project tests/Tests.csproj with a LootValue cache. Append -- --live for one online test. The stat index uses identifiers from https://www.pathofexile.com/api/trade2/data/stats and may require updates.

For English Magic and Normal items, Read item + price detects the base from the bundled trade list (https://www.pathofexile.com/api/trade2/data/items). Check the Base type field under the item name and correct it if needed.

In Poe2Market settings, expand **Price hotkey** and choose **Modifiers** and **Key**. Keys include A–Z, 0–9, and F1–F12. Hover an item and press and release your shortcut. **Listing type** controls both prices and Trade links. Settings are saved locally. The defaults are Ctrl+C and Instant Buyout.

Unique lookups start with the selected rolls or better. When there are fewer than three comparable offers, the plugin checks nearby rolls at 90% and labels that price as a reference. If nearby rolls have no priced offers, all selected mods must still exist and one numerical threshold may be missed. Corruption and selected charm capacity stay in the search. The primary and reference links retain their own filters.

## Automated releases

Set the Actions secret GAMEHELPER_SDK_URL to an HTTPS ZIP of the required GameHelper build references with GameHelper.dll at its root. Set the Actions variable GAMEHELPER_SDK_SHA256 to the archive digest. The workflow runs on version tags and skips builds until the digest is configured. Keep personal data out of the build references.
