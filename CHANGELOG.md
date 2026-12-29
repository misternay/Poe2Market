# Changelog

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
