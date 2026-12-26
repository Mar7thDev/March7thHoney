# 轨道摄影活动（Track Photo）

[English](track-photo.md) | 简体中文

活动面板 50017 通过临时副本进入拍摄场景。[玩家组件](../../GameServer/Game/Activity/TrackPhoto/TrackPhotoManager.cs)管理本次挑战和个人记录。[TrackPhoto.json](../../Config/Custom/TrackPhoto.json) 收录 OSBETAWin4.8.51 的 `TrackPhotoStage` 和 `TrackPhotoTrashCanConfig` 表中的入口与计分数值。副本入口、场景组、NPC 和道具由配套资源缓存提供。

## 玩家入口

开拓等级达到 21 级后，打开活动面板并选择 **日抛忆质留影计划**。跟踪 **留影计划·第一日**，前往星槎海中枢找伦道夫。该活动没有常驻模块，开放时间由排期决定。正常引导需要完成主任务 1030302，客户端另有内容包 150017 的提前体验入口。

引导和返回都使用入口 102010102。首次对话（802430101）完成后，服务端接取手动任务 8024307，通过末段 802430702 保持客户端组 253 和地图图标 2436 可用。关闭剧情时，服务端只调整地图与任务查询中的显示状态，不改写存档。伦道夫由客户端根据组 253、实例 400001 创建。

## 进入与结算

客户端先发送 `StartRaidCsReq`。[副本适配器](../../GameServer/Game/Activity/TrackPhoto/TrackPhotoManager.Raid.cs)检查活动模块的开放时间和 `UnlockSubMissionID`，构建拍摄楼层与虚拟队伍。拍摄中的移动不会改写玩家的原场景坐标。摄影副本没有副本主任务，服务端保留原场景用于退出时返回。进入前还会校验可拍目标数量和理论最高分是否与关卡表一致。

| 关卡 | 模块 | 副本入口 | 最高分 |
| --- | --- | --- | --- |
| 1 | 5001701 | 40237005 | 3700 |
| 2 | 5001705 | 40237001 | 3700 |
| 3 | 5001703 | 40237003 | 4350 |
| 4 | 5001706 | 40237006 | 4250 |
| 5 | 5001704 | 40237004 | 4400 |
| 6 | 5001702 | 40237002 | 4600 |

4.8.51 客户端的 `PhotoGraphSystem.StartTrackPhoto` 与 `RestartTrackPhoto` 均发送命令 7554，字段 15 分别为 false 和 true。重复发送首次开始请求会复用流水号。重新挑战会在当前副本开始新一局。放弃会清除当前挑战，离开副本会销毁虚拟队伍并恢复原场景。

`ActivityTrackPhotoStageInstance._FinishInterval` 会跳过重复拍摄，上传目标的服务端实体 ID 和抓拍加分标记。服务端按当前副本中的实体核对 NPC 模板并计分。观众、已删除的占位对象、重复 ID 和不支持抓拍加分的目标均不能通过校验。拍摄瞬间由客户端判断，服务端无法核验镜头瞄准情况或具体动画帧。结算请求不含流水号，同一局结算后必须重新挑战才能再次提交。

响应中的 `score_id` 是本局得分。查询返回每个已挑战关卡的最高分，零分也会记录。[任务处理器](../../GameServer/Game/Mission/FinishType/Handler/MissionHandlerTrackPhoto.cs)按关卡推进主任务 8024301–8024306 的摄影步骤和各星级目标。累计星数取各关历史最高分对应的星数，奖励沿用任务系统的领取流程。

## 验证与部署

[TrackPhotoRegression](../../scripts/LoginSceneRegression/TrackPhotoRegression.cs) 随[登录与场景回归](../testing/login-scene-regression.zh-CN.md)运行，使用 4.8.51 缓存、内存 KCP 和临时 SQLite，检查副本场景、无效提交、结算、重试、返回、剧情进度和存档。镜头操作、结算界面和返回时的实际表现仍需在匹配版本的客户端验证。

部署前停服并一起备份程序、配置、缓存和数据库。更新程序时一并部署配置文件及活动排期。启动时自动创建 `PlayerTrackPhoto` 表，旧账号初始没有分数记录。回滚时停服并恢复同一份备份。
