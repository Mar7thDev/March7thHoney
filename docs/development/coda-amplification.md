# Coda Amplification

English | [简体中文](coda-amplification.zh-CN.md)

## Player entry

After completing main mission `1000510`, open **Travel Log → Coda Amplification**. The OSBETAWin4.8.51 hot-update tables identify panel `50170`, module `5017001` and the client widget `QuestRoleStrengthenRecommendPanel`. The panel describes the season's enhanced characters. For an owned character, open **Character Details → Character Enhancement** to switch the enhancement on or off.

| Character | Avatar ID | Enhancement ID | Trial stage referenced by the panel |
| --- | --- | --- | --- |
| Luocha | 1203 | 1 | 312039 |
| Lingsha | 1222 | 1 | 312229 |
| Boothill | 1315 | 1 | 313152 |
| Rappa | 1317 | 1 | 313172 |

The table follows `AvatarEnhancedSeason` season 4 and `AvatarEnhancedHintConfig`. The exported `StageConfig` and `PlaneEvent` describe these battles, but the supplied `AvatarDemoConfig` lacks their matching trial rows. The server cannot determine the trial party, entry and reward package from the battle ID. The trial button can therefore return an unavailable-stage error. No substitute party, clear or reward is created. An updated export must contain the exact demo rows and their dependencies before trial completion can be verified.

## Switching forms

New grants of these four characters start in the enhanced form when both complete trace trees exist. The server keeps every saved choice. Historical saves cannot distinguish a deliberate choice of 0 from the former default, so existing characters can be switched on manually. There is no login migration.

The request `SetAvatarEnhancedIdCsReq` (333) names an owned path and the desired enhancement. An unsupported mode, missing path or incompatible trace table leaves the original selection in place. A valid switch returns `SetAvatarEnhancedIdScRsp` (329) with the selected path and mode, followed by an avatar sync. Repeating the same selection preserves the build.

The two forms use different trace point IDs. The server matches the slots from `AvatarSkillTreeConfig.AnchorType`, carries over learned minor traces and the higher learned level of each corresponding slot, and caps it at the destination's maximum. Battle data uses the actual point IDs of the active branch. The character's rank, level, equipment and path do not change.

## Verification

Run [LoginSceneRegression](../testing/login-scene-regression.md) with the matching 4.8.51 cache. `AvatarEnhancementRegression.cs` checks the event schedule and gate, new grants, explicit off selection, invalid and repeated requests, response and sync payloads, battle traces and the temporary SQLite save. A cache without the enhancement trees skips the fixture. The client UI, trial availability and battle presentation require a matching client.
