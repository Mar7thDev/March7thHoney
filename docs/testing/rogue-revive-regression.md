# Rogue revive regression

English | [????](rogue-revive-regression.zh-CN.md)

`scripts/RogueReviveRegression` is a resource-free regression for the Simulated Universe Reviver console (prop `1002`): the downed-character list on the revive page and the `ReviveRogueAvatarCsReq` (1822) / `ReviveRogueAvatarScRsp` (1853) exchange. It uses an in-memory KCP capture and a temporary SQLite database; no resource cache, network or client is used.

Run it from the repository root:

```sh
dotnet run --project scripts/RogueReviveRegression/RogueReviveRegression.csproj -c Release
```

Expect `Rogue revive regression checks: 5, failures: 0`. The suite is part of `scripts/verify-security.py`.

## The behaviour under test

- `GetLineupAvatarDataScRsp` reports the active rogue extra lineup's separate HP, so the client Reviver page can list downed run avatars while their overworld HP remains full.
- Reviving requires a `Doing` run, the Reviver prop entity, a downed avatar in the active extra lineup and 80 Cosmic Fragments per downed avatar; it deducts the cost, restores full run HP and sends the coin and lineup syncs.
- With missions enabled, the console and revive need Ability Tree talent 7 (`Reviver`); with missions disabled the sandbox keeps it available.

## Not covered

- Real-client revive page rendering and the `SyncRogueReviveInfoScNotify` ordering around Curio cost modifiers (not present in this 4.8 branch).
- MySQL (the suite runs on SQLite).
