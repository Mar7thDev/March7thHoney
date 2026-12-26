# Underground Treasure Hunt

English | [简体中文](treasure-dungeon.zh-CN.md)

## Entry

At Trailblaze Level 21 after mission `1011503`, open **Travel Log → Conventional Memoir → Underground Treasure Hunt**. Track **Underground Travelogue (I)**, talk to Balaway the Miner's Lamp in Boulder Town, then visit Aksay in the Great Mine. Return to Aksay after each surface expedition to unlock its deep route and the next ruin.

Panel `50004` uses resident module `5000408`. Goto `20001` selects entrance `2012101`, marker `2265` and client group `118`. The menu uses `801210601`. The introduction `801210102` opens the first expedition.

## Exploration and storage

`Config/Custom/TreasureDungeon.json` projects the supplied OSBETAWin4.8.51 tables for surface routes 10, 20, 30, 40, 50 and deep routes 11, 21, 31, 41, 51. The server chooses a configured 5×5 map, rolls item, guest and enemy slots once, and keeps them across suspension. Uncover tiles, fight guardians with a separate expedition party, collect supplies and find the key. The final teleporter requires clearing the remaining enemies. Relic gains persist by ruin. Floor quests grant rewards through the ordinary quest claim handler.

A suspended run retains its map, party health and energy, inventory and action timers. Abandonment removes the run while keeping floor records. `PlayerTreasureDungeon` is a new player table. Stop writes and back up the application, SQLite database, resource cache and custom configuration together before deploying. Ship the new JSON alongside the application. Restore the entire set together for rollback.

## Verification and limits

The [login and scene regression](../testing/login-scene-regression.md) exercises the registered handlers, story route, battle results, repeated requests, floor transitions, temporary SQLite records and reward claims. The story-disabled Great Mine marker still needs confirmation. Random choice weights, stamina overflow and enemy action timing use server rules where the export lacks exact behavior. Real-client navigation, effects and battle balance remain unverified.
