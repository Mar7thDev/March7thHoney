-- Both fights use the client's own team change: an entity whose Team is set moves to that side's formation, its AI
-- targets the other side and damage works as usual.
local GC = M7.GC
local LIGHT, DARK = GC.TeamType.TeamLight, GC.TeamType.TeamDark
local pending

local function signal(mode, text)
    local world = mode.OwnerBattleInstanceRef.GameWorldRef
    GC.GameWorldStatic.TriggerCustomStringEvent(world, world.EntityManagerRef.LevelEntity, text)
end
-- The team is changed before the listeners run; a health bar that cannot redraw must not stop the others.
local function move(unit, team)
    local ok, problem = pcall(function() unit.Team = team end)
    if not ok then M7.log('team change', unit.Name, problem) end
end
-- Character scripts name the enemy side outright (AllDarkTeam), so an ultimate of a character on that side finds no
-- targets and never ends. In an avatar fight neither side gains energy; basic attacks and skills work on both.
local function hold_energy(unit) pcall(function() M7.ability(unit).BlockModifySp = true end) end
local function by_creation(mode)
    local units = M7.units(mode)
    table.sort(units, function(a, b) return a.RuntimeID < b.RuntimeID end)
    return units
end

-- The level is lost when no player avatar is on the field, so a monster fight keeps one avatar as the referee:
-- unseen, unable to act and ignored by every AI.
local function add_referee_rule(id)
    M7.load('arena:referee', function()
        M7.inject('M7ArenaBench', { BehaviorFlagList = { 'DisableAction', 'STAT_ForceDisableAction', 'MuteDamage', 'HideCharacterPanel' } }, true)
        M7.inject('M7ArenaReferee', { _CallbackList = { { Event = 'OnListenCharacterCreate', CallbackConfig = { {
            T = 'PredicateTaskList', Predicate = { T = 'ByAnd', PredicateList = { { T = 'ByTargetTeam', TargetType = 'ParamEntity', Team = 'TeamLight' },
                { T = 'ByCompareCharacterID', TargetType = 'ParamEntity', TargetCharacterID = M7.dynamic(id) } } },
            SuccessTaskList = { { T = 'AddModifier', TargetType = 'ParamEntity', ModifierName = 'MCommon_Stealth' },
                { T = 'AddModifier', TargetType = 'ParamEntity', ModifierName = 'M7ArenaBench' } } } } } } })
    end)
end

-- Through the battle's own switch, so that the button at the top right follows and can be used as always.
local function set_auto(on)
    if M7.battle() ~= nil then M7.phase():SetAutoBattleFlag(on) end
end

-- Auto battle sometimes misses the start of an avatar's turn, which then waits for an order that nobody gives.
-- Switching it off and on makes the avatar decide again.
local function keep_moving(mode)
    local since
    M7.every(function()
        if M7.battle() == nil then return true end
        local actor = xlua.access(mode, '_CurrentTurnActionEntity')
        -- A player who turned auto battle off gives the characters their orders.
        local waiting = mode.AutoBattle and M7.state(mode) == 'Battle' and actor ~= nil and not M7.is_monster(actor)
            and mode:GetTurnState() == GC.TurnState.SelfWaitActionOrder1
        if not waiting then since = nil return end
        since = since or M7.now()
        if M7.now() - since < 0.5 then return end
        since = M7.now() + 0.5
        set_auto(false)
        M7.after(0.2, function() set_auto(true) end)
    end)
end

local function judge(mode, left, right, referee, filler)
    local over
    M7.every(function()
        if M7.battle() == nil then return true end
        if M7.state(mode) ~= 'Battle' then return over ~= nil end
        if referee then
            local ability = M7.ability(referee)
            if M7.number(ability.ActionDelayDistance) < 5000 then ability.ActionDelayDistance = M7.fixed(900000) end
        end
        if over then return end
        local function standing(side) for _, unit in ipairs(side) do if M7.alive(unit) then return true end end return false end
        local a, b = standing(left), standing(right)
        if a and b then return end
        over = a and 'left' or 'right'
        if filler then pcall(function() filler.Team = GC.TeamType.TeamNeutral end) end
        M7.after(1.5, function() if M7.battle() ~= nil then signal(mode, a and 'Stage_PreLocalWin' or 'Level_ManualLose') end end)
    end)
end

-- The player is the boss: the client's victory and defeat pages are given out from the boss's side.
local function judge_boss(mode, boss, foes)
    M7.every(function()
        if M7.battle() == nil then return true end
        if M7.state(mode) ~= 'Battle' then return end
        local standing = false
        for _, unit in ipairs(foes) do standing = standing or M7.alive(unit) end
        if M7.alive(boss) and standing then return end
        signal(mode, M7.alive(boss) and 'Stage_PreLocalWin' or 'Level_ManualLose')
        return true
    end)
end

M7.on('battle', function(mode)
    local fight = pending
    pending = nil
    if fight == nil then return end
    -- A boss fight keeps both teams on their own sides: character scripts name the sides, and an ultimate of several
    -- stages never ends for a character on the enemy side.
    if fight.mode == 'boss' then
        local boss, foes
        foes = {}
        for _, unit in ipairs(by_creation(mode)) do
            if M7.is_monster(unit) then boss = boss or unit elseif M7.is_avatar(unit) then foes[#foes + 1] = unit end
        end
        M7.take_control(boss)
        M7.wait(function() return M7.state(mode) == 'Battle' end, function()
            set_auto(true)
            M7.play_boss(mode, boss, foes)
            keep_moving(mode)
            judge_boss(mode, boss, foes)
        end, 60)
        return
    end
    M7.unload('arena:referee')
    local left, right, referee, filler = {}, {}, nil, nil
    for _, unit in ipairs(by_creation(mode)) do
        if fight.mode == 'monsters' then
            if M7.is_monster(unit) then
                if #left < fight.first then move(unit, LIGHT) left[#left + 1] = unit else right[#right + 1] = unit end
            elseif M7.is_avatar(unit) then
                referee = unit
                pcall(function() unit:GetComponent(typeof(GC.CharacterVisibleComponent)):SetVisible(false, false, GC.CharacterVisibleReason.Task) end)
                pcall(function() M7.ability(unit):LockHP('m7arena', M7.fixed(1), GC.LockHPStrength.Hard) end)
            end
        elseif M7.is_monster(unit) then
            filler = unit
            unit:SetStageState(false, 'm7arena')
        elseif M7.is_avatar(unit) then
            hold_energy(unit)
            if #left < fight.first then left[#left + 1] = unit else move(unit, DARK) right[#right + 1] = unit end
        end
    end
    -- The stage resets auto battle when it starts, so it is switched on afterwards.
    M7.wait(function() return M7.state(mode) == 'Battle' end, function()
        set_auto(true)
        judge(mode, left, right, referee, filler)
        if fight.mode == 'avatars' then keep_moving(mode) end
        if fight.mode == 'monsters' then M7.arena_camera(mode, left, right) end
    end, 60)
end)

M7.on('arena', function(fight)
    if not M7.in_world() then M7.hint('请在大世界里使用') return end
    pending = fight
    if fight.referee then add_referee_rule(fight.referee) end
    -- The story stage that lends its rules locks the auto battle button and the way out.
    M7.load('arena:stage', function()
        local stage = GC.StageExcelTable.GetData(fight.stage)
        M7.set(stage, 'ForbidAutoBattle', false)
        M7.set(stage, 'ForbidExitBattle', false)
        M7.on('leave', function() M7.unload('arena:stage') end)
    end)
    local area = fight.area
    M7.phase().EnterBattle:TriggerBattleByEventLegacy(fight.event, area.group, area.id, area.plane, area.floor, 0)
end)

M7.on('arena_result', function(result)
    M7.wait(M7.in_world, function() M7.hint(result.text) end, 120)
end)

M7.on('arena_stop', function()
    local mode = M7.battle()
    if mode == nil then return end
    M7.phase():PrecessQuitBattle()
    mode:TryQuitBattle(true, true, true)
end)
