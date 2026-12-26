# Track Photo

English | [简体中文](track-photo.zh-CN.md)

The camera activity on panel 50017 uses a temporary raid. The [component](../../GameServer/Game/Activity/TrackPhoto/TrackPhotoManager.cs) owns each player's live attempt and personal records. [TrackPhoto.json](../../Config/Custom/TrackPhoto.json) carries the numerical entry and scoring fields from the OSBETAWin4.8.51 `TrackPhotoStage` and `TrackPhotoTrashCanConfig` tables. The matching resource cache supplies the actual raid entrances, groups, NPCs and props.

## Finding the activity

At Trailblaze Level 21, open the event panel and select **Operation Memoria Snapshot**. Follow **Operation Snapshot: Day 1** to Randolph at Central Starskiff Haven. The activity has no resident module. Its schedule controls availability. The normal guide requires main mission 1030302, and the client also declares early access through content package 150017.

The guide and return route both use entrance 102010102. The first conversation (802430101) activates manual hub mission 8024307. Its final step 802430702 keeps client group 253 and map icon 2436 available. With missions disabled the server supplies this status for the map and mission queries without altering the save. The client instantiates Randolph from group 253, instance 400001.

## Entry and settlement

The client starts with `StartRaidCsReq`. The [raid adapter](../../GameServer/Game/Activity/TrackPhoto/TrackPhotoManager.Raid.cs) checks the module schedule and `UnlockSubMissionID`, builds the selected camera floor and a virtual lineup, and keeps movement away from the saved world position. Camera raids have no raid main mission. The original scene remains available for the return trip. The server checks that the live targets reproduce the stage's configured target count and maximum score before admitting a run.

| Stage | Module | Raid entrance | Maximum points |
| --- | --- | --- | --- |
| 1 | 5001701 | 40237005 | 3700 |
| 2 | 5001705 | 40237001 | 3700 |
| 3 | 5001703 | 40237003 | 4350 |
| 4 | 5001706 | 40237006 | 4250 |
| 5 | 5001704 | 40237004 | 4400 |
| 6 | 5001702 | 40237002 | 4600 |

In the 4.8.51 client, `PhotoGraphSystem.StartTrackPhoto` and `RestartTrackPhoto` send command 7554 with field 15 false and true respectively. A retry of the initial request keeps the same transaction number. A restart begins a fresh attempt on the same raid. Quitting discards the active attempt. Leaving destroys the virtual lineup and restores the original scene.

`ActivityTrackPhotoStageInstance._FinishInterval` skips repeated shots and sends each subject's server entity ID and extra-shot flag. The server checks each ID against the live raid and applies the score of the NPC template. Spectators, deleted placeholders, repeated IDs and bonus flags on ineligible subjects are rejected before the record changes. The client owns the instant of the shot, so the server cannot verify camera aim or the exact animation frame. The settlement request carries no transaction number. A consumed attempt rejects another settlement until a restart.

The response carries the current attempt's points in `score_id`. A data query returns the best score for each played stage, including zero. The [finish handlers](../../GameServer/Game/Mission/FinishType/Handler/MissionHandlerTrackPhoto.cs) advance the matching stage of missions 8024301–8024306 and the configured tier quests. The cumulative star count uses each stage's best score. The usual quest reward path handles claims.

## Verification and deployment

[TrackPhotoRegression](../../scripts/LoginSceneRegression/TrackPhotoRegression.cs) runs through the [login and scene regression](../testing/login-scene-regression.md) with the 4.8.51 cache, in-memory KCP and temporary SQLite. It checks the raid scenes, invalid submissions, settlement, restart, return, story progress and saved scores. Camera movement, the result panel and the live return transition require a matching client.

Before deployment, stop the server and back up the executable, configuration, cache and database together. Ship the configuration file and the schedule entries with the new executable. Startup creates the `PlayerTrackPhoto` table. Existing accounts start with no scores. To roll back, stop the server and restore the matching backup.
