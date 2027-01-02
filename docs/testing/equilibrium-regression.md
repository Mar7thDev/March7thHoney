# Equilibrium regression

English | [????](equilibrium-regression.zh-CN.md)

`scripts/EquilibriumRegression` is a resource-free regression for the 4.8 Equilibrium Trial world-level upgrade. It writes synthetic `WorldLevelConfig.json` and `RaidConfig.json` rows into a temporary raw-resource tree, calls the real `EquilibriumTrialTables.Load()` and `RaidManager.FinishRaid()`, and checks World Level updates against a temporary SQLite database. No resource cache, network or client is used.

Run it from the repository root:

```sh
dotnet run --project scripts/EquilibriumRegression/EquilibriumRegression.csproj -c Release
```

Expect `Equilibrium regression checks: 18, failures: 0`. The suite is part of `scripts/verify-security.py`.

## The behaviour under test

- `RaidConfig.Type`, `RaidConfig.MainMissionIDBefore` and `WorldLevelConfig.LevelUpMission` are read from the raw excel tables after either boot path instead of being appended to the MemoryPack cache rows. A trial's `MainMissionIDBefore` is the level-up mission of the Equilibrium Level it unlocks (`level + 1`).
- Clearing an Equilibrium Trial raid in `RaidManager.FinishRaid()` raises `PlayerData.WorldLevel` to that target when it is higher, marks the player dirty and sends a `PlayerSyncScNotify` with the updated `PlayerBasicInfo`. It never lowers an already higher World Level (for example one set by `AutoUpgradeWorldLevel`). `AutoUpgradeWorldLevel` does not gate the trial.

Log evidence from a plain 4.8 server (2027-01-02) shows that `AutoUpgradeWorldLevel` (on by default) already sets World Level 1 from `PlayerInstance.OnAddExp()` -> `OnLevelChange()` once Trailblaze Level reaches 20, even on an EXP gain that does not raise the level; the `PlayerSyncScNotify` at 03:50:18 carried `worldLevel: 1` while level was still 20. The trial clear at 03:45:47 emitted no World Level change. The server-side fix therefore makes the trial itself grant its Equilibrium Level when `AutoUpgradeWorldLevel` is off or no level-gated EXP has arrived yet, and never lowers a level already granted by auto-upgrade. The logs do not prove that the original "Equilibrium 1" symptom was a missing World Level rather than a client-side display issue; mission 4020108 did finish and `RaidInfoNotify` reported `RAID_STATUS_FINISH`.

## Covered behaviour

- All six 4.8 Equilibrium Trial mappings, including raid IDs that are not in Equilibrium Level order (41002 -> 4, 41004 -> 2), plus non-trial raids and non-zero hard levels.
- Trial clear with `AutoUpgradeWorldLevel` on and off, DB persistence, repeated clear, already-higher World Level, and a non-trial raid.
- Fallback when the raw tables are absent (a cache-only deployment): no target is known and trial clears keep the previous behaviour.

## Not covered

- The official packet burst around Equilibrium Level increase (toast/dialog notify ordering) and real-client UI updates.
- MySQL (the suite runs on SQLite).
