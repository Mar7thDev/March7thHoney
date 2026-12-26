# 任务系统

[English](mission-system.md) | 简体中文

本文说明贡献者最常接触的任务系统部分：任务管理器和两类任务处理器。为任务完成类型或完成动作新增处理器之前请先阅读。

Source: [`GameServer/Game/Mission/`](../../GameServer/Game/Mission/)

## 目录

- [MissionManager](#missionmanager)
- [FinishTypeHandler](#finishtypehandler)
- [FinishActionHandler](#finishactionhandler)
- [可回溯结局](#可回溯结局)

## MissionManager

- `MissionManager.cs`：管理玩家的任务数据。

容易忽略的规则：

- `FinishSubMissionList` 的每一项都已完成或已删除时，主任务完成。列表为自定义变量选择的每条分支各列一个收尾子任务时（2065003），其中一条完成后，未选的分支不再计入（`IsFinishGateSettled`）。
- `SubMissionFinishCnt` 只在所列子任务都不在进行时才把已删除的子任务计数。这类列表列出的是各条可选路线的最后一步，选定一条路线会删除另一条。
- 组同步先于完成动作执行。`SetFloorSavedValue` 动作写入当前楼层的存档值后会再同步一次，因为组的加载条件可以是存档值。
- `LeavePlane` 和 `LeaveFloor` 只处理出发前已经接取的目标。`MissionManager.Departure.cs` 以 `ParamInt1` 匹配离开的位面，楼层目标还需以 `ParamInt2` 匹配离开的楼层。同一位面内换楼只触发离开楼层。首次登录、例行条件扫描、同楼重进、传送失败及无效副本回退都不会触发离开事件。[场景离开回归](../../scripts/LoginSceneRegression/SceneDepartureRegression.cs)使用实际任务行验证这些情形。
- `GroupState` 在目标所属楼层内比较组号和状态。`SceneGroupStates.json` 根据 `GroupStateList` 定义允许的原状态和目标状态。整场景回包和增量组更新都会呈现生效的状态。重置组只在当前场景内保留状态，存档组按楼层和组号保存。清理副本时同步清理该次挑战的状态。电视与传送门实例见[钟表小子：美梦往事](clock-park.zh-CN.md)。

## FinishTypeHandler

类名风格：**MissionHandler<Type>**，放在 `GameServer/Game/Mission/FinishType/Handler/`。

示例：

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

类名风格：**MissionHandler<Type>**，放在 `GameServer/Game/Mission/FinishAction/Handler/`。

示例：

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

两类处理器都由 `MissionHandlerRegistryGenerator` 在编译期注册（见[源生成器](source-generators.zh-CN.md)），不需要另外登记。

## 可回溯结局

`MissionManager.Rewind.cs` 处理结局可以重玩的主任务（5.0：2065000、2065004 和 2065008）。这些主任务的子任务带有 `SubMissionType`：

| 取值 | 作用 |
| --- | --- |
| `Rewind_Checkpoint` | 做出选择的对话。完成时、接取后继子任务之前保存状态 |
| `Rewind_Bridge` | 检查点与结局之间的步骤，以及打开结局页面的步骤 |
| `Rewind_Ending` | 一条分支的最后一步 |

- `RewindSubMissionRestoreCheckpointCsReq` 把主任务恢复到检查点：回溯子任务的阶段、自定义变量、其完成动作写入的楼层存档值，以及其所在组的存档状态（组属性、物件状态、已击败的怪物）。官方服务端具体恢复哪些内容在客户端里看不到，这个范围是推定的。
- `RewindSubMissionSettleEndingCsReq` 确定结局：完成列有该结局的 `MainMissionSettleRewindEnding` 子任务，关闭仍在进行的回溯子任务，此后不能再回溯。
- 主任务完成时，未选结局的子任务保持未完成（`IsUnchosenEndingSub`）；完成条件为每个结局各列一个收尾子任务时，只等待所选结局的那一个。
- 客户端按主任务保存曾完成的回溯子任务和已确定的结局（`NFCOPPNAMEM`）。这些数据随任务数据、自定义变量响应和 `MissionSync` 下发，缺少时客户端不会打开结局页面。
- 进度保存在 `MissionData.MainMissionRewinds`，主任务被移除或重新接取时清除。

## 客户端对话与活动入口

客户端组图谱可以通过 `ClientFinishMission` 完成 `SubMissionMultiFinish` 目标。即使 `ParamStr1` 为空，对话键 `Mission_<id>` 也能关联进行中的目标。在楼层 `10551001` 的组 `49` 中，NPC 和机关均会上报 `105450212`。请求携带子任务编号时，编号必须与上报的键一致。随包的自定义值只会写入匹配的进行中目标所属主任务。[自定义值回归](../../scripts/CustomValueRegression/Program.cs) 会通过真实处理器验证这条路径。

`MissionManager.ActivityEntrances.cs` 按组的楼层变量条件、活动模块排期和引导子任务的完成动作，统一计算场景与跨楼层地图中的活动开关。明确保存的 0 保持关闭。开启剧情时，同一楼层的其他内容包不会提前开启这些引导入口。关闭剧情时，首次到访前即可在地图查到排期内的入口。推导的默认值不会写回存档。

**《钟表小子：美梦往事》**在 4.8.51 使用面板 `50012` 和常驻模块 `5001202`。开拓等级达到 21 级并完成主任务 `1033101` 后，追踪「停转的时钟」，前往克劳克影视乐园寻找皮斯。引导使用组 `197`，首次对话开启组 `196` 的 NPC，下一段对话开启组 `303` 的地图锚点。常驻跳转 `28001` 指向入口 `2032101` 的地图标记 `2401`「《美梦往事》拍摄地点」。剪辑、特殊任务和拍摄挑战见[钟表小子：美梦往事](clock-park.zh-CN.md)。
