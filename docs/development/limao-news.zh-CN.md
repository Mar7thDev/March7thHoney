# 狸猫新闻（Limao News）

[English](limao-news.md) | 简体中文

OSBETAWin4.8.51 的新闻玩法会保留玩家进度。服务端记录主页首访、办公室事件、调查、已发布的稿件和专刊、回复、点赞与消息。客户端负责显示报刊和播放办公室对话。

## 入口与进度

在鸽川区追踪新闻目标，走到办公室的新闻图标处交互。客户端将这里标为楼层 `20503001`、组 `77`、交互点 `400005`、地图标记 `2539` 和图标 `397`。对话触发 `G77_ShowNewsMainUI`，组图谱收到事件后打开主页。服务端在场景和跨楼层地图快照中都提供对应目标。关闭剧情时地图仍可列出该交互点。另一组 `254` 有对话脚本，但当前运行时楼层中没有该组实例，服务端不会为此额外生成 NPC。

主任务 `1054000` 的子任务 `105400017` 要求首次进入新闻主页。查询数据只读取访问标记。收到 `LimaoNewsSetMainPageFlagCsReq` 后，服务端完成进行中的目标，执行配置的 `SetFloorSavedValue` 动作，在楼层 `20503001` 写入 `FSV_OfficeOpen`，然后接取下一段对话 `105400006`。重复打开页面会保留已有进度。

`GameServer/Game/Activity/LimaoNews/` 下的 `LimaoNewsManager` 负责判断 `Config/Custom/LimaoNews.json` 中的条件。使用原始资源或缓存启动时都会读取该文件。`RealFinish` 条件检查实际存档，普通完成条件使用任务管理器返回的状态。完成办公室事件可以同时推进剧情和成就。任务完成或任务自定义值变化后，管理器推送最新进度。办公室操作触发的嵌套任务更新会等当前操作结束后再刷新。

调查板只显示满足展示条件且有可用记者的调查。开始条件和完成条件决定显示状态。筛选按类型、地点和状态取交集。请求完整列表会清除筛选。追踪的调查完成后会取消推荐。多个记者可用时选择首位，自动投稿有多个作者时选择首位。上述排序方式和进行中任务之外的办公室事件排期属于服务端选择，仍需对照实机确认。

手动投稿需要满足发布条件。专刊同时检查展示和发布条件。每项发布奖励只结算一次。服务端校验奖励是否提供正数的 `267001`、物品配置是否存在、堆叠是否有足够空间。缓存不完整时保留后续重试机会。玩家组件串行处理发布请求，避免并发重复发奖。玩家只能为已经发布的内容点赞。

## 客户端依据

下表的字段含义来自 `RPG.Client.LimaoNews` 中的客户端方法。请求名称和编号来自 `Proto/StarRail.proto` 与 `KcpSharp/CmdIds.cs`。混淆请求类型与命令常量的名字可能不同。

| 客户端操作 | 请求 → 响应 | 服务端处理 |
| --- | --- | --- |
| `SendLimaoNewsGetData` | 9179 → 9170 | 回调把 `BEBLBBEEIGH` 交给条件服务、`BIGCHMJEPKE` 交给员工服务、`KBMHPOBLMKH` 交给消息服务。`HIHOBEPGLEJ` 是主页首访标记。 |
| `SendLimaoNewsSetMainPageFlagCsReq` | 9200 → 9160 | 记录访问并检查引导目标。 |
| `SendLimaoNewsTrackSurveyCsReq` | 9157 → 9190 | `KPKJALDCMIK` 指定调查。完整快照的 `JDGKFGONCJI` 保存推荐项。 |
| `RefreshLimaoNewsOfficeSurveyWithFilter` | 9181 → 9184 | `DPAJAECBCPA` 传入 `LimaoNewsOfficeSurveyViewModel` 中选中的类型、地点和状态。 |
| `SendLimaoNewsCompleteOfficeSurveyListCsReq` | 9205 → 9164 | 恢复全部可见调查。 |
| `SendLimaoNewsSubmitPostCsReq` | 9174 → 9187 | `RefreshSubmittedPost` 从 `PBLBAAMLNLH` 读取帖子、作者、状态、已发布标记、顺序和点赞状态。 |
| `SendLimaoNewsSubmitIssueCsReq` | 9194 → 9182 | `LFPABLEIKKE` 为专刊编号，已发布采访通过 `HDDBFAIFCGK` 下发。 |
| `SendLimaoNewsUpvotePost` 和 `SendLimaoNewsUpvoteInterview` | 9188 → 9180 和 9198 → 9196 | `LFGKIJMBKJG` 携带帖子编号，`PLADCLDJGKK` 携带采访编号。两者用 `KBLBFGANMPJ` 指定点赞状态。 |
| `SendLimaoNewsFinishClientEventCsReq` | 9183 → 9193 | 事件及选择来自办公室图谱。`LGGGHFDBCFN` 携带选择值、事件编号、完成标记和进度。 |
| `SendLimaoNewsFinishClientReplyCsReq` | 9192 → 9177 | `LimaoNewsPostViewModel.ReplayPost` 上报已发布的帖子和为其配置的回复评论。 |
| `SendLimaoNewsFinishClientMessageCsReq` | 9166 → 9204 | 将办公室消息与已上报的选择一起归档。 |

`LimaoNewsDataChangeScNotify`（9178）与客户端 `_OnLimaoNewsDataItemChange` 使用相同的变更类型。调查按整份列表替换。已满足的条件、变更的帖子、办公室事件和消息归档分别下发。

## 资源与限制

配置只保留已提供的 `LimaoNewsFinishway`、`OfficeSurvey`、`InteractEntity`、`Limao`、`OfficeEvent`、`Level`、`Post`、`Special`、`SponsorState`、`Message`、`MessageItem` 表及 `Config/Level/LINews/` 图谱中的编号和条件，不包含对话或美术资源。早期缓存中办公室事件的枚举值 `370064` 与客户端的 `400004` 均可读取。旧缓存将首访目标识别成未知类型时，服务端也能处理该特定目标。

已提供的供奉类型 `13` 配置为自动提交，当前导出中缺少相应的等级消耗表。匹配的表可用前，获得的材料会留在背包。工作、计划、雇员考核和结尾演出仍需要相应的客户端表。现有消息处理器只接受可用办公室图谱关联的消息，不生成工作消息。奖励余额、事件时机、调查界面和页面切换仍需实机验证。

## 存储与验证

生成的数据库代码会为已有数据库新增 `PlayerLimaoNews` 表。部署前应停止写入，一起备份数据库、程序、资源缓存与自定义配置。部署程序时带上匹配的 `LimaoNews.json`，回滚时一并恢复整套备份。

使用匹配的缓存运行[登录与场景回归](../testing/login-scene-regression.zh-CN.md)。`scripts/LoginSceneRegression/LimaoNewsRegression.cs` 驱动已注册的处理器，并从临时 SQLite 读回存档，检查首访、筛选、事件与消息推进、点赞、缺失奖励数据和重复发布。
