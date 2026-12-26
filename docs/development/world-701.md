# World 701 story and train travel

English | [简体中文](world-701.zh-CN.md)

## Entry paths

- **Continue the story.** Finish main mission 1054804 and return to the Astral Express. Follow the marker in the parlor car, enter raid 40601 and complete its two floors. Leaving the finished raid returns the team to the train.
- **Use the world map's early access button.** The 4.8.51 client checks system function 10009, which requires main mission 1011503. The [world unlock handler](../../GameServer/Server/Packet/Recv/Scene/HandlerWorldUnlockCsReq.cs) starts 1065000 through ordinary mission acceptance. It leaves the previous world's missions untouched. Clicking again cannot grant rewards or skip the opening sequence.
- **With missions disabled**, the train's warp chart and the permanent game console are exposed in the map and scene snapshots. The activity schedule still controls the game console, and an explicit saved zero is respected.

The chapter's route is defined by the supplied `MainMission`, `MissionInfo`, `TrainExteriorConfig`, `MazeFloorUnlock` and `WorldUnlockConfig` data. The current beta's [travel rules](../../GameServer/Game/Mission/MissionManager.WorldTravel.cs) also recognize the older worlds listed in its early access table. The end mission of a preview is a progress boundary. Unlocking only starts the listed initial mission.

## Main route

| Main mission | Where to go | Event that advances the route |
| --- | --- | --- |
| 1065000 and 1065001 | Train 1000001, raid 40601 | The group 423 marker leads to the raid. The first shooter sequence writes `FinishRaiden` in group 6. Transfer to 40601002, finish the dialogue, then leave. |
| 1065002 | Train 1000004, destination 10601001 | Use the warp console in group 10. After the jump, follow the town dialogue and finish message performance 1510601. |
| 1065003 | Destination 20602001, entrance 2060201 | Complete the formation boards in groups 80 and 81 and win the event battles. |
| 1065007 | Destination 20609005, entrance 2060905 | Follow the stopover and return through the town to the train. |
| 1065008 | Destination 20601001, entrance 2060101 | Use the outpost console, the saucer boarding points, the second gate and the gravity puzzle. Follow the transport to 2060301 and back. |
| 1065009 | Train rooms 1000003 and 1000004 | Visit 2060902 and return to the train for the closing dialogue. |
| 8050200 | Train 1000004 | Interact with group 82, prop 300001. Dialogue 1805020001 sets `FSV_GamingStarmapEntry` and activates the permanent console in group 74. |

The warp chart and the [Cosmos in a Box](star-roads.md) console are separate objects. The guide uses module 5016301. The activity panel 50171 also offers its own entry at Trailblaze Level 21. See [Flying Saucer and Raiden](flying-saucer.md) for the shooter controls, exploration records and shop.

A jump parks the train and replies with its world and floor. Landing uses the scene entry flow. The destination of a running jump objective is valid even when finishing that same objective unlocks its floor. A rejected request preserves the previous destination. Story battles settle against the stage and location recorded at entry. A stale nonzero battle or stage ID leaves the pending attempt intact.

## Ships that move

Floor 20602001 and its Forgotten Hall copy 30150003 have the `GroupCarrier` feature. Each ship carries a list of groups, and the floor saved value `FSV_C002FM` (0 to 2) selects the formation that places the ships. The client moves its own groups but reads every position from the server as a world position. `SceneInstance.PlaceInGroup` and `PlaceAnchor` therefore apply the same shift to entities and spawn anchors, using [GroupCarriers.json](../../Config/Custom/GroupCarriers.json), a compact copy of the client's `LevelGroupCarrier_Floor_<floor>.json`. An authored position on these floors is wrong by up to 2 km: the enemy exists but stands far outside the arena.

## Exploration and side quests

| Mission | Player route | What the server keeps |
| --- | --- | --- |
| 4010149 → 4010150 | Solve and open a gravity ball chest. Complete message performance 1511701, speak to the town contact in group 379, then turn in all 13 pieces to group 378. | Each board supplies one item 150105. Incomplete or repeated submissions leave the inventory intact. The collection spans entrances 1060101, 2060101, 2060201, 2060902 and 2060903. |
| 4010268 | After 1065003, find the contact in group 264 at 2060201. Solve the introduction at the board in group 14, talk to group 267 and clear the saucer encounter in group 83. Return to groups 268 and 269. | The exploration objective unlocks free play. Complete the easy, hard and first three advanced stages to unlock the last stage. The board restores opened chests and interrupted reveals. |
| 3060000 | After 1065000, use the Gugugu terminals in groups 231, 288 and 289 at 1060101, 143 and 145 at 2060101, and 216 at 2060201. Follow each performance to its nearby area trigger. | The terminals share the introduction. Each location shows its own menu progress even though the performances use floors from earlier worlds. |
| 5000600 | After manual acceptance, speak to the broadcaster in group 179 at 1060101. Choose a voice, visit the camp at 2060903, interact with group 18 and follow the vehicle back to group 388. | The first choice controls the broadcast. The vehicle in group 19 waits for step 500060005 and preserves its state on reload. |
| 2065008 → 2065009 | After manual acceptance, follow groups 252–256 in town and enter raid 40606. Explore the three sites or follow one of the other dialogue branches. Leave the finished raid to reach checkpoint 206500808. | An unfinished trip can resume from the return objective. Both town endings stay available until the player settles one and completes the final conversation. |

The [mission rules](../../GameServer/Game/Mission/MissionManager.World701.cs) interpret the first gravity item as the trigger for the hidden manual objective. A returning player who already holds the item can continue without another chest. The [board rules](../../GameServer/Game/Scene/SceneInstance.FleetPuzzle.cs) derive reward states from the client graph's stage predicates, chest targets and reveal requests. Some exported server actions contain no parameters, so the transition from hidden to collectible is inferred. The client reports individual puzzle completions. The server checks prerequisites and calculates aggregate completion.

## Other story routes

| Mission | How the route branches |
| --- | --- |
| 2065000 | After manual acceptance, leave the town and visit 2060903, 2060905 and 2060901. Checkpoint 206500015 returns to town. The second ending visits 2060902 and uses message 1510801. Settling an earlier ending also switches the NPC in group 353 or 355. |
| 2065003 | Accept in the fleet, then choose at 206500303. Helping uses messages 1511101 and 1511301 and a visit to town. The alternative uses 1511201 and visits 40604002, 40603001, 40604001 and 40604003 before event 20601201. These are direct scene transfers. Only the active objective permits its raid-typed location without an open raid. |
| 2065004 | After accepting in town, read 1511401, visit the train, then return to checkpoint 206500419. One route uses message 1511501. The other activates the mascot in group 44 at 2060901, then event 20601202 and checkpoint 206500439 at 2060905. |

The server resolves dialogue reports by the slot declared in the mission even if no name accompanies the choice. A stale variable update cannot open a conflicting route. Choosing an ending restores its declared values from the predecessor chain. The replay history retains the other endings and the selected ending's final conversation determines completion.

## Chapter investigations

- Mission 4340600 uses town NPC menus. Group 336 sends the two flowers to train groups 69 and 81. Group 279 offers a free or paid answer. Give a listed item to group 278, wait for its response, then give an item to group 274. For example, shops 374 and 333 sell eligible items 408453 and 408208. The client menus check for an unfinished interaction and can submit the result directly. The server treats the first valid dialogue or affordable gift on the town floor as a manual acceptance and also accepts an explicit request.
- After 1065000, objective 434060105 waits for the translation switch written by 106500243. Read the murals in town group 427 and interact with group 397. After 1065009, investigate the train props in groups 71, 72 and 73. The books awarded by each mural stay in the collection after main 4340601 settles.
- After 1065009, follow the buttons in groups 343–345 at 1060101 and then group 161 at 2060101 for 4340602. Group 161 reads the introduction's completion even though it happened in town.
- Mission 4340603 uses groups 386 at 1060101, 273 at 2060201, 162 and 163 at 2060101, 26 at 2060903, 51 at 2060901 and 63 at 2060905. The counters are independent of visit order.
- For 4340604, visit 2060901, 2060902 and 2060903 after 1065009 and finish the associated dialogue. For 4340605, speak to the NPC in town group 156. One selected dialogue outcome counts.

## Mascot encounters and the Changle Sanctum follow-up

The 4.8.51 table labels these mascot missions as world 601. Their actual objectives and group graphs are on world 701 floors. At Trailblaze Level 21, interact with the sound cat in each group below. A solved puzzle sends interaction 111120. On boards with a battle alternative, winning the encounter opens the same follow-up conversation. Only one route can settle. The conversation sets the floor value to 2 and the client requests 112131 to conclude the encounter.

| Entrance | Puzzle or battle | Separate interaction |
| --- | --- | --- |
| 1060101 | Groups 158 and 162 | Follow the dialogue in groups 292 and 294. |
| 2060101 | Groups 115 and 120 | Group 148 requires the battle in event 20601233. After 1065008, group 142 also offers the independent dialogue for 3060010. |
| 2060201 | Groups 167 and 168 | The final linked encounter closes the collection objective 4010267. |
| 2060905 | Group 59 only offers the puzzle | Group 61 concludes 4010269 independently of the collection. |

The [sound cat handler](../../GameServer/Game/Scene/SceneInstance.SoundCats.cs) derives the server property `SGP_SCFinish` from the successful open interaction. This link is inferred from the empty server prop-state task and the objective waiting for the property. The client evaluates the puzzle itself. A raw property write cannot stand in for the interaction. The same mechanism advances the story board at 2060901, group 44.

Changle Sanctum has a separate follow-up for module 5016402. After 1021501 and 4020103, visit 1020201, group 217. Talk 805010101 activates the permanent conversation in group 218. Both groups use the old challenge entrance's position, so the server hides group 170 while this guide or its successor is active. The earlier introduction 8017101 determines which version of the dialogue the client plays. Disabling missions retains the existing activity defaults.

## Verification

[World701Regression](../../scripts/LoginSceneRegression/World701Regression.cs) runs inside the [login and scene regression](../testing/login-scene-regression.md). The ordinary route starts with predecessor 1054803 completed. The replay reports the configured talks, switches, group properties, message choices, jumps and battle outcomes through the registered handlers over in-memory KCP. It does not force completion of the intervening main missions. A separate account exercises early access.

[World701BranchesRegression](../../scripts/LoginSceneRegression/World701BranchesRegression.cs) exercises the collection, board, terminal and camp handlers, premature raid entry, a saved expedition and the [rewind flow](mission-system.md). The replay starts manual missions with their ordinary acceptance request. Some beta groups, including town group 252, contain an empty NPC list. Their map objective can be checked independently, but the export does not establish the initial click target for every manual mission.

[World701StoriesRegression](../../scripts/LoginSceneRegression/World701StoriesRegression.cs) and [World701ExplorationRegression](../../scripts/LoginSceneRegression/World701ExplorationRegression.cs) share those isolated accounts and packet helpers. They follow the supplied dialogue, message, stage and transfer data. The client export does not identify the interaction sources for 434060107, 434060114 and 434060406. The replay sends their configured dialogue reports directly. It also has no identified initial completion event for manual mission 4340607, which remains outside these checks.

[World701MascotRegression](../../scripts/LoginSceneRegression/World701MascotRegression.cs) follows both ways of completing the boards, the standalone fight, the independent puzzle and the Changle dialogue. It checks the compound objective, repeated interaction, the level gate and restoration after travel.

The regression covers the mandatory server-side route and the persisted destination. Optional conversations, actual movement between markers, animations, battle simulation and rendering of the star map still require a matching client.
