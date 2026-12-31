mod { name = "斗蛐蛐", desc = "/mod monsters 怪物互殴，/mod avatars 角色互殴，/mod boss 由你操控 Boss，/mod stop 中途退出。" }

-- An ordinary story encounter starts the fight (a farm stage would open its reward page); its stage only supplies
-- the rules. The battle area is loaded from its own map, so a fight can start from anywhere. BattleArea.json:
-- 2010101 = map 20101001, group 2, area 1.
local EVENT = 103203 -- also the id of its stage
local AREA = { group = 2, id = 1, plane = 20101, floor = 20101001 }
local COCOLIA = 1004010
local FILLER = 8001010 -- the wave needs one monster in an avatar fight; it never enters the stage

local function split(args)
    local sides, options, side = { {}, {} }, {}, 1
    for _, arg in ipairs(args) do
        if type(arg) == "number" then table.insert(sides[side], arg)
        elseif arg:lower() == "vs" then side = 2
        else
            local key, value = arg:match("^(%a+)=(.*)$")
            if key then options[key] = tonumber(value) or value end -- player:fight names the numbers it accepts
        end
    end
    return sides[1], sides[2], options
end

-- The level is lost without a player avatar on the field, so one avatar that is not fighting stands by.
local function referee_for(fighters)
    for _, id in ipairs({ 1001, 1002, 1003, 1004, 1008 }) do
        local free = true
        for _, other in ipairs(fighters) do if other == id then free = false end end
        if free then return id end
    end
end

local stopped = {} -- by uid: a fight that is left with /mod stop has no winner

local function start(player, mode, request, count)
    request.event, request.tag = EVENT, mode
    local ok, problem = player:fight(request)
    if not ok then player:message(problem) return end
    stopped[player.uid] = nil
    player:signal("arena", { mode = mode, first = count, event = EVENT, stage = EVENT, area = AREA, referee = mode == "monsters" and request.avatars[1] or nil })
end

command("monsters", function(player, args)
    local left, right, options = split(args)
    if #left == 0 or #right == 0 or #left + #right > 5 then
        player:message("用法：/mod monsters <怪物ID...> vs <怪物ID...> [lv=等级] [hp=血量]，两边合计最多 5 只。\n例：/mod monsters 8003030 vs 1022010 1022010 lv=80")
        return
    end
    local wave = {}
    for _, id in ipairs(left) do table.insert(wave, id) end
    for _, id in ipairs(right) do table.insert(wave, id) end
    start(player, "monsters", { waves = { wave }, avatars = { referee_for({}) }, level = options.lv or 80, hp = options.hp }, #left)
end)

command("boss", function(player, args)
    local ids, foes, options = split(args)
    if #ids > 1 or #foes > 4 then
        player:message("用法：/mod boss [Boss 的怪物ID] [vs 角色ID...] [lv=等级] [hp=血量]\n默认操控可可利亚，对手是你当前的队伍。轮到它时点屏幕上的技能按钮，或按 Q、E、R、F、T、H、J、K、L 放技能；A/D 换目标。角色自动行动，按 V 可以改成自己操作。")
        return
    end
    if #foes == 0 then foes = player:lineup() end
    start(player, "boss", { waves = { { ids[1] or COCOLIA } }, avatars = foes, level = options.lv or 80, hp = options.hp }, 1)
end)

command("avatars", function(player, args)
    local left, right, options = split(args)
    if #left == 0 or #right == 0 or #left > 4 or #right > 4 then
        player:message("用法：/mod avatars <角色ID...> vs <角色ID...>，每边最多 4 名，同一角色只能出现一次。\n例：/mod avatars 1212 1310 vs 1408 1407")
        return
    end
    local team, seen = {}, {}
    for _, side in ipairs({ left, right }) do
        for _, id in ipairs(side) do
            if seen[id] then player:message("角色重复：" .. id) return end
            seen[id] = true
            table.insert(team, id)
        end
    end
    start(player, "avatars", { waves = { { FILLER } }, avatars = team, level = options.lv or 80 }, #left)
end)

command("stop", function(player)
    stopped[player.uid] = true
    player:signal("arena_stop", {})
end)

on("battle_end", function(player, battle, won)
    local mode, left = battle.tag, stopped[player.uid]
    stopped[player.uid] = nil
    if mode == nil or left or won == nil then return end -- won is nil after leaving through the pause menu
    local text = won and "斗蛐蛐结束：左边获胜！" or "斗蛐蛐结束：右边获胜！"
    -- In a boss fight the level is won when the boss wins, see judge_boss.
    if mode == "boss" then text = won and "你操控的 Boss 赢了！" or "你操控的 Boss 被打倒了。" end
    player:signal("arena_result", { text = text })
end)
