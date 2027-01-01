# Poe2Market

Hover an item in Path of Exile 2 and press **Ctrl+C**. See the asking price for comparable rolls beside your cursor.

[**Download for Windows x64**](https://github.com/misternay/Poe2Market/releases/latest) · [ภาษาไทย](README.th.md) · [Changelog](CHANGELOG.md)

![Two price cards. Left: Headhunter in Exact mode, low ask median 297 divine. Right: a Rare Ruby Ring in Quick mode, low ask median 1.5 exalted.](docs/example.png)

*A Unique in Exact mode and a Rare ring in Quick mode.*

![Two price cards. Left: a Spark gem searched at Level 20+, low ask median 2 chaos. Right: a stack of 8 Divine Orbs with the poe.ninja price and 7-day trend.](docs/example-gem-currency.png)

*A gem searched at its own level, and a currency stack with its poe.ninja trend.*

The pictures show the v1.6.4 overlay drawn outside the game with sample items and prices from Conquerors of Wraeclast on 1 January 2027. Seller names are replaced.

## Install

You need GameHelper 3.1.0 or later.

1. Open **Settings → Plugins → Add from GitHub** and paste `https://github.com/misternay/Poe2Market`.
2. Choose **Use DLL**, confirm and enable **Poe2Market**.
3. For later releases, use **Check for updates → Update**. Your settings are kept.

To install by hand, extract the ZIP from the [latest release](https://github.com/misternay/Poe2Market/releases/latest) into `GameHelper/Plugins`, then select **Reload all plugins** and enable the plugin.

## First price check

1. Check that the league shown in the plugin matches your character. League and currency rates are filled in from LootValue or poe.ninja.
2. Hover an item and press **Ctrl+C**. Equipment, Tablets, Uniques, gems and currency work in English, Thai, Portuguese (BR), Russian, Spanish, Korean, German, French and Japanese.
3. Move the mouse over the card to pin it. Click outside or press **Esc** to close it.

Press **Ctrl+Alt+C** instead to also see the tier and roll percentage of each modifier. To try the plugin without an item, click **Try example item** in its settings.

## Read the price

| On the card | Meaning |
| --- | --- |
| **Low ask median** | Median of 3 to 10 low asking prices. |
| **Only ask / Asks** | Only one or two comparable offers. Check the listings before pricing. |
| **No priced matches** | Nothing comparable is listed. Try **Broad -15%** or turn off some modifiers. |
| **Reference: Nearby rolls** | Shown in Exact mode. Lowers the minimum of most rolls to 90%. |
| **Reference: All mods present, one roll relaxed** | Every selected modifier is present, but one roll may be lower. |
| **poe.ninja** | Market price and 7-day trend. Currency shows this first. Click **Search live Trade** for listings. |
| **Incomplete comparison** | Some modifiers could not be compared. Hover the line to see which. |

These are asking prices, not completed sales.

## Adjust the search

| Mode | What it searches |
| --- | --- |
| **Quick** | The main stats at about 85% of your rolls. **SUM** lines combine your own resistances, attributes or Life. |
| **Exact 100%** | All comparable modifiers at full rolls, the same corruption state and at least as many sockets. Socketed runes are left out. Uniques and Tablets start here. |
| **Broad -15%** | The modifiers you have selected, at 85% of your rolls. |
| **Base** | The crafting base without modifiers, with the same corruption state, at least as many sockets and, from item level 75, at least your item level. |

- **Modifiers:** click a line to turn it on or off, or edit the number on the right. Then click **Search**. Zero accepts any value.
- **Skill and gem levels** are never rounded down in Quick or Broad.
- **Damage such as "Adds 10 to 20"** is compared by its average, as Trade does.
- **Unidentified Uniques:** if several are possible, pick one from the list to price it by name.
- **Listings:** hover a row to see that item's modifiers. Filter by sale type, currency or age. **Trade** opens the search in your browser and **Copy** copies the link.
- **Dropped filters:** if Trade rejects a search as too complex, the card says which filter was left out.

Settings let you change the hotkey, start Rare and Magic gear at Exact, hide item icons and choose the default listing type. The default is Instant Buyout. A custom hotkey copies with Ctrl+Alt+C and can restore your clipboard afterwards.

<details>
<summary>Troubleshooting and data use</summary>

- **Nothing appears after Ctrl+C:** check that **Floating price check overlay** is on. If Radar or health bars are missing too, press **F9**, the default GameHelper key that hides and shows all plugins. You can also click **Price clipboard item** in the plugin settings.
- **No results:** check the league and base type, then the selected modifiers.
- **Wait 5s:** Trade limits how often you can search. Wait for the countdown.

Searches send the league, item type, rarity, Unique name and selected filters to PoE2 Trade. Prices and trends come from poe.ninja. Item icons are downloaded from the PoE and poe.ninja image servers. The local `status.json` file records your last search, so share the release ZIP and not your own plugin folder.

</details>

[Build from source](docs/BUILD.md) · [Report an issue](https://github.com/misternay/Poe2Market/issues)

Poe2Market code is licensed under MIT. The bundled localization data has separate attribution. [MIT License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.txt)
