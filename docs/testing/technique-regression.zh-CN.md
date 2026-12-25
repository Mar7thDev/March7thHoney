# 秘技回归测试

[English](technique-regression.md) | 简体中文

`scripts/TechniqueRegression` 是无需游戏资源的大世界秘技任务回归测试，覆盖会改变队伍状态的秘技任务。它直接写入角色与当前队伍，通过 `AbilityLevelTask.TriggerTask`（MazeSkill 施放所用的按名称分发）执行任务，并从内存中的 KCP 会话捕获发出的数据包，不使用资源缓存、网络或客户端。

在仓库根目录运行：

```sh
dotnet run --project scripts/TechniqueRegression/TechniqueRegression.csproj -c Release
```

预期输出为 `Technique regression checks: 12, failures: 0`。该测试已加入 `scripts/verify-security.py`，因此 CI 会与其他无需资源的回归测试一并执行。

## 覆盖范围

- `AdventureModifyTeamPlayerHP`（毁灭开拓者的秘技，技能 800107/800207）为当前队伍中每名存活角色回复最大生命值的 15%。
- 生命值不超过上限，倒下的角色不会被复活。
- 回复后的队伍通过一次 `SyncLineupNotify` 下发，携带新的生命值。
- 无需回复的队伍保持不变，也不会收到队伍同步。
- 用于冻结敌人的秘技增益不会补加给施放者，资源中缺少对应 modifier 定义时也一样；其他秘技增益仍照常补加。

## 未覆盖

- 根据技能参数计算动态回复比例；服务端使用该技能固定的 15%。
- 完整的 `SceneCastSkillCsReq` 流程、能力文件加载与秘技点消耗。
- 客户端对回复后生命值的显示。
