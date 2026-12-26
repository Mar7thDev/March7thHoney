# Clockie: Dreamjoy Memoir

English | [简体中文](clock-park.zh-CN.md)

## Finding the filming site

In OSBETAWin4.8.51, reach Trailblaze Level 21 and finish main mission `1033101`. Open **Travel Log → Conventional Memoir → Clockie: Dreamjoy Memoir**, track **Stopped Clock**, then speak to Pisce at Clock Studios Theme Park. After the opening conversations, use **Dreamjoy Memoir Filming Site** on the map. The [activity guide](activity-access.md) also lists the route under `/activity clock`.

Panel `50012` uses module `5001202`. Its guide `6201` points to `8022101`. The repeat visit `28001` points to entrance `2032101` and marker `2401`. The guide starts in group `197`. The conversations open Pisce in group `196` and the marker in group `303`.

## Scripts and side stories

| Script | Required objective | Ending | Alternate ending | Special mission from its item |
| --- | --- | --- | --- | --- |
| 1 | `802210101` | 103 | — | 8022111 |
| 2 | `802210801` | 205 | 206 | 8022110 |
| 3 | `802212004` | 305 | 306 | 8022113 and 8022114 |
| 4 | `802212404` | 450 | 460 | 8022115 |
| 5 | `802210311` | 550 | 560 | 8022112 |
| Anthology | Main mission `8022104` | High score | — | — |

The first ending grants the item for special mission `8022111`. Accept it from the activity and complete the conversation before returning to editing. The first two filming challenges have follow-up conversations that open the third and fourth scripts. Progression to script five includes the emotion dialogue and the story encounter in main mission `8022103`.

Each main ending contributes 2,000 units of editing progress once. A replay can start at an unlocked chapter. For scripts 2–5, finish the main ending and then select the other route at the branch. The alternate ending counts separately and adds no editing progress. Chapter `305` awards two different props. The server validates the full bundle before changing the inventory, skips any unique props already owned, and keeps a failed settlement available for retry.

| Editing progress | Map group in floor 20321001 | Raid | Follow-up objective |
| --- | --- | --- | --- |
| 40% | 290 | 44305001 | 802212004 |
| 60% | 292 | 44305002 | 802212404 |
| 100%, after the closing conversation | 291 | 44305003 | 802212204 |

The last raid has difficulty levels 0, 1 and 2. Each higher difficulty requires a clear of the previous one. The raid manager records first-clear rewards separately for each difficulty. A direct town mission request cannot start a raid's internal story.

## Server behavior and limits

`ClockParkManager` validates the script, round and expected operation. The player can suspend the run and reconnect with the same transaction, choices, cards, dice and slot machine token. The server checks the exact dice supplied, the chosen card actions, chapter targets, checkpoints and single-use gain modifiers. A failed check ends the run. The client reports results for movie and shooting rounds. Their presentation and scoring input still require client testing.

`Config/Custom/ClockPark.json` contains gameplay fields from the supplied ClockPark tables. Starting attributes, ordinary hands, the mix of low, middle and high rolls, bonus placement and the per-round Anthology score are server choices where full dealing data is absent. The talent lists are empty and the available buffs apply automatically. Manual talent and buff requests return errors. The server publishes progress, endings and achievements through the existing mission and quest systems.

`Config/Custom/SceneGroupStates.json` lists allowed transitions by floor and group, and the Hanu board bindings from `MazePuzzleWolfBro`. The group request carries the previous state in field 13 and the target in field 5. A retry of an already applied transition leaves mission progress unchanged. In the first challenge, board `16` uses the television in group `3`, portals `25` and `26`, the rocket in group `17` and the last enemies in group `12`. The server checks live targets before spending ammo. Launcher refill, ammo drops, the configurable ammo cap and the final floor switches use server rules where the exported graph omits parameters. Individual projectile trajectories and bonus target scoring still need real-client verification.

## Deployment and verification

Stop writes and back up the application, matching cache, custom configuration and SQLite database together. Deploy both configuration files with the matching application. The generated database layer adds `PlayerClockPark` and the `GroupStates` and `WolfBroGames` columns to `Scene`. Existing players start with empty state in those fields. Roll back by restoring the complete backup together.

Run the [login and scene regression](../testing/login-scene-regression.md) with a matching cache. `ClockParkRegression.cs` drives registered handlers over the test connection, checks blocked and duplicate requests, follows the story gates and reads back the saved progress from temporary SQLite. This exercises the server. A real client is still needed to verify navigation, visuals, timing and interaction prompts.
