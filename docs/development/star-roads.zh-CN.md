# 匣中银河（StarRoads）

[English](star-roads.md) | 简体中文

本文说明 5.0 新增的星图玩法「匣中银河」的服务端实现：客户端和服务端各算什么、未命名的协议、配置，以及尚未解决的问题。修改该活动或重新导出它的表之前请先阅读。

## 概览

客户端命名空间 `RPG.Client.StarRoads`，面板 `50171`，命令 10681–10775。玩家在星图上连接星球，用贸易得到的资源发展星球，并完成每个星域的阶段目标。完成一个星域会解锁下一个：1010（教学）→ 1008 → 1001 → 1007 → 1003。

星图由客户端模拟：哪些连线允许、资源流向哪里。客户端在每次操作时上传整张星图（`KECBBHAAKPE`）。服务端保存这张图，并负责其余内容：资金、天数、周收入、效果、委托、阶段、副官、故事、选举结果、星槎，以及星域的解锁。

| 内容 | 路径 |
| --- | --- |
| 进入、存档、上传的星图、变化推送 | `GameServer/Game/Activity/StarRoads/StarRoadsManager.cs` |
| 各项操作 | 同目录 `StarRoadsManager.Operations.cs` |
| 收入、项目、选举、星槎 | `StarRoadsManager.Economy.cs` |
| 委托、阶段、副官、故事、效果 | `StarRoadsManager.Quests.cs` |
| 处理器与数据包 | `GameServer/Server/Packet/Recv/StarRoads/`、`GameServer/Server/Packet/Send/StarRoads/` |
| 存档表 `PlayerStarRoads` | `Common/Database/StarRoads/PlayerStarRoadsData.cs` |
| 配置 | `Config/Custom/StarRoads.json`，模型 `Common/Data/Custom/StarRoadsConfig.cs` |

## 协议

含义从 4.8.51 客户端还原：等待应答的异步状态机说明它对应哪条请求，`WriteTo` 方法确认字段号与成员的对应关系。

| 请求 | 应答 | 含义 |
| --- | --- | --- |
| `DMCKCLKIIGP` 10688 | `GOKKFPGPKDG` 10681 | 星域地图数据 |
| `OBNPEOEALHL` 10768 | `FBIENCBGMEF` 10740 | 进入星域 |
| `ANHKPCNKIAM` 10775 | `NOCPMHPDIPL` 10683 | 离开 |
| `EKBCHDHEBPK` 10691 | `NFDDCAGEGJP` 10748 | 添加（1）或移除（2）连线 |
| `JHBFGEBAEEA` 10686 | `LNEGOJFLIHE` 10737 | 选择星球基地（1）或升级（2） |
| `EOGDFDDOMFB` 10695 | `GNPFLJDAOLC` 10713 | 在星球槽位建造（1）或拆除（2）设施 |
| `EGBMDHNPKFC` 10704 | `AEGOHPHIEIE` 10729 | 建造（1）或拆除（2）深空建构 |
| `HDBMBOCDFMP` 10702 | `CDAANAPGCGC` 10762 | 收购地图上的深空建构 |
| `GHINAINALKH` 10709 | `EEAPCMCIJNM` 10745 | 挑战区域内的年兽 |
| `GOFKLLABLBH` 10689 | `IDGHKAIDFHD` 10716 | 结束当天 |
| `HICHPBJNNGL` 10766 | `ALMJNJMNGBN` 10697 | 上传稳定后的星图 |
| `CCNIIHDHMED` 10705 | `DMCDBDEEPOA` 10731 | 各区域包含的星球 |
| `JMCDPBJAHHH` 10684 | `GDLPGNCAGDC` 10726 | 故事完成 |
| `HKLIMLPHHGN` 10752 | `POCLKBGHLOH` 10757 | 引导完成 |
| `GBAEBIHKFJO` 10754 | `NLHJOEEBFKG` 10715 | 解锁科技 |
| `OKDJDLGIJPO` 10717 | `GBKLLIGAOOP` 10734 | 小说阅读进度 |

`CEOAADIBJCN`（10722）和 `CIDJMIKFOLO`（10706）在该客户端中没有发送方，因此没有处理器。

`KJLLMHOLADK`（10696）推送变化，`GIFCIIODCMP`（10774）打开结算页。容易出错的地方：

- 星域不在 `LFIEMKOCMLI` 中，或状态为 1 时，既没有名字也没有进入按钮。状态：2 未解锁、3 未开始、4 进行中、5 已完成。
- `FDCFLAIILNG` 是最后一个**已完成**的阶段，客户端会加一。
- 时间是 `StarRoadResource` 104（日），周由客户端按七天一周换算。
- 客户端会撤回自己为槽位预测的效果，除非服务端在应答之前推送了同一效果（来源 12、星球、槽位）。
- `OCIMOABNKLM` 要求客户端上传星图。操作自带的快照可能早于该操作引起的贸易变化，因此多数操作最后都会推送它。

## 规则及其来源

- **读自客户端**：连线费用、收入的拆分与百分比、选举公式、挑战结果、星域与阶段状态。
- **取自表格**：初始资金，基地、设施和深空建构的费用，效果，委托及其完成条件，副官，故事，科技，解锁条件。
- **推测**：维护费减免向下取整；委托按 ID 归属星域（`80008xx` 属于 1008）；连接的星球中有足够数量产出所需资源时项目完成；满足需求的星球提供 1 点支持度；同时处于多艘指挥舰范围内的工匠只为其中一艘工作；结算页把 4 级星球计为满级星球。

活动奖励是普通任务（2000505–2000508、8009001–8009099）。服务端只上报进度，由玩家各领取一次。

## 配置

`StarRoad*` 各表、`StarRoadFinishway` 和 `Config/Gameplays/StarRoad/Galaxy_*.json` 属于热更资源，不在资源导出的名单里。`Config/Custom/StarRoads.json` 保存服务端需要的部分，每次启动时读取。

## 未验证与遗留

- 除星域地图能够打开以外，以上内容都未经客户端实机验证。
- 星域 1007：服务端不标记被污染的星球（`DGGFGAGCEAB`），客户端内置的模拟服务也没有标记。
- 星域 1005 和 1009 在表中没有前置条件。1009 没有阶段目标，因此无法完成，依赖它的科技保持未解锁。
