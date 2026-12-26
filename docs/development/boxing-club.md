# Boulder Town Fight Club

English | [简体中文](boxing-club.zh-CN.md)

## Player route

Reach Trailblaze Level 21 and complete **Not Good With Farewells** (`1011001`). Open **Travel Log → Conventional Memoir** and look for **Boulder Town Super League** or **Boulder Town Martial Exhibition**. The resident panel also describes the original league as the **Point Ranking Tournament**.

1. Respond to the Fight Club message and follow **Ring and Stage I** and **Ring and Stage II**. The latter includes a fight outside the club and an item hand-in in Boulder Town. Finish the bouts and conversations in **Gladiator**. The mission IDs are `2010701`, `2010708` and `2010720`.
2. Go to **Jarilo-VI → Boulder Town → Fight Club**. Speak to **Dr. Dig** near the ring. The club entrance is `1010204`, floor `10102004`. The client renders the doctor from group 24, NPC `11102`, once the server reports the Gladiator clear.
3. For the exhibition, also finish **Silent Galaxy** (`1011503`). Respond to the invitation in message group `13011` and follow **Martialist Fighters** (`8015202`) back to the club.
4. After clearing the last school, talk to Dr. Dig for the **Fragmented Record of Belobog Ancient Martial Arts** (`140363`). Inspect the punching bag at the side of the ring. The combination leads to a separate story battle. A defeat leaves it available for another attempt. Win and finish the follow-up dialogue.

<details>
<summary>Punching bag solution</summary>

Choose **Two uppercuts**, **Two hooks**, then **Left hook, then right** twice. The two dialogue branches distinguish a failed combination (`801520103`) from the successful one (`801520102`). The group 27 graph triggers event `412000` at the current world level. Its victory satisfies `801520104`, then talk `801520105` closes the story.

</details>

## Competition rules

| Mode | Start | Between bouts | Rewards |
| --- | --- | --- | --- |
| League, divisions 1–5 | Draw opponents with an owned team. This locks the roster. | Each previous opponent adds its configured buff to later bouts. | The first clear of each division grants its own package in `139011–139015`. |
| Exhibition, schools 6–12 | Choose the school's core technique, then select owned characters or its own trial pair. | The roster locks at battle start. After each win, choose an enhancement for the next opponent. | The school's first-pass package `100` is empty. Claim permanent quest rewards for clears and cycle records. |

Each line of challenges unlocks in order. A league run has four opponents and an exhibition has three. The 4.8.51 `BoxingClubStageGroup` rows have only one positive-weight group per league division. The client animates the draw. For each exhibition, `StageBuffAndGroupMap` identifies its only core technique and group. The server validates each choice against that opponent's `BuffOptionalList`.

Every opponent uses the corresponding `PlaneEvent` and `StageConfig` for the player's world level. A fresh fight starts at full HP and half energy and costs at least one cycle. The activity leaves the normal party and its equipment alone. Quitting a fight preserves the opponent. A defeat or giving up clears the run. Replays can improve the best cycle total without paying the first-clear package again.

The permanent exhibition quests are `6000398` for all schools and `6000412–6000414` for clearing six schools within seven cycles, five within six, and four within five. Some underlying quests share a finish condition with the expired challenge tasks. Only the permanent objectives are credited while timed modules `5000001` and `4000308` are closed. The old league trial characters also require `5000001`. Exhibition trials belong to the resident module `4000301`.

## Protocol and storage

| Action | Request → response |
| --- | --- |
| Query both competitions | `4208 → 4201` |
| Match a league roster | `4216 → 4288` |
| Choose a core, set a team, choose an enhancement | `4212 → 4274`, `4235 → 4237`, `4254 → 4275` |
| Start a fight or give up | `4260 → 4204`, `4246 → 4295` |

The challenge snapshot `CIEEKOEECHB` carries the group in field 1, best cycles in 3, first-clear status in 4, current cycles in 6, core technique in 7, typed team in 8, optional techniques in 11 and zero-based opponent index in 12. The server sends `4242` on intermediate victories and `4203` for the settlement. The existing battle manager validates the active battle and stage before dispatching results. A failed first-clear grant leaves the last opponent available. The league reward and its receipt are saved atomically.

The new `PlayerBoxingClub` table stores the account’s challenge records, unfinished rosters and technique choices. Accounts without the table start with empty records. Startup creates the table automatically. Before upgrading, stop the server and back up its program, activity configuration and database. Restore all three from one backup to roll back. Retaining the rewards while deleting the records can reopen first-clear claims.

## Verification

Run [LoginSceneRegression](../testing/login-scene-regression.md) with the matching 4.8.51 cache and resources. `BoxingClubRegression.cs` drives the scene and battle requests through the registered handlers, checks the outgoing packets and inspects temporary SQLite saves.

```sh
dotnet run --project scripts/LoginSceneRegression/LoginSceneRegression.csproj -c Release -- --resource-version 4.8.51 --resource-cache artifacts/resources-4.8.51/Resource.4.8.51.story.bin --resources artifacts/resources-4.8.51/Resources
```

The regression uses server-side inputs for dialogue selections and battle outcomes. Confirm the phone invitation, NPC and punching bag interactions, draw and technique screens, and actual buff behavior in the matching client.
