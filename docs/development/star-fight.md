# Morning Starlight (StarFight)

English | [简体中文](star-fight.zh-CN.md)

The StarFight panel is `50033` and opens at Trailblaze level 21. The OSBETAWin4.8.51 client filters its groups to `Season320` when `StarFightModule._InitGroupData` runs. Earlier `Season230` groups still exist in the resources. The server rejects attempts to start those groups through this panel.

## Finding the event

1. At Trailblaze level 21, open **Travel Log → Morning Starlight**. This is a scheduled event. The current client does not list it under Conventional Memoir.
2. Choose the guide for mission `8032301` and follow it to **Herta Space Station → Master Control Zone**. Talk to the marked researcher, then interact with the nearby test terminal.
3. Select an Easy stage and a team. After the first clear, select Hard in that group. Once the guide is finished, the activity button opens the event page directly.

`ActivityPanelCondition` routes the guide through `GotoConfig` entry `6237`. Module `5003301` controls mission availability. On floor `10001001` group `167` contains the researcher (`400001`). Group `166` contains the terminal (`300001`) and the interaction trigger (`300002`). Its dialogue opens `ActivityStarFightMainPage`. The completed guide uses shortcut `6238` to open the same page.

## Configuration and access

`StarFightManager.Groups` keeps the relationships from `ActivityStarFightGroup` and `StarFightStageConfig` that the binary cache omits. The module schedule comes from `Config/Custom/ActivityConfig.json`. Recheck the mapping and the trial lists when updating those tables. The final two group numbers are in the opposite order to their event IDs.

| Group | Module | Easy event | Hard event | Buff | Quest unlocking Hard |
| --- | --- | --- | --- | --- | --- |
| 101 | 5003301 | 423002 | 423012 | 3140009 | 6060104 |
| 100 | 5003302 | 423001 | 423011 | 3140002 | 6060100 |
| 105 | 5003303 | 423007 | 423017 | 3140007 | 6060120 |
| 106 | 5003304 | 423006 | 423016 | 3140006 | 6060124 |
| 104 | 5003305 | 423005 | 423015 | 3140008 | 6060116 |
| 102 | 5003306 | 423003 | 423013 | 3140005 | 6060108 |
| 103 | 5003307 | 423004 | 423014 | 3140004 | 6060112 |

Each event resolves to the matching world-level row in `PlaneEvent` and then to `StageConfig`. The server requires the stage, its group buff, the selected trial rows and the applicable battle targets to exist. An Easy clear or the corresponding completed quest unlocks Hard. With quest processing disabled, the saved Easy clear controls access. The normal player lineup and the story trial roster stay unchanged.

## Client messages

| Command | Meaning |
| --- | --- |
| `7165` → `7170` | GetStarFightData returns the player's records in field 15. A fresh account has none. |
| `7163` → `7168` | StartStarFightLevel accepts a group, difficulty in field 4 (1 Easy, 2 Hard) and an ordered team in field 11. Both group and difficulty are echoed. Field 12 contains the battle on success. |
| `7164` | StarFightDataChangeNotify updates one group before the ordinary battle result is sent. |

`StarFightModule.TriggerEnterBattle` supplies a formal avatar's active ID with type 3 or an offered special avatar ID with type 1. The server checks ownership, the group's trial list, duplicate base avatars and the team limit before creating a battle. A nonzero battle or stage ID in a result must match the active attempt. Omitted IDs use that attempt.

The group record is `JFGCABMMKAB`. These fields follow `StarFightGroupData.SyncGroupInfo` and the message writer.

| Field | Server property | Meaning |
| --- | --- | --- |
| 3 | `NDBGPGODBPH` | Hard attempted |
| 4 | `GroupId` | Group ID |
| 5 | `KDNBADEGDNK` | Best remaining turns on Hard |
| 7 | `EBDDDCBKPAC` | Highest difficulty cleared |
| 9 | `CEOEOEBOLNN` | Most waves cleared on Hard |

## Results and quests

`GamePlayStatic.CreateBattleStatsProto` writes completed waves to `BattleStatistics` field 10 (`CocoonDeadWave`), challenge turns used to field 9 and remaining turns to field 41 (`IEOGEFBLNEL`). The client seeds both stages with two waves. The Hard `StageInfiniteGroup` contains six. The battle uses the group buff and the stage owns its hard-mode marker.

- Easy requires two waves within five turns. Its battle target is `5001704`.
- Hard allows six turns. Targets `5001701`–`5001703` correspond to three, four and five waves. The separate perfect quest requires six. `StarFightStageFinishWithWave` matches each row's event, turn limit and minimum waves. Aggregate quests count the completed group milestones.
- Quitting grants no progress. A Hard timeout credits the waves already cleared. An ordinary defeat records the attempt only. A stronger record has more completed waves, or more turns left at the same wave count. The five-wave Hard clear follows the client's all-targets-complete rule. These settlement decisions are server interpretations of the client fields and resource tables.
- Reward items are claimed through the ordinary quest system. Replaying a stage cannot reopen a claimed quest.

## Deployment and verification

Stop the server and back up the program, configuration and database together. Startup creates the `PlayerStarFight` table automatically. To roll back, stop the server and restore the matching backup. Quest progress and items earned after that backup will also be rolled back. The resource cache can stay in place if it contains the corresponding events, stages, trials, targets, quests and buffs.

Run [LoginSceneRegression](../testing/login-scene-regression.md) with a matching cache. `StarFightRegression.cs` sends the requests through the registered handlers and inspects the outgoing protobuf messages, rejection paths, both difficulties, partial and perfect results, repeated reports, cross-account isolation and the temporary SQLite record. The regression synthesizes combat reports. A client session is still needed to check the panel, actual wave spawning, end-of-battle flags and animation timing.
