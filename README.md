# Poe2Market

Hover an item in Path of Exile 2 and press **Ctrl+C**. See the asking price for comparable rolls beside your cursor.

[**Download for Windows x64**](https://github.com/misternay/Poe2Market/releases/latest) · [ภาษาไทย](README.th.md) · [Changelog](CHANGELOG.md)

![Example showing four Headhunter rolls and a median of 292.5 Divine across ten listings](docs/example.png)

*Example from a test search in Conquerors of Wraeclast. Prices change as listings change.*

## Install with GameHelper 3.1.0 or later

Before the first upgrade, close GameHelper and copy settings.json from the plugin folder into config/ if no copy exists there. Alternatively, extract this ZIP over the old folder and enable the plugin once to migrate automatically. Future DLL updates preserve config/.

Open **Settings → Plugins → Add from GitHub** and paste https://github.com/misternay/Poe2Market . Choose **Use DLL**, confirm and enable the plugin. For later releases use **Check for updates → Update**.

## First price check

1. Download **Poe2Market-v1.6.4.zip** from the release assets and extract it into `GameHelper/Plugins`.
2. Select **Reload all plugins**, enable **Poe2Market** and check your league. League and currency rates are filled automatically via LootValue or poe.ninja.
3. Hover any item (equipment, Tablet, Unique, Currency or Gem — English, Thai, PT-BR, RU, ES, KO, DE, FR or JA) and press **Ctrl+C**. Hover the floating HUD to pin and adjust modifiers, or click outside / press **Esc** to dismiss.

> To try a sample first, open Poe2Market and click **Try example item**. This searches for a Ruby Ring with Life and Strength.

## What is my item worth?

| Result | How to read it |
| --- | --- |
| **Low ask median** | Median of up to ten low asking prices. At least three comparable offers are required. |
| **Only ask / Asks** | One or two comparable offers. Check the individual listings before pricing. |
| **Nearby rolls** | A separate Unique comparison using 90% of eligible numerical thresholds. |
| **All mods present, one roll relaxed** | Each selected mod must appear. One eligible roll may fall below the nearby threshold. |

For the belt above, **29% Stun Threshold** is an implicit. Open **Trade filters** to check that Life, Strength and Dexterity are also selected. Use **Apply filters and check price** and **Copy Trade link** to inspect the listings. Unique comparisons preserve corruption status and selected charm capacity.

## Adjust the search

- **Price hotkey** lets you choose a letter, number or F1–F12 with modifiers. Release the shortcut to send Ctrl+C.
- **Listing type** defaults to Instant Buyout. It applies to both results and links.
- **Max** caps damage taken from blocked hits on Svalinn. Zero requires a perfect roll. **Exact** keeps the selected skill level. Review **Incomplete comparison** in Trade filters for unsupported or unrecognized modifiers and repeated Legacies.
- **Quick / Exact 100% / Broad -15% / Base** switches between fast similar matching (with `[SUM]` pseudo-totals and Q20 DPS), exact 100% matching (all mods, full rolls, Corrupted and Sockets), relaxed -15% rolls, and crafting **Base** searches directly on the overlay. Tablets and Uniques start in **Exact 100%** automatically.
- **Listings hover & filters** let you hover any listing row to inspect its full modifiers, filter by currency and listing age (`1d / 3d / 1w / 2w`), and open the search on the official Trade site.
- **Min** defaults to 100% for Uniques and Tablets (including Tablet **uses remaining**), and 85% for Rare and Magic rolls in Quick mode. Damage ranges compare by their average. Skill levels and gem levels stay at 100%. Catalyst-boosted `Ctrl+Alt+C` rolls are scaled automatically to match Trade. Enable **Start Rare/Magic gear at Exact (100%)** in settings to always start at 100%. Set Min to zero to require the mod at any value.
- **Icons & Custom Hotkey** can be toggled in settings (`Show item icons`, `Restore clipboard after custom hotkey`). Custom hotkeys send `Ctrl+Alt+C` so Tier and Roll% badges appear automatically.

<details>
<summary>Troubleshooting and data use</summary>

If the overlay stays hidden, check **Quick price overlay** and try **Price clipboard item** after copying equipment. For empty results, verify the league and base type, then inspect the selected mods. If Trade limits requests, wait for the displayed interval.

Searches send league, item type, rarity, Unique name when applicable and selected filters to PoE2 Trade. Local `status.json` includes search details. Share the release ZIP to keep personal settings and diagnostics private.

</details>

[Build from source](docs/BUILD.md) · [Report an issue](https://github.com/misternay/Poe2Market/issues)

Poe2Market code is licensed under MIT. The bundled localization data has separate attribution. [MIT License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.txt)
