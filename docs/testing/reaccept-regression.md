# Mission re-accept regression

English | [简体中文](reaccept-regression.zh-CN.md)

`scripts/ReacceptRegression` is a resource-free regression for `ReAcceptMainMission` and for `DeleteSubMission` (the `delSubMission` finish action). It seeds synthetic missions through the production `GameData` path and verifies the resulting mission state and progress; no resource cache, network or client is used.

Run it from the repository root:

```sh
dotnet run --project scripts/ReacceptRegression/ReacceptRegression.csproj -c Release
```

Expect exit code 0 and no failures. The suite is included in `scripts/verify-security.py`.

## Covered behaviour

- Re-accept restores the main and its submissions to `Accept`.
- Re-accept clears the restarted submission's progress counter.
- Progress belonging to another mission is left untouched.
- Deleting a finished submission leaves it finished, deleting a running one cancels it, and deleting one that was never accepted does nothing.
- A cancelled submission listed in the finish gate does not keep its main mission from finishing.

- Perform messages can finish out of order. Duplicate and unrelated reports do not count. Timed waits and next-day sequels advance across year boundaries. Multiple ending gates honor the configured threshold.

## Not covered

- Client rendering of a restarted mission.
- Real 4.7/4.8 mission graphs.
- Concurrent re-accept requests from two connections of the same account.
