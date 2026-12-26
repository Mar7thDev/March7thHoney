# Cosmos in a Box (StarRoads)

English | [简体中文](star-roads.zh-CN.md)

## Where players enter

At Trailblaze Level 21, open Travel Log, select **Cosmos in a Box** and follow the activity button. The hot `ActivityPanelCondition` row for panel `50171` sets both buttons to goto `6433`, which opens the star map directly. Either the limited module `5017101` or the permanent module `5017102` must be active. Start with **Tutorial Star Zone**, then follow the unlocked route through **Hub Station**, **Trailhead Harbor**, **Lushaka** and **IPC Direct Jurisdiction**. **Mingdi Fleet** has its own starting map.

The train also has an entrance. After main `1065009` the guide `8050200` in module `5016301` points to the console in group `82` of the Parlor Car, floor `10000004`. Its talk `1805020001` sets `FSV_GamingStarmapEntry` and opens the permanent console in group `74`. Interacting with it raises `G74_OpenUI`. The guide and the activity button have separate conditions.

## Overview

The 5.0 client module is `RPG.Client.StarRoads`. The player connects planets, trades resources and develops each galaxy. The client simulates resource routing and reports the result in `KECBBHAAKPE`. The server owns the map identities, paid links, structures, levels, funds, days, income, unlocks and saved progress.

| Content | Path |
| --- | --- |
| Entering, saving, uploaded maps, changes | `GameServer/Game/Activity/StarRoads/StarRoadsManager.cs` |
| Link, build, upgrade, purchase and attack | `StarRoadsManager.Operations.cs` in the same directory |
| Map validation and region membership | `StarRoadsManager.Map.cs` |
| Dialogue branches, guides and fiction | `StarRoadsManager.Story.cs` |
| Income, projects, election, planes | `StarRoadsManager.Economy.cs` |
| Quests, stages, officers, triggers and effects | `StarRoadsManager.Quests.cs`, `GameServer/Game/Mission/FinishType/Handler/MissionHandlerStarRoads.cs` |
| Handler and storage regression | `scripts/LoginSceneRegression/StarRoadsRegression.cs` |
| Handlers and packets | `GameServer/Server/Packet/Recv/StarRoads/`, `GameServer/Server/Packet/Send/StarRoads/` |
| Save table `PlayerStarRoads` | `Common/Database/StarRoads/PlayerStarRoadsData.cs` |
| Configuration | `Config/Custom/StarRoads.json`, model `Common/Data/Custom/StarRoadsConfig.cs` |

## Protocol

The names were recovered from the 4.8.51 client: the async state machine that awaits a reply shows which request it answers, and the `WriteTo` methods confirm which field number belongs to which member.

| Request | Reply | Meaning |
| --- | --- | --- |
| `DMCKCLKIIGP` 10688 | `GOKKFPGPKDG` 10681 | galaxy map data |
| `OBNPEOEALHL` 10768 | `FBIENCBGMEF` 10740 | enter a galaxy |
| `ANHKPCNKIAM` 10775 | `NOCPMHPDIPL` 10683 | leave |
| `EKBCHDHEBPK` 10691 | `NFDDCAGEGJP` 10748 | add (1) or remove (2) a link |
| `JHBFGEBAEEA` 10686 | `LNEGOJFLIHE` 10737 | choose a planet's base (1) or upgrade it (2) |
| `EOGDFDDOMFB` 10695 | `GNPFLJDAOLC` 10713 | build (1) or remove (2) a facility in a planet slot |
| `EGBMDHNPKFC` 10704 | `AEGOHPHIEIE` 10729 | build (1) or remove (2) a satellite |
| `HDBMBOCDFMP` 10702 | `CDAANAPGCGC` 10762 | buy a satellite on the map |
| `GHINAINALKH` 10709 | `EEAPCMCIJNM` 10745 | attack the beast of a sector |
| `GOFKLLABLBH` 10689 | `IDGHKAIDFHD` 10716 | end the day |
| `HICHPBJNNGL` 10766 | `ALMJNJMNGBN` 10697 | upload the settled map |
| `CCNIIHDHMED` 10705 | `DMCDBDEEPOA` 10731 | stars inside each region |
| `JMCDPBJAHHH` 10684 | `GDLPGNCAGDC` 10726 | story finished |
| `HKLIMLPHHGN` 10752 | `POCLKBGHLOH` 10757 | guide finished |
| `GBAEBIHKFJO` 10754 | `NLHJOEEBFKG` 10715 | unlock a tech |
| `OKDJDLGIJPO` 10717 | `GBKLLIGAOOP` 10734 | fiction reading progress |

`CEOAADIBJCN` (10722) and `CIDJMIKFOLO` (10706) have no sender in this client and no handler.

`KJLLMHOLADK` (10696) carries the changes and `GIFCIIODCMP` (10774) opens the result page. Points that are easy to get wrong:

- A galaxy without an entry in `LFIEMKOCMLI`, or with state 1, has neither a name nor an enter button. States: 2 locked, 3 not started, 4 in progress, 5 finished.
- `FDCFLAIILNG` is the last *finished* stage; the client adds one.
- Time is `StarRoadResource` 104 (days). The client derives the week itself, seven days each.
- The client takes back the effects it predicted for a slot unless the server pushed the same effect, with source 12, the planet and the slot, before the reply.
- `OCIMOABNKLM` asks the client for its map. The snapshot inside an operation can be older than the trade changes the operation causes, so most operations end with it.

## Progression and settlement

The server processes one map request per player at a time. A change and its reply stay together. A reconnect can resume the last galaxy. A late end-day packet after an explicit leave cannot reopen it.

- A map upload imports the client's trade allocation. An older snapshot cannot remove paid links, restore dismantled structures or promote planets. The server checks the galaxy id and body identities, ignores disconnected trade routes and rejects exports that exceed the source's production.
- Operations check the available balance before committing a change. The server uses the map's dimensions, the planet's development choices, the base's level and slots, facility requirements and satellite build limits. A repeated purchase or installation does not spend again.
- On Lushaka the server uses the pollution sector circles to mark affected planets. The 4.8.51 client reads the presence of `DGGFGAGCEAB` as `RequiresPurification` and its `ALNHBIOJODI` as the runtime id of the initial purifier. The server picks the first directly linked owned absorber. This source selection still needs a live comparison.
- Mingdi Fleet starts with five planes from resource `12` of `Galaxy_1005.ThemeResources`. They do not count as constructed planes. Construction requirements can use a quest shared with an officer who has not joined yet. That officer's commission effects still require recruitment. Fleet ports use the map's designated build area.
- A story can be settled only after its trigger and unlock conditions hold in the current galaxy. The client's `AEINAJOGHAE.IDHIHNMIKGB` writes automatic branch indices and explicit option indices in order. The server follows both, including the branch-only roots `10013500` and `10071700`. A missing, impossible or extra selection leaves the story open. The recorded outcome can be repeated without paying again.
- Guides use their own galaxy and prerequisites. The client alone observes whether the named dialogue window opened. Fiction bookmarks must belong to a sequence reachable from that chapter's root. The search tolerates the loops in chapter `1002`. Clearing a bookmark keeps the earned ending.
- Activity rewards use ordinary quests. The outer conditions in `FinishWay` include galaxy completion, construction, research, income and planet development. The manager also updates the corresponding ids from the custom table for caches made before these enum values were recognized. Milestones `8009091`–`8009093` count finished activity quests. Claiming an individual reward or a milestone uses the regular quest claim handler.

## Resources and storage

`Config/Custom/StarRoads.json` holds the gameplay fields of the provided `StarRoad*` tables and `Config/Gameplays/StarRoad/Galaxy_*.json`. Both raw and cache boots read this file. The star map positions and resource definitions are matched to OSBETAWin4.8.51.

The generated database store adds the `FictionEndings` column to `PlayerStarRoads`. A galaxy saved before `StoryReports` was added keeps its finished-story flags and starts with an empty report dictionary. The server does not reconstruct the choices of an older run. Existing fleet balances stay intact. Before deploying, stop writes and back up the database, application, resource cache and custom configuration together. Deploy the updated configuration with the server and restore the same set for rollback.

## Verification and remaining limits

Run the [login and scene regression](../testing/login-scene-regression.md) with a matching cache. The StarRoads regression uses the registered handlers with an in-memory KCP connection, reads back the temporary SQLite save and tests the previous schema and MemoryPack layout. The world 701 regression covers the train console. Server-side evidence does not establish the visual result or the exact timing of client interactions.

The server rounds upkeep reductions down, uses the exported quest id ranges for galaxy ownership, considers a project supplied by qualifying linked producers, counts each satisfied planet as one point of support and assigns a craftsman in range of multiple ships to the first. The result page counts level-four planets as prospering. These rules still need a live comparison.

The supplied galaxy table has no prerequisite for `1005` or `1009`. Washtopia (`1009`) has no stage rows, so it cannot award completion or the techs that depend on it. Rows for `1006` have no matching galaxy definition. Fiction chapters `1003` and `1004` reference roots absent from the supplied sequence table. No endings or rewards are generated for those missing definitions.
