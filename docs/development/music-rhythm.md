# Music Rhythm

English | [简体中文](music-rhythm.zh-CN.md)

## Finding the activity

At Trailblaze Level 21, select **Sound Hunt Ninjutsu Inscription** in Conventional Memoir and follow the prologue to Penacony Paperfold University College. Resident module 5002202 uses content package 130013 and entrance 1030601. Normal access requires main missions 1034210 and 2001001 and content package 200004. The client also declares early access. The story moves from the prologue NPC in group 363 to the hub in group 358. Select the first challenge, **March of Sweet Dreams**, and follow the map to the bird in group 19. Its introduction dialogue enables the challenge NPC.

| Destination | Map entry | Group | Map icon | Introduction |
| --- | --- | --- | --- | --- |
| Paperfold University | 1030611 | 19 | 2443 | 1802611001 |
| Master Control Zone | 1030614 | 159 | 2444 | 1802611101 |
| Administrative District | 1030616 | 254 | 2445 | 1802611201 |
| Paperfold University | 1030612 | 206 | 2446 | 1802611301 |
| Seclusion Zone | 1030615 | 191 | 2447 | 1802611401 |
| Outlying Snow Plains | 1030617 | 102 | 2448 | 1802611501 |
| Paperfold University | 1030613 | 208 | 2457 | 1802611601 |
| Golden Hour | 1030618 | 584 | 2458 | 1802611701 |
| Golden Hour | 1030619 | 585 | 2459 | 1802611801 |

## Server rules

The [component](../../GameServer/Game/Activity/MusicRhythm/MusicRhythmManager.cs) opens every level, difficulty, track, editor entry and effect to every account. It checks neither the story nor the previous difficulty, and the data reply marks every level as cleared with three stars and a full combo. The player's own results are stored separately and only decide rewards and objectives. The client reports points, stars and full combo. The server recomputes stars from [the level thresholds](../../Config/Custom/MusicRhythm.json), rejects inconsistent reports and pays the newly reached reward tiers once. A new valid selection replaces an abandoned attempt. The finish request has no transaction ID, level ID or per-input data, so the server cannot independently verify play or associate a delayed result with an earlier attempt.

Normal and hard challenges contribute to cumulative stars and the commemorative badges. The [finish handlers](../../GameServer/Game/Mission/FinishType/Handler/MissionHandlerMusicRhythm.cs) cover the story level and editor steps, track and star totals and difficulty achievements. Settings store player selections only.

## Client fields

The OSBETAWin4.8.51 data handler and editor send path establish the following uses. Protocol names and tags are preserved.

| Message | Field | Client use |
| --- | --- | --- |
| MusicRhythmDataScRsp | 1 | Advanced difficulty available |
| MusicRhythmDataScRsp | 2, 4, 8 | Unlocked editor entries, entries with effects enabled, unlocked tracks |
| MusicRhythmGroup | 5, 7 | Player track masks and selected effect IDs |
| MusicRhythmGroup | 12, 13 | Preset ID and editor entry ID |
| MusicRhythmLevel | 9 | Highest star count |
| MusicRhythmSaveSongConfigDataScRsp | 9 | Selected entry read by the editor |

## Verification and deployment

[MusicRhythmRegression](../../scripts/LoginSceneRegression/MusicRhythmRegression.cs) runs through the [login and scene regression](../testing/login-scene-regression.md) with a 4.8.51 cache. It exercises cross-floor markers, NPC visibility, open access, scoring, repeated attempts, rewards, achievements, saved settings and SQLite reload. Input, UI and presentation require a real client.

Before deployment, stop the server and back up the executable, configuration, cache and database together. Deploy the new configuration and activity schedule with the program. Startup creates `PlayerMusicRhythm`. A legacy level selection cannot authorize a settlement. Old accounts begin with no earned stars. To roll back, restore the matching backup with the server stopped.
