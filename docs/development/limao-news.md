# Limao News

English | [简体中文](limao-news.zh-CN.md)

The newspaper is a persistent player feature in OSBETAWin4.8.51. The server tracks the opening of the main page, office events, surveys, published posts and issues, replies, votes and messages. The client displays the newspaper and plays the office conversations.

## Entry and progression

In Dovebrook District, track the newspaper objective and interact with the news icon at the office. The client maps this to floor `20503001`, group `77`, NPC interaction `400005`, map marker `2539` and icon `397`. Its dialogue raises `G77_ShowNewsMainUI`, which the group graph handles by opening the page. The server includes the matching objective in the scene and remote-map mission snapshots. In story-disabled mode the map can still list this interaction. The separate group `254` has a dialogue script but no group instance in the supplied runtime floor. The server does not create a second NPC for it.

The first visit starts with sub-mission `105400017` of main `1054000`. A data query only reads the visit flag. `LimaoNewsSetMainPageFlagCsReq` completes the running objective, which runs its configured `SetFloorSavedValue` action for `FSV_OfficeOpen` on floor `20503001` and starts the next talk `105400006`. Reopening the page keeps the existing progress.

`LimaoNewsManager` in `GameServer/Game/Activity/LimaoNews/` evaluates the condition ids in `Config/Custom/LimaoNews.json`. Both raw and cache boots read that file. The server uses the stored mission state for the `RealFinish` conditions and the normal mission manager for ordinary finish conditions. A completed office event can advance both a mission and an achievement. The manager publishes changes after a mission or its custom values change. A nested change waits for the current office operation to finish.

The board shows surveys with a satisfied show condition and an available reporter. The start and finish conditions determine their display state. Filtering intersects type, location and state. Requesting the complete list resets the filter. Finishing a tracked survey removes its recommendation. The first eligible reporter is used for a survey with several eligible reporters, and the first listed author is used for an automatic post with several authors. Those tie breaks and the scheduling of office events outside active mission objectives are server choices that still need a client comparison.

A manual post requires its submit condition. An issue requires both its show and submit conditions. Each pays the configured reward once. The server checks that the reward supplies a positive quantity of item `267001`, that the item is known and that the stack has room. An incomplete cache therefore leaves the publication available for another attempt. The player component serializes publication requests so simultaneous submissions cannot both pay. Votes only affect published material.

## Client references

The client methods in `RPG.Client.LimaoNews` provide the field meanings below. The service request names and ids come from `Proto/StarRail.proto` and `KcpSharp/CmdIds.cs`. The obfuscated request type and command constant can have different names.

| Client operation | Request → reply | Server interpretation |
| --- | --- | --- |
| `SendLimaoNewsGetData` | 9179 → 9170 | The callback sends `BEBLBBEEIGH` to the condition service, `BIGCHMJEPKE` to the staff service and `KBMHPOBLMKH` to the message service. `HIHOBEPGLEJ` is the first-entry flag. |
| `SendLimaoNewsSetMainPageFlagCsReq` | 9200 → 9160 | Records the visit and checks the tutorial objective. |
| `SendLimaoNewsTrackSurveyCsReq` | 9157 → 9190 | `KPKJALDCMIK` selects the survey. The snapshot stores the recommendation in `JDGKFGONCJI`. |
| `RefreshLimaoNewsOfficeSurveyWithFilter` | 9181 → 9184 | `DPAJAECBCPA` carries the types, locations and states from `LimaoNewsOfficeSurveyViewModel`. |
| `SendLimaoNewsCompleteOfficeSurveyListCsReq` | 9205 → 9164 | Restores the complete visible board. |
| `SendLimaoNewsSubmitPostCsReq` | 9174 → 9187 | `RefreshSubmittedPost` reads the post, author, state, submitted flag, sort order and vote from `PBLBAAMLNLH`. |
| `SendLimaoNewsSubmitIssueCsReq` | 9194 → 9182 | `LFPABLEIKKE` is the issue id. Published interviews appear in `HDDBFAIFCGK`. |
| `SendLimaoNewsUpvotePost` and `SendLimaoNewsUpvoteInterview` | 9188 → 9180 and 9198 → 9196 | `LFGKIJMBKJG` uses a post id, `PLADCLDJGKK` an interview id. Both carry the desired vote in `KBLBFGANMPJ`. |
| `SendLimaoNewsFinishClientEventCsReq` | 9183 → 9193 | The event and decision come from the office graph. `LGGGHFDBCFN` carries the decision, event id, completion flag and progress. |
| `SendLimaoNewsFinishClientReplyCsReq` | 9192 → 9177 | `LimaoNewsPostViewModel.ReplayPost` reports the published post and its configured reply comment. |
| `SendLimaoNewsFinishClientMessageCsReq` | 9166 → 9204 | An office message is archived with its reported choices. |

`LimaoNewsDataChangeScNotify` (9178) uses the same change types as the client's `_OnLimaoNewsDataItemChange`. Survey rows are replaced as a list. Completed conditions, changed posts, office events and message archives are separate entries.

## Resources and limits

The configuration contains identifiers and conditions from the provided `LimaoNewsFinishway`, `OfficeSurvey`, `InteractEntity`, `Limao`, `OfficeEvent`, `Level`, `Post`, `Special`, `SponsorState`, `Message` and `MessageItem` tables and the `Config/Level/LINews/` graphs. The file omits dialogue and art. A cache with the earlier office-event value `370064` remains readable alongside the client value `400004`. The original first-entry objective also works when an older cache stored that exact objective as unknown.

The supplied offering type `13` specifies automatic submission, but its level-cost rows are absent from the supplied export. Until a matching table is available, the earned material stays in the inventory. Work, planning, employee checks and their final performances need the corresponding client tables. The office message handler accepts messages tied to available office graphs. It does not generate work messages. Reward balance, office timing, the survey display and UI transitions still need verification on a real client.

## Storage and verification

The generated database layer adds the `PlayerLimaoNews` table to existing databases. Before deploying, stop writes and back up the database, application, resource cache and custom configuration together. Deploy the matching `LimaoNews.json` with the application. Restore that set together for rollback.

Run the [login and scene regression](../testing/login-scene-regression.md) with a matching cache. `scripts/LoginSceneRegression/LimaoNewsRegression.cs` drives the registered handlers and reads the saved row from temporary SQLite. It checks the tutorial, survey filters, event and message progression, votes, missing reward data and repeated publications.
