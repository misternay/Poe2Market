# Changelog

## 1.6.4

- Search by name when an unidentified Unique has been identified or picked from the list.
- Include the gem level in default gem searches.
- Always show when a Trade search had to drop the Corrupted or Rarity filter, and retry without Rarity if dropping Corrupted is not enough.
- Compare "Adds # to #" damage on Rare and Magic items by its average, and add up repeated stats from Ctrl+Alt+C, as Trade does.
- List Rare and Magic modifiers with numbers that could not be compared under Incomplete comparison.
- Count only your own resistances, attributes and Life in `[SUM]` totals. Minion, ally, enemy and conditional bonuses are left out.
- Keep skill levels such as +3 to Level of all Melee Skills at their full value in Quick and Broad.

## 1.6.3

- Split clipboard input, item parsing, Trade queries, pricing and the overlay into separate folders.
- Reduce allocations when matching item base types while preserving the existing matches.

## 1.6.2

- Prevent overlapping searches from reserving the same Trade request capacity.
- Keep partial quotes tied to the item that triggered the search, including when the overlay is dismissed or reused.
- Run the offline tests before packaging and include the MIT license and third-party notices.

## 1.6.1

Fixed HTTP 400 (`Query is too complex`) errors on unauthenticated PoE2 Trade searches for broad 1–2 mod Magic/Rare items:

- Parses official Trade API JSON error codes/messages instead of showing a generic `Trade HTTP 400`.
- Automatically retries without the `Corrupted` filter when hitting guest query complexity (`error.code = 2`) and displays a clear note suggesting clicking **Trade** to apply the filter in your logged-in browser.
- Keeps the **Trade** button enabled even when a complex query fails, opening the league's official Trade search page directly.

Update through GameHelper 3.1.0+ under Settings > Plugins > Check for updates, or extract Poe2Market-v1.6.1.zip into Plugins/.

## 1.6.0

Major PoE2 HUD redesign and pricing engine upgrade:

- **PoE2 HUD Price-First Layout:** Hero price and 7-day trend card now sit directly beneath the rarity header banner for instant scanning, paired with clickable modifier strips (glowing left indicator bar + subtle roll-% quality meter), ornamental antique-gold dividers, and a compact single-row action toolbar.
- **Equipment Stats (Q20 Normalized), Pseudo-Totals & Base Mode:** Parses weapon DPS (Total/Phys/Ele DPS, APS, Crit) and defences (Armour, Evasion, ES, Ward, Block, Spirit) normalized to 20% quality, adds combined `[SUM]` pseudo-totals (Total Elemental Resistance, Total Attributes, Total maximum Life) for Rare items, and adds a 4th **Base** preset for crafting bases.
- **Hover Listing Tooltip & Filters:** Hover any row in the Listings table to inspect the listed item's full implicit, explicit, fractured, enchant, desecrated and rune modifiers (zero extra API calls). Added Currency (`Any / Ex-Div / Chaos / Exalted / Divine`) and Listed Age (`1d / 3d / 1w / 2w`) filters.
- **poe.ninja Economy, 7-Day Sparkline & Currency/Gems:** Background 60-minute `poe.ninja` economy integration supplies auto-detected league, fallback Divine/Chaos/Exalted conversion rates without requiring LootValue, area-filled 7-day price trend sparklines, and instant Currency/Fragment/Essence/Rune/Soul Core/Gem pricing with stack totals.
- **Smart `X-Rate-Limit-*` Pacing:** Reads PoE2 Trade rate-limit headers across 10s/1m/5m/6h windows and displays a live countdown to help avoid 30-minute IP timeouts.
- **Tier & Roll% Badges, Catalyst Fix & Auto-Focus Restore:** Shows `[P1 92%]` / `[S1 100%]` badges from `Ctrl+Alt+C`, automatically scales pre-catalyst `Ctrl+Alt+C` rolls (e.g. `Quality (Minion Modifiers): +40%`) to match PoE2 Trade values, sends `Ctrl+Alt+C` with clipboard restore on custom hotkeys, and automatically returns focus to PoE2 after clicking overlay controls so the next `Ctrl+C` works on the first press.
- **Real Item Icons, Unidentified Uniques & 9 Languages:** Caches official PoE CDN / poe.ninja item icons locally (toggleable in settings), identifies unidentified Uniques via art or single-unique base (with clickable candidates for multi-unique bases), and supports English, Thai, Portuguese (BR), Russian, Spanish, Korean, German, French and Japanese tooltips.

Update through GameHelper 3.1.0+ under Settings > Plugins > Check for updates, or extract Poe2Market-v1.6.0.zip into Plugins/.

## 1.5.8

Redesigned the floating price check overlay with interactive modifier filters, one-click **Quick / Exact (100%) / Broad (-15%)** presets, Corrupted and Socket toggles, direct **Trade** link opening, and a live listings table showing price, item level, seller and listing age.

Tablets now match **uses remaining** (`pseudo.pseudo_number_of_uses_remaining`) and start at **Exact (100%)** with all modifiers selected and corruption status matched. Rare and Magic items also support **Exact (100%)** comparisons with automatic separate reference prices when exact matches are scarce, plus an optional setting to start Rare/Magic gear in Exact mode.

Improved Ctrl+C detection reliability (including fast taps and Ctrl+Alt+C), moved cache loading and status writes off the render thread, and added progressive loading feedback so primary prices appear immediately.

Update through GameHelper 3.1.0+ under Settings > Plugins > Check for updates, or extract Poe2Market-v1.5.8.zip into Plugins/.

## 1.5.7

Improved Unique price comparisons for Svalinn, The Fallen Formation and Mageblood. Supported searches now account for granted skill levels, socket counts, local defences and ambiguous stat IDs. Svalinn's damage taken from blocked hits now uses a maximum, including 0%.

The overlay shows the median of up to ten low asking prices. Check Trade filters when you see Incomplete comparison. Some negative rolls, multiline modifiers and duplicate Legacy counts still need manual review.

Update through GameHelper 3.1.0+ under Settings > Plugins > Check for updates, or extract Poe2Market-v1.5.7.zip into Plugins/.

## 1.5.6

The quick overlay highlights suggested prices and separates reference offers. Trade filters now show modifier minimums in a table with Select all and Apply filters and check price. Pricing logic is unchanged.

## 1.5.5

GameHelper GitHub install and updates. See the README before the first upgrade.

## 1.5.4

Price English equipment in GameHelper using Instant Buyout, configurable shortcuts and roll comparisons. LootValue supplies optional conversion rates. Heavy Belt base stats use implicit filters.
