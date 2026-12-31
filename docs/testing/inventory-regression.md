# Inventory cost regression

English | [简体中文](inventory-regression.zh-CN.md)

`InventoryRegression` checks that item removal, shop purchases, item and relic synthesis and item use validate counts and balances before they grant anything. Run it after changing `InventoryManager` removal, `ShopManager`, synthesis or item use.

Project: [`scripts/InventoryRegression/`](../../scripts/InventoryRegression/)

## How to run

From the repository root:

```powershell
dotnet run --project scripts/InventoryRegression/InventoryRegression.csproj -c Release
```

Expect `Inventory regression checks: <n>, failures: 0`. `scripts/verify-security.py` runs it as part of the security gate.

## Prerequisites

- Needs no game resources: the program fills synthetic item, shop, compose, relic and reward rows into `GameData`.
- It uses a temporary SQLite database and an isolated configuration and starts no network service. It wires the managers under test individually and reads the tracked ExRank definitions.

## What it covers

- `RemoveItem` rejects non-positive counts and never overdraws a currency; `TryRemoveItems` removes nothing unless every merged cost is positive, fits an int and is affordable. A destroy of `0xC4653600` Jade, of zero items or of more than owned is rejected.
- Shop purchases reject `GoodsNum` 0 and `0xFFFFFFFF`, reject a purchase the balance does not cover, and charge the full price of an affordable one. A goods row that holds several items grants all of them per piece.
- Limited goods: a purchase above the limit is refused without a charge, purchases add up and appear in the shop list, and daily, weekly and monthly goods come back at their own reset while a permanent limit does not. `CYCLE` goods are not limited, because no table states when a cycle begins. The count survives a database round trip, a save from before the column loads empty, and a goods row in the older seven-member cache layout is still readable. A periodic save while the charge is still syncing stores neither the charge nor the count, and an overlapping request is refused.
- Item synthesis ignores client cost entries for normal recipes, accepts special-material payments only from the recipe's `SpecialMaterialCost` list and in the exact amount, enforces `MaxCount`, and rejects a recipe without any cost (an older cache without the formula columns).
- Relic synthesis accepts only a relic from the recipe's `RelicList`, a main affix from the relic's main-affix group, and at most two distinct sub affixes from its sub-affix group that differ from the main stat. Designated sub affixes cost at least one resin per relic in `WrItemList`. The recipe cost is charged; client cost entries cannot add currency.
- Using an item requires owning the used count; the items are removed before any reward is granted, and each of them pays its reward. Several packs that open on purchase are all opened when bought at once.
- The `FinishCosumeItemMissionCsReq` regression checks the response, debits and successor state. Fixed handovers combine duplicate costs and verify the full balance. A selected handover charges the configured quantity of the chosen item, even if the request omits the quantity. Wrong mission types, invalid selections, insufficient inventory and repeated submissions cannot advance the objective. The test pauses inventory sync to exercise overlapping submissions.

- Auto-lock and old player settings, maximum relic rolls and repeat clears of a stack or currency.
- Energy conversion, one-shot requests, challenge record resets with reward retention, best split scores and version-specific GridFight values.
- Nameless Honor EXP, concurrent claims, missing or invalid tables, repeat claims and mixed rewards.
- ExRank toggling, protected avatar deletion, equipment release and active team repair.
- World shop reputation: the level follows from the reputation held, a level reward is paid once and only when reached, and the shop list carries level, EXP and the claimed levels.
- A farming run takes its Trailblaze EXP from MappingInfo, borrows it from another world level of the same stage when the row lists no items, credits it once, and pays none on a bonus run. Its drops then come from the nearest lower world level that lists some, or else from the nearest higher one; a level with drops of its own keeps them.
- Stagnant Shadows are found by ID and world level when two of them share their stages, from fresh tables, from a cache with the index and, as far as its stage table allows, from an older cache.

## Not covered

Other packet handlers, real resource data and the real client's handover and synthesis requests. In particular, the extra resin price of designated sub affixes is not in the resource tables; the server only requires at least one resin per relic.
