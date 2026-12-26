# 匣中银河（StarRoads）

[English](star-roads.md) | 简体中文

## 玩家入口

开拓等级达到 21 级后，打开「旅情事记」，选择**匣中银河**，点击活动前往按钮。热更表 `ActivityPanelCondition` 将面板 `50171` 的引导和常规入口都指向跳转 `6433`，可直接打开星图。限时模块 `5017101` 和常驻模块 `5017102` 中至少有一个需要处于排期内。先进入**教学星域**，随后依次前往**枢纽站、启行港、露莎卡、公司直辖地**。**鸣镝舰阵**有独立的起始星图。

列车上还有另一个入口。完成主线 `1065009` 后，模块 `5016301` 的引导任务 `8050200` 指向观景车厢（楼层 `10000004`）组 `82` 的控制台。完成对话 `1805020001` 后，楼层变量 `FSV_GamingStarmapEntry` 开启组 `74` 的常驻控制台。与其交互会触发 `G74_OpenUI`。列车引导和活动按钮分别检查自己的条件。

## 概览

该玩法对应 5.0 客户端的 `RPG.Client.StarRoads` 模块。玩家连接星球，通过资源贸易发展星域。客户端模拟资源流向，通过 `KECBBHAAKPE` 上报结果。服务端维护星体标识、付费连线、建构、等级、资金、天数、收入、解锁条件与存档。

| 内容 | 路径 |
| --- | --- |
| 进入、存档、上传的星图、变化推送 | `GameServer/Game/Activity/StarRoads/StarRoadsManager.cs` |
| 连线、建造、升级、购买、挑战 | 同目录 `StarRoadsManager.Operations.cs` |
| 星图校验与区域成员 | `StarRoadsManager.Map.cs` |
| 对话分支、引导、小说 | `StarRoadsManager.Story.cs` |
| 收入、项目、选举、星槎 | `StarRoadsManager.Economy.cs` |
| 委托、阶段、副官、触发条件、效果 | `StarRoadsManager.Quests.cs`、`GameServer/Game/Mission/FinishType/Handler/MissionHandlerStarRoads.cs` |
| 处理器与存档回归 | `scripts/LoginSceneRegression/StarRoadsRegression.cs` |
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

## 进度与结算

同一玩家的星图请求依次处理，变更推送与对应应答按顺序发送。重新登录可以恢复上次游玩的星域。主动离开之后，迟到的日结包无法重新开启该星域。

- 上传星图时只同步客户端计算的贸易分配。旧快照不能删除已经付费的连线、恢复拆除的建构或提升星球等级。服务端检查星域和星体标识，忽略断开连接的贸易路径，拒绝超出产量的资源上报。
- 操作提交前先检查余额。建造时检查地图范围、星球可选发展分支、基地等级与槽位、设施条件和深空建构上限。重复购买或安装不会再次扣费。
- 露莎卡使用污染区配置的圆形范围标记受影响星球。4.8.51 客户端根据 `DGGFGAGCEAB` 是否存在判断是否需要净化，并读取 `ALNHBIOJODI` 中的初始净化来源实例编号。服务端选择首个直接相连、已归玩家所有的净化装置。此选择规则仍需实机对照。
- 鸣镝舰阵从 `Galaxy_1005.ThemeResources` 的资源 `12` 读取初始的 5 艘星槎，不计入建造数量。建造条件可以读取尚未入队的副官所关联的任务进度。副官委托效果仍须等其入队后才能结算。星槎港只能在地图指定区域内建造。
- 故事需在当前星域达到触发和解锁条件后才能结算。客户端的 `AEINAJOGHAE.IDHIHNMIKGB` 依次记录自动分支编号和玩家选项编号。服务端依此核对路径，包括只存在于分支表的根节点 `10013500`、`10071700`。选项缺失、不可达或多报时，故事保持待完成。重复上报相同结果不会再次发奖。
- 引导检查所属星域和前置条件。对话窗口实际是否打开只有客户端能观察。小说书签必须属于本章根节点可达的序列，搜索支持章节 `1002` 的循环分支。清除书签后仍保留已达成结局。
- 活动奖励使用普通任务。`FinishWay` 中的外层条件涵盖星域完成、建造、研究、收入和星球发展。对未识别这些枚举值的旧缓存，管理器会按自定义表中的任务编号补充进度。里程碑 `8009091` 至 `8009093` 统计完成的活动任务，单项和里程碑奖励均通过标准任务领奖处理器领取。

## 资源与存储

`Config/Custom/StarRoads.json` 保存已提供的 `StarRoad*` 系列表和 `Config/Gameplays/StarRoad/Galaxy_*.json` 中的玩法字段。原始资源和缓存启动均读取此文件。星图坐标和资源定义对应 OSBETAWin4.8.51。

生成的数据库代码会给 `PlayerStarRoads` 表增加 `FictionEndings` 列。引入 `StoryReports` 前的星域存档保留已读标记，新增的对话记录字典初始化为空，不推测玩家之前的选项。已有舰队余额保持原值。部署前应停止写入并一并备份数据库、程序、资源缓存和自定义配置。更新程序时带上配套配置，回滚时恢复同一套备份。

## 验证与限制

使用匹配的缓存运行[登录与场景回归](../testing/login-scene-regression.zh-CN.md)。匣中银河回归通过内存 KCP 连接驱动已注册的处理器，从临时 SQLite 读回存档，并验证旧表结构和旧 MemoryPack 布局。世界 701 回归覆盖列车控制台。画面表现和交互时序仍需客户端实机验证。

服务端按向下取整计算维护费减免，按导出数据的任务编号区间判定所属星域，依据直连且产出符合要求的星球判定项目供应。需求满足的星球提供一点支持，多艘指挥舰同时覆盖一名工匠时将其归入首艘，结算页将四级星球计为繁荣星球。这些规则仍需实机对照。

当前星域表没有为 `1005` 和 `1009` 指定前置条件。洗车星（`1009`）缺少阶段配置，无法结算通关或解锁依赖它的科技。表中的 `1006` 没有对应星域定义。小说章节 `1003` 和 `1004` 的根节点不在已提供的序列表中。服务端不会为缺失的配置生成结局或奖励。
