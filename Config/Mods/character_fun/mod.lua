mod { name = "角色魔改", desc = "白厄、遐蝶、风堇、黄泉在角色加强页，镜流、流萤和白厄、遐蝶的另一套在奇缘。" }

enhancement { avatar = 1408, id = 1, desc = { "【毁伤】上限从 7 点提高到 8 点。", "攒满后可以连续施放两次【支柱·死星天裁】。" } }
enhancement { avatar = 1407, id = 1, desc = { "死龙在场 6 回合，初始速度 250。", "境界使敌方全属性抗性降低 40%。", "天赋的造成伤害提高最多叠加 10 层。" } }
enhancement { avatar = 1409, id = 1, desc = { "【雨过天晴】持续 9 回合。", "处于该状态时，我方全体生命上限提高 100%+2000 点。", "小伊卡的增伤最多叠加 20 层。" } }
enhancement { avatar = 1308, id = 1, desc = { "战技一次获得 5 点【残梦】，附上 5 层【集真赤】。", "终结技期间敌方全属性抗性降低 60%。" } }

exrank { id = 1408901, avatar = 1408, name = "并肩救世", desc = "变身为卡厄斯兰那期间，队友不会离场，仍可照常行动。" }
exrank { id = 1407901, avatar = 1407, name = "以血饲蝶", desc = "战技消耗我方全体当前生命值的 80%，对主目标的伤害提高到生命上限的 200%。" }
exrank { id = 1212901, avatar = 1212, name = "群友献祭", desc = "【转魄】状态下攻击会消耗队友 25% 生命上限的生命值，暴击率提高 100%，战技一次获得 2 层【朔望】。" }
exrank { id = 1310901, avatar = 1310, name = "永燃", desc = "「完全燃烧」期间速度提高 200 点，倒计时速度降到 30，敌方受到的击破伤害提高 100%。" }

local FORMS = { [1408] = 1, [1407] = 1, [1409] = 1, [1308] = 1 }
local RANKS = { [1408901] = 1408, [1407901] = 1407, [1212901] = 1212, [1310901] = 1310 }

local function sync(player)
    local state = {}
    for avatar, form in pairs(FORMS) do state["form:" .. avatar .. ":" .. form] = player:enhanced(avatar) == form end
    for rank in pairs(RANKS) do state["rank:" .. rank] = player:has_exrank(rank) end
    player:signal("forms", state)
end

on("login", sync)
on("enhanced", sync)
on("exrank", sync)
