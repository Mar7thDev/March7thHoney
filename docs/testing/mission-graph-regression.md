# Mission graph regression

English | [简体中文](mission-graph-regression.zh-CN.md)

`scripts/MissionGraphRegression` is a resource-free regression for server-side level graph tasks. It builds synthetic graph objects, a scene and a prop directly, so it needs no `Config/Resource.bin`, network service or client.

Run it from the repository root:

```sh
dotnet run --project scripts/MissionGraphRegression/MissionGraphRegression.csproj -c Release
```

Expect `Mission graph regression checks: <n>, failures: 0`. The suite is part of `scripts/verify-security.py`, so CI runs it with the other resource-free regressions.

## Covered behaviour

- `PropStateExecute` awaits its target evaluator and applies the requested state to the resolved prop.
- An evaluator that resolves no prop leaves the state unchanged.
- A button callback dispatched at acceptance cannot change the prop early. The suite pauses a selected predicate branch inside the callback, checks that the sequence waits and verifies that the client-only restriction survives the pause. The graph's own next task can change the prop again.

## Not covered

- Client rendering of prop state changes.
- The remaining level graph tasks and target evaluators.
- Real mission graphs, which need a resource cache and are outside this resource-free suite.
