# Cosmos in a Box (StarRoads)

English | [简体中文](star-roads.zh-CN.md)

This document describes the server side of Cosmos in a Box, the star map game added in 5.0: who computes what, the unnamed protocol, the configuration and what is still open. Read it before changing the activity or re-exporting its tables.

## Overview

Client namespace `RPG.Client.StarRoads`, panel `50171`, commands 10681–10775. The player links planets on a star map, develops them with the resources they trade and finishes the stages of each galaxy. Finishing a galaxy unlocks the next: 1010 (teaching) → 1008 → 1001 → 1007 → 1003.

The client simulates the map: which links are allowed and which resource goes where. It uploads the whole map (`KECBBHAAKPE`) with every operation. The server keeps that map and owns the rest: coins, days, weekly income, effects, quests, stages, officers, stories, election results, planes, and which galaxy is unlocked.

| Content | Path |
| --- | --- |
| Entering, saving, uploaded maps, changes | `GameServer/Game/Activity/StarRoads/StarRoadsManager.cs` |
| Each operation | `StarRoadsManager.Operations.cs` in the same directory |
| Income, projects, election, planes | `StarRoadsManager.Economy.cs` |
| Quests, stages, officers, stories, effects | `StarRoadsManager.Quests.cs` |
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

## Rules and where they come from

- **Read from the client**: link cost, the split and percentage of the income, the election formula, the result of an attack, galaxy and stage states.
- **Taken from the tables**: starting coins, base, facility and satellite costs, effects, quests and their finish conditions, officers, stories, techs, unlock conditions.
- **Assumed**: upkeep reductions round down; a quest belongs to the galaxy its ID names (`80008xx` is 1008); a project is finished when enough linked stars produce what it needs; a satisfied planet gives one point of support; a craftsman in range of several command ships works for one; the result page counts stars at level 4 as prospering.

The activity's rewards are ordinary quests (2000505–2000508, 8009001–8009099). The server only reports their progress; the player claims each once.

## Configuration

The `StarRoad*` tables, `StarRoadFinishway` and `Config/Gameplays/StarRoad/Galaxy_*.json` are hot update assets that the resource export does not name. `Config/Custom/StarRoads.json` holds what the server needs from them and is read on every start.

## Not verified and open

- Nothing here has been checked with a real client yet, except that the galaxy map opens.
- Galaxy 1007: the server does not mark planets as polluted (`DGGFGAGCEAB`), as the client's stand-in service does not either.
- Galaxies 1005 and 1009 have no predecessor in the tables. 1009 has no stages, so it cannot be finished, and the techs behind it stay locked.
