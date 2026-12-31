-- Client runtime of the Lua mods. Sent first at login and on /mod reload; running it again unloads every mod.
-- A mod changes the client only through M7.set / M7.inject / M7.every, which are undone when the mod is loaded again.
local GC, UE = CS.RPG.GameCore, CS.UnityEngine
if _G.M7 and _G.M7.unload_all then pcall(_G.M7.unload_all) end
local M7 = { version = 1, mods = {}, handlers = {}, tables = {}, GC = GC }
_G.M7 = M7
local current -- the mod whose code is running; changes are recorded on it

function M7.now() return UE.Time.realtimeSinceStartup end
function M7.log(...)
    local t = { ... }
    for i = 1, select('#', ...) do t[i] = tostring(t[i]) end
    UE.Debug.LogError('[M7] ' .. table.concat(t, ' '))
end
-- The client's own message strip at the top of the screen.
function M7.hint(text)
    local client = CS.RPG.Client
    pcall(function() client.NotifyManager.Notify(client.NotifyType.UIPileToastMessageString, tostring(text), false) end)
end

local function owner() return current or M7.mods['runtime'] end
local function run(mod, fn, ...)
    local before = current
    current = mod
    local ok, err = pcall(fn, ...)
    current = before
    if not ok then
        M7.log('error in', mod and mod.id, err)
        M7.report(mod and mod.id, err)
    end
    return ok, err
end

-- Errors and results go back to the server, because the client protocol does not acknowledge a script.
function M7.report(id, text)
    if M7.report_url == nil then return end
    pcall(function()
        local web = UE.Networking
        local request = web.UnityWebRequest(M7.report_url, 'POST')
        local body = M7.report_token .. '\n' .. tostring(id) .. '\n' .. string.sub(tostring(text), 1, 2000)
        request.uploadHandler = web.UploadHandlerRaw(body)
        request:SendWebRequest()
    end)
end

function M7.unload(id)
    local mod = M7.mods[id]
    if mod == nil then return end
    M7.mods[id] = nil
    for i = #mod.undo, 1, -1 do pcall(mod.undo[i]) end
end
function M7.unload_all()
    local ids = {}
    for id in pairs(M7.mods) do ids[#ids + 1] = id end
    for _, id in ipairs(ids) do M7.unload(id) end
end
function M7.load(id, fn, args)
    M7.unload(id)
    local mod = { id = id, undo = {}, jobs = {} }
    M7.mods[id] = mod
    run(mod, fn, M7, args)
end
M7.mods['runtime'] = { id = 'runtime', undo = {}, jobs = {} }

function M7.undo(fn) local mod = owner() mod.undo[#mod.undo + 1] = fn end
-- Writes a field of a client config object and restores the old value when the mod is unloaded.
function M7.set(object, key, value)
    local old = object[key]
    object[key] = value
    M7.undo(function() object[key] = old end)
end

-- Named events: 'battle' (mode), 'leave' and whatever the server sends with player:signal.
function M7.on(name, fn)
    local list = M7.handlers[name] or {}
    M7.handlers[name] = list
    local entry = { mod = owner(), fn = fn }
    list[#list + 1] = entry
    M7.undo(function() for i = #list, 1, -1 do if list[i] == entry then table.remove(list, i) end end end)
end
function M7.emit(name, args)
    local list = M7.handlers[name]
    if list == nil then return end
    local copy = {}
    for i, entry in ipairs(list) do copy[i] = entry end
    for _, entry in ipairs(copy) do run(entry.mod, entry.fn, args) end
end

-- Scheduling: M7.every(fn) runs each frame until fn returns true; M7.after and M7.wait run once.
function M7.every(fn)
    local mod, job = owner(), nil
    job = function()
        if fn() == true then for i = #mod.jobs, 1, -1 do if mod.jobs[i] == job then table.remove(mod.jobs, i) end end end
    end
    mod.jobs[#mod.jobs + 1] = job
end
function M7.after(seconds, fn)
    local at = M7.now() + seconds
    M7.every(function() if M7.now() >= at then fn() return true end end)
end
function M7.wait(condition, fn, seconds, timeout)
    local limit = M7.now() + (seconds or 30)
    M7.every(function()
        local ok, ready = pcall(condition)
        if ok and ready then fn() return true end
        if M7.now() > limit then if timeout then timeout() end return true end
    end)
end

function M7.phase() return CS.RPG.Client.GlobalVars.s_GamePhaseManager:GetCurrentPhase() end
function M7.in_world() local p = M7.phase() return tostring(p):find('AdventurePhase') ~= nil and p.EnterBattle ~= nil end
function M7.battle()
    local ok, instance = pcall(function() return M7.phase().BattleInstanceRef end)
    if ok and instance ~= nil then return instance.TurnBasedGameModeRef, instance end
end
function M7.state(mode) return (tostring(mode.CurrentModeState):gsub(':.*', '')) end
function M7.ability(entity) return entity:GetComponent(typeof(GC.TurnBasedAbilityComponent)) end
function M7.number(fixed) return fixed:ToDouble() end
function M7.fixed(value) return GC.FixPoint.Parse(tostring(value)) end
function M7.units(mode)
    local list, units = mode:GetActionEntityList(), {}
    for i = 0, list.Count - 1 do units[#units + 1] = list[i] end
    return units
end
function M7.alive(entity) return tostring(entity.StateAlive):find('^Alive') ~= nil end
function M7.is_avatar(entity) return entity.EntityType == GC.EntityType.Avatar end
function M7.is_monster(entity) return entity.EntityType == GC.EntityType.Monster end

local last_mode
local function tick()
    local ok, mode = pcall(M7.battle)
    mode = ok and mode or nil
    if mode ~= nil and last_mode == nil then
        if mode:GetActionEntityList().Count > 0 then last_mode = mode M7.emit('battle', mode) end
    elseif mode == nil and last_mode ~= nil then
        last_mode = nil
        M7.emit('leave')
    end
    local mods = {} -- a job may load or unload mods
    for _, mod in pairs(M7.mods) do mods[#mods + 1] = mod end
    for _, mod in ipairs(mods) do
        for i = #mod.jobs, 1, -1 do
            local job = mod.jobs[i]
            if job and not run(mod, job) then table.remove(mod.jobs, i) end
        end
    end
end
M7.tick = tick
if not _G.__m7_hooked then
    _G.__m7_hooked = true
    local vars = _G.GlobalVars
    local stock = vars.late_update
    vars.late_update = function(...)
        if stock then stock(...) end
        if _G.M7 and _G.M7.tick then pcall(_G.M7.tick) end
    end
end

-- Battle configs from Lua tables: { T = 'AddModifier', TargetType = 'Caster', ModifierName = 'X' }.
-- Reflection does not list fields in this client, so field types are recognised by name.
local TASKS = { OnAdd = 1, OnStart = 1, CallbackConfig = 1, SuccessTaskList = 1, FailedTaskList = 1, TaskList = 1 }
local ARRAYS = { _CallbackList = 'TurnBasedModifierCallbackConfig', PredicateList = 'PredicateConfig',
    BehaviorFlagList = 'ModifierBehaviorFlag', Sequence = 'TargetEvaluator' }
local ENUMS = { Event = 'TurnBasedModifierEvent', Team = 'TeamType', CompareType = 'CompareType', Flag = 'ModifierBehaviorFlag',
    ModifyFunction = 'PropertyModifyFunction', Property = 'AbilityProperty', State = 'GameModeState' }
local STRINGS = { ModifierName = 1, DynamicKey = 1 }
local function alias(name) local t = GC.TargetAlias() t.Alias = name return t end
function M7.dynamic(value) local d = GC.DynamicFloat() d.fixedValue = M7.fixed(value) return d end
local build
local function convert(key, value)
    if type(value) == 'userdata' then return value end
    if TASKS[key] or ARRAYS[key] then
        local element = GC[ARRAYS[key] or 'TaskConfig']
        local array = CS.System.Array.CreateInstance(typeof(element), #value)
        for i, item in ipairs(value) do
            if type(item) == 'string' then item = element[item] elseif type(item) == 'table' then item = build(item, ARRAYS[key]) end
            array:SetValue(item, i - 1)
        end
        return array
    end
    if ENUMS[key] and type(value) == 'string' then return GC[ENUMS[key]][value] end
    if STRINGS[key] then local d = GC.DynamicString() d.Value = value return d end
    if type(value) == 'string' and key:find('TargetType') then return alias(value) end
    if type(value) == 'table' then return build(value) end
    return value
end
function build(spec, hint)
    local object = GC[spec.T or hint]()
    for key, value in pairs(spec) do if key ~= 'T' then object[key] = convert(key, value) end end
    return object
end
M7.build = build

-- The client drops battle configs and table rows it has not used for a while, at the latest after a battle, and loads
-- them again unchanged. fn makes a change to them; it runs now and then every two seconds outside battles, so it has to
-- notice by itself when nothing is left to do.
function M7.keep(fn)
    fn()
    local at = 0
    M7.every(function()
        if M7.now() < at or M7.battle() ~= nil then return end
        at = M7.now() + 2
        fn()
    end)
end

-- Runs a level-wide modifier in every battle: this ability is added to every stage by StageCommonTemplate.
-- With define_only the modifier is not started; another injected modifier adds it by name.
function M7.inject(name, modifier, define_only)
    local host
    local function rewrite(add)
        local kept = {}
        for i = 0, host.OnAdd.Length - 1 do
            local item = host.OnAdd[i]
            local ok, own = pcall(function() return item.ModifierName.Value end)
            if not (ok and own == name) then kept[#kept + 1] = item end
        end
        if add then kept[#kept + 1] = build { T = 'AddModifier', TargetType = 'LevelEntity', ModifierName = name } end
        local array = CS.System.Array.CreateInstance(typeof(GC.TaskConfig), #kept)
        for i, item in ipairs(kept) do array:SetValue(item, i - 1) end
        host.OnAdd = array
    end
    M7.keep(function()
        host = GC.AbilityJsonTable.GetTurnBasedAbility('StageAbility_BattleCommonRule')
        if host.Modifiers:ContainsKey(name) then return end
        host.Modifiers:Add(name, build(modifier, 'TurnBasedModifierConfig'))
        if not define_only then rewrite(true) end
    end)
    M7.undo(function()
        host.Modifiers:Remove(name)
        if not define_only then rewrite(false) end
    end)
end

-- Skill parameters: every level of the skill, restored on unload. The texts read the same numbers.
function M7.skill(id, changes, tab)
    local source = tab or GC.AvatarSkillExcelTable
    local first = source.GetData(id, 1)
    if first == nil then return false end
    local changed, stock = {}, {} -- by level: the list that was changed and its own values
    M7.keep(function()
        for level = 1, first.MaxLevel or 1 do
            local params = source.GetData(id, level).ParamList
            if changed[level] ~= params then
                changed[level], stock[level] = params, {}
                for index, value in pairs(changes) do
                    if index <= params.Length then
                        stock[level][index] = params[index - 1]
                        params[index - 1] = M7.fixed(value)
                    end
                end
            end
        end
    end)
    M7.undo(function()
        for level, params in pairs(changed) do
            for index, value in pairs(stock[level]) do params[index - 1] = value end
        end
    end)
    return true
end

-- Forms a player can switch on: 'form:<avatar>:<id>' for the enhancement page, 'rank:<id>' for an ExRank.
M7.active = {}
M7.effects = {}
function M7.effect(key, fn)
    M7.effects[key] = { mod = owner(), fn = fn }
    M7.undo(function() M7.effects[key] = nil M7.unload('effect:' .. key) end)
    if M7.active[key] then M7.switch(key, true) end
end
function M7.switch(key, on)
    M7.active[key] = on or nil
    local effect = M7.effects[key]
    M7.unload('effect:' .. key)
    if on and effect then M7.load('effect:' .. key, effect.fn) end
end
M7.on('forms', function(args)
    for key, on in pairs(args) do M7.switch(key, on) end
end)
