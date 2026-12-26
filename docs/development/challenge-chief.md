# Ember Hunt (ChallengeChief)

English | [简体中文](challenge-chief.zh-CN.md)

## Where to play

Open the phone's **Data Bank → Boss Handbook → Ember Hunt** and choose a boss. The handbook and the fights have separate gates. Completing main mission `1000505` opens the Data Bank (function 43, destination and unlock `4300`). Fights require Equilibrium Level 5 (unlock `1206`). The 4.8.51 client reads these IDs from `ChallengeChief_Book_OpenCondition_UnlockID` and `ChallengeChief_OpenCondition_UnlockID` in `ConstValueClient`. This permanent mode has no separate Travel Log panel in the supplied activity tables.

Select up to four avatars, optionally including one published support character from a friend. Confirm the team to enter combat. Replaying a boss can improve the recorded time and earn missing stars. Leave the result screen to close the encounter.

## Encounters and star rewards

`Config/Custom/ChallengeChief.json` supplies the 4.8.51 challenge rows omitted by the cache. The group IDs used for discovery come from the monster templates. The stage comes from the event and the player's world level. The group is discovered on the first win.

| Boss | Event | Monster group | Targets | Reward packages in target order |
| --- | --- | --- | --- | --- |
| 601 | 106001 | 6013010 | 6006011, 6006012, 6006013 | 102501, 102502, 102503 |
| 602 | 106002 | 5024020 | 6006021, 6006022, 6006023 | 102501, 102502, 102503 |

- The first target is defeating the boss. A loss or retreat earns no star.
- The second is the boss-specific mechanic, twice. Only the configured target ID in the challenge target list (key 5) is counted. A duplicate or a target from an unrelated quest list cannot improve the result.
- The third is winning in at most three rounds. Both 4.8.51 rows have a numeric `GreaterEqual` comparator but describe an upper bound on rounds. The server checks the battle's actual round count for these IDs. A missing round count earns no speed star.
- Each target's first reward is 20 Stellar Jade in the supplied `RewardData`. Each clear merges the targets already earned and keeps the fastest team's action value. The receipt, inventory and balances commit together. An unavailable reward package leaves the affected batch unpaid. A later win retries it, even with a slower team.

## Protocol and storage

The registered requests are `11019` (query), `11009` (start) and `11020` (leave). The start acknowledgement `11006` precedes `SceneEnterStageScRsp`. Settlement notify `11018` precedes `PVEBattleResultScRsp`. A second start during battle is rejected. A nonzero result stage or battle ID must match the current encounter. A quit clears the transient encounter ID. The server saves only the challenge history and discovered groups in `PlayerChallengeChief`.

The first permanent badge is `230903` at six distinct stars. Later thresholds of 18, 36 and 48 map to `230904`–`230906` and exceed the current boss pool. The login query `7175` → `7180` and notify `7173` each carry the full set of earned challenge badges. The client replaces its owned list on either message. Its `BadgeModule._IsPermanent` treats `4294967295` as permanent. The same snapshot includes earned [Our Wondrous Journey](challenge-horiz.md) badges.

## Verification and rollback

Run [LoginSceneRegression](../testing/login-scene-regression.md) with the 4.8.51 cache. `ChallengeChiefRegression.cs` uses the registered handlers and in-memory KCP to check the eligibility gate, entry and settlement packets, friendship and support publication, stale and duplicate requests, failure and retry of a payout, the badge query and a temporary SQLite reload. It supplies combat results. Menu labels, combat mechanics and the display of rewards still need a matching client.

The existing challenge table and reward records are sufficient. Stop the server and back up its database, configuration and executable before deployment. Restore them together to roll back. Restoring the database also rewinds later challenge results and inventory changes.
