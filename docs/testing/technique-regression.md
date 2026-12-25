# Technique regression

English | [简体中文](technique-regression.zh-CN.md)

`scripts/TechniqueRegression` is a resource-free regression for overworld technique tasks that change the team's state. It seeds avatars and the current lineup directly, drives the task through `AbilityLevelTask.TriggerTask` (the name-based dispatch a MazeSkill cast uses) and captures the outbound packets from an in-memory KCP conversation; no resource cache, network or client is used.

Run it from the repository root:

```sh
dotnet run --project scripts/TechniqueRegression/TechniqueRegression.csproj -c Release
```

Expect `Technique regression checks: 12, failures: 0`. The suite is part of `scripts/verify-security.py`, so CI runs it with the other resource-free regressions.

## Covered behaviour

- `AdventureModifyTeamPlayerHP` (the Destruction Trailblazer's technique, skills 800107/800207) heals every living ally in the current lineup by 15% of max HP.
- HP is capped at full HP, and a downed ally is not revived.
- The healed lineup is sent once with `SyncLineupNotify`, carrying the new HP.
- A team with nothing to heal is left unchanged and gets no lineup sync.
- A technique buff that freezes enemies is not backfilled onto the caster, including when the modifier definition is missing from the resources; other technique buffs still are.

## Not covered

- Evaluation of the dynamic heal ratio from the skill parameters; the server uses the fixed 15% of the skill.
- The full `SceneCastSkillCsReq` path, ability file loading and MP cost.
- Client rendering of the healed HP.
