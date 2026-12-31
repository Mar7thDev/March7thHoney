# Lua 模组

[English](lua-mods.md) | 简体中文

玩法模组是 `Config/Mods` 下的 Lua 脚本，不需要编译：游戏运行时执行 `/mod reload`，服务端和你自己的客户端就会重新加载脚本。服务端部分由 [Lua-CSharp](https://github.com/nuskey8/Lua-CSharp) 执行；客户端部分是 Luau，在游戏里运行，依赖 `runtime.client.lua`。

客户端部分用到 4.8.51（`OSBETAWin4.8.51`）客户端的名称，其中一些是混淆名。客户端更新后需要重新查找，它们集中在 `forms.client.lua` 开头，以及 `arena/boss.client.lua` 的使用处。

## 命令

所有命令都需要 `command.mod` 权限，默认只有 Developer 角色有。`/mod reload` 会改动全服的脚本，还需要 `command.reload`。要让所有玩家都能用，见[多人服怎么开放](#多人服怎么开放)。

| 命令 | 作用 |
| --- | --- |
| `/mod` | 列出已加载的模组和命令 |
| `/mod reload` | 重新加载全部脚本，并把客户端部分发给你；其他玩家下次登录时生效 |
| `/mod monsters <ID...> vs <ID...> [lv=] [hp=]` | 怪物互殴，两边合计最多五只 |
| `/mod avatars <ID...> vs <ID...> [lv=]` | 角色互殴，每边最多四名 |
| `/mod boss [ID] [vs <角色ID...>] [lv=] [hp=]` | 由你操控 Boss（默认可可利亚 `1004010`）对战你的队伍 |
| `/mod stop` | 退出战斗 |
| `/mod av <序号\|all> <行动值>` | 设置单位的行动值，0 表示立即行动 |

操控 Boss 时，轮到它就会停下等你出招。技能显示在复制出来的角色技能按钮上：点击按钮，或按显示顺序按 `Q`、`E`、`R`、`F`、`T`、`H`、`J`、`K`、`L`。`A`、`D` 换目标，当前目标上会显示客户端自带的准星。`1` 到 `4` 仍是角色的终结技。血量和攻击是该等级的原值（不写 `lv=` 时为 80 级），所以练好的队伍一两回合就能打倒 Boss；可以用 `hp=` 另设血量。

`lv=` 只接受 1 到 100 的整数，`hp=` 只接受 1 到 1000000000 的整数。其他写法会被拒绝，并提示允许的范围。

## 自带模组

| 目录 | 内容 |
| --- | --- |
| `realm_coexist` | 白厄、遐蝶、姬子·新星的境界不再互斥 |
| `character_fun` | 白厄（毁伤上限 8）、遐蝶、风堇、黄泉的角色加强；白厄（队友不离场）、遐蝶、镜流、流萤的奇缘星魂 |
| `arena` | 上面三种对战 |
| `action_value` | `/mod av` |

加强在**角色详情 → 角色加强**里切换，奇缘在**星魂**页激活，用的都是客户端自己的页面。模组的奇缘不消耗材料。

## 多人服怎么开放

角色加强、奇缘和境界共存不需要权限。其余功能需要两项设置：

1. 把 `command.mod` 加进 User 角色：在 `Config.json` 的 `ServerOption.PermissionRoles.User` 列表里加上这一项并重启，或在后台**权限**页修改角色，立即生效。内置的更高角色会继承它。已有的 `Config.json` 保留自己的角色列表，更新服务端不会自动加上这个权限。`command.reload` 只留给管理者：重新加载会换掉全服的脚本，在线的其他玩家要到下次登录才会拿到客户端部分。
2. 如果玩家通过反向代理访问网页服务，把 `HttpServer.PublicBaseUrl` 设为玩家实际使用的地址，例如 `https://sr.example.com:8443`。客户端脚本会向 `<该地址>/lua/report` 回报；不设置时使用本进程的 `PublicAddress` 和 `Port`。代理需要转发这个路径。Dispatch 与游戏服分开运行时，这个地址要指向游戏服。

收不到回报时，服务端会在 5、10、20 秒后各重发一次脚本，再每 30 秒重发一次，总共 12 次，玩家正在模组对战时不重发。大约五分钟后停止重发，直到下次登录，并在日志里警告，写明回报地址；该玩家看不到模组的角色形态。

`command.mod` 包含全部模组命令。`/mod av` 在任何战斗里都有效，包括挑战玩法，玩家可以用它提高挑战成绩。模组对战没有掉落，但获胜会计入“在战斗中击败敌人”之类的任务。

## 编写模组

一个模组就是一个目录，`mod.lua` 是服务端脚本，任意数量的 `*.client.lua` 是客户端脚本。加载失败的模组会被跳过，错误显示在 `/mod reload` 的回复里；客户端的错误会传回服务端，记录在 `LuaMod` 日志中。

```lua
mod { name = "示例", desc = "在 /mod 里显示" }

enhancement { avatar = 1408, id = 1, desc = { "第一行", "第二行" } }
exrank { id = 1408901, avatar = 1408, name = "名称", desc = "说明" }

command("hello", function(player, args) player:message("你好，" .. player.name) end)
on("battle_start", function(player, battle) battle:set { level = 90, rounds = 30 } end)
```

| 服务端接口 | 用途 |
| --- | --- |
| `on(事件, fn)` | `login(player)`、`battle_start(player, battle)`、`battle_end(player, battle, won)`、`enhanced(player, avatar, form)`、`exrank(player, avatar)`；玩家中途退出战斗时 `won` 为 `nil` |
| `command(名称, fn)` | 增加 `/mod <名称>` |
| `player:message(text)`、`player:signal(name, args)`、`player:client(file, args)` | 显示消息、调用客户端处理函数、运行模组的客户端脚本 |
| `player:save(key, value)`、`player:load(key)` | 保存在玩家存档里的值，以文本形式存放 |
| `player:enhanced(avatar)`、`player:has_exrank(id)`、`player:lineup()` | 玩家状态 |
| `player:fight { event, waves, avatars, level, hp, tag }` | 准备该事件的下一场战斗。返回 `true`，或 `false` 和原因。这场战斗没能开始、先开始了别的战斗或超过 60 秒，请求就会作废 |
| `battle.tag` | 该战斗请求里的 `tag`，只有发起请求的模组能读到；其他战斗里为 `nil` |
| `battle:set { level, hp, rounds, waves, buffs }` | 在战斗下发前修改它 |

| 客户端接口 | 用途 |
| --- | --- |
| `M7.effect(key, fn)` | `form:<角色>:<编号>` 或 `rank:<编号>` 打开期间生效 |
| `M7.skill(id, { [序号] = 值 })` | 修改技能所有等级的参数 |
| `M7.inject(name, modifier)` | 在每场战斗里运行一个 modifier，表结构与技能 JSON 相同 |
| `M7.on(name, fn)`、`M7.every(fn)`、`M7.after(seconds, fn)`、`M7.wait(condition, fn)` | 事件（`battle`、`leave` 和信号）与调度 |
| `M7.set(object, key, value)`、`M7.undo(fn)` | 模组卸载时会还原的修改 |

`M7.effect` 根据 `forms` 信号开关，内容是这些键以及各自是否打开。由服务端脚本在 `login`、`enhanced`、`exrank` 时发送，写法见 `character_fun/mod.lua`。

通过这些函数注册的内容，在模组重新加载前都会撤销。奇缘的名称和说明被客户端缓存，改动后要重新登录才会显示。

## 如何保持兼容

- 模组的加强形态沿用角色自己的行迹，只是换了形态编号；切换时会带上已点的行迹。
- 客户端登录之后才知道有这些形态，所以登录数据里这类角色按基础形态上报，也不带模组的奇缘；客户端确认脚本后再同步一次角色。刚启动的客户端在几秒内会忽略脚本，所以服务端会重复下发，直到 `/lua/report` 收到确认或达到上限，见[多人服怎么开放](#多人服怎么开放)。
- 模组被移除后，用过它的角色会在下次登录或 `/mod reload` 时回到基础形态。
- 保存的值放在新表 `lua_mod_data` 里，现有的表没有改动。

## 限制

- 角色互殴时双方都不获得能量。角色脚本里写死了敌方阵营，站在敌方的角色放终结技会找不到目标，永远结束不了。
- 操控 Boss 时，自动战斗开着，角色就自己行动。
- 怪物之间的伤害很低，可以用 `hp=` 缩短战斗。
- 只能在大世界里开战。战斗中，以及在副本、挑战、模拟宇宙、差分宇宙等不属于城镇、地图或星穹列车的场景里，服务端会拒绝。
- 客户端每个角色只显示一个奇缘。不要给同一角色加第二个，也不要给已有官方奇缘的景元（1204）、丹恒·饮月（1213）、黄泉（1308）再加。

## 验证

客户端部分没有自动回归。服务端部分（权限、开战场景、数值范围、重发和回报地址）由 [`LoginSceneRegression`](../testing/login-scene-regression.zh-CN.md) 和 [`WebServerRegression`](../testing/web-server-regression.zh-CN.md) 覆盖。经过 HTTPS 反向代理的回报还没有用真实客户端检查过。页面、登录，以及完整的 Boss、怪物和角色对战，是在 `OSBETAWin4.8.51` 客户端和本地服务端上手动检查的。尚未检查：这些战斗里关闭自动战斗和从暂停菜单退出、Boss 的 `T` 键技能、公用脚本最后一次改动之后的怪物和角色对战、姬子·新星的境界，以及角色加强和奇缘的数值在战斗中的表现。
