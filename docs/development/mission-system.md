# Mission System

English | [简体中文](mission-system.zh-CN.md)

This document describes the parts of the mission system a contributor touches most: the mission manager and the two kinds of mission handlers. Read it before adding a handler for a mission finish type or finish action.

Source: [`GameServer/Game/Mission/`](../../GameServer/Game/Mission/)

## Contents

- [MissionManager](#missionmanager)
- [FinishTypeHandler](#finishtypehandler)
- [FinishActionHandler](#finishactionhandler)
- [Replayable endings](#replayable-endings)

## MissionManager

- `MissionManager.cs`: manages the player's mission data.

Rules that are easy to miss:

- A main finishes when every entry of `FinishSubMissionList` is finished or deleted. When the list names one closing sub-mission per branch of a custom-value choice (2065003), the branch that was not chosen no longer counts once the other one is finished (`IsFinishGateSettled`).
- `SubMissionFinishCnt` counts deleted sub-missions only while none of the listed ones is running. Such a list names the last step of each alternative route, and choosing a route deletes the other one.
- Groups are synced before the finish actions run. When a `SetFloorSavedValue` action wrote a value of the current floor, they are synced once more afterwards, because a group can load on a saved value.

## FinishTypeHandler

Class name style: **MissionHandler<Type>**, in `GameServer/Game/Mission/FinishType/Handler/`.

Example:

```csharp
[MissionFinishType(MissionFinishTypeEnum.<Type>)]
public class MissionHandler<Type> : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // your code
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // your code
    }
}
```

## FinishActionHandler

Class name style: **MissionHandler<Type>**, in `GameServer/Game/Mission/FinishAction/Handler/`.

Example:

```csharp
[MissionFinishAction(FinishActionTypeEnum.<Type>)]
public class MissionHandler<Type> : MissionFinishActionHandler
{
    public override async ValueTask OnHandle(List<int> @params, List<string> paramString, PlayerInstance player)
    {
        // your code
    }
}
```

Both kinds of handlers are registered at compile time by `MissionHandlerRegistryGenerator` (see [Source Generators](source-generators.md)); no separate registration is needed.

## Replayable endings

`MissionManager.Rewind.cs` handles main missions whose endings can be replayed (5.0: 2065000, 2065004 and 2065008). Their sub-missions carry a `SubMissionType`:

| Value | Role |
| --- | --- |
| `Rewind_Checkpoint` | The talk with the choice. Its state is stored when it finishes, before its successors are accepted |
| `Rewind_Bridge` | A step between a checkpoint and an ending, and the step that opens the ending page |
| `Rewind_Ending` | The last step of a branch |

- `RewindSubMissionRestoreCheckpointCsReq` puts the main back to the checkpoint: the phases of the rewind sub-missions, the custom values, the floor saved values written by their finish actions, and the saved state of their groups (group properties, prop states, defeated monsters). The official server's exact choice is not visible in the client; this set is an assumption.
- `RewindSubMissionSettleEndingCsReq` fixes the ending. It finishes the `MainMissionSettleRewindEnding` sub-mission that lists this ending, closes the rewind sub-missions still running, and rules out any further rewind.
- Sub-missions of the endings that were not chosen stay unfinished when the main finishes (`IsUnchosenEndingSub`), and a finish gate that lists one closing sub-mission per ending only waits for the chosen one.
- The client keeps the ever-finished rewind sub-missions and the settled ending per main (`NFCOPPNAMEM`). It receives them with the mission data, the custom-value responses and `MissionSync`, and does not open the ending page without them.
- The progress is stored in `MissionData.MainMissionRewinds` and dropped when the main is removed or re-accepted.
