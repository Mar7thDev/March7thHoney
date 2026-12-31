-- Effects of the forms and ExRanks. Skill texts show these parameters, so the numbers in the UI follow.
local GC = M7.GC

M7.effect('form:1408:1', function(M7)
    -- Khaslana's Scourge cap is written by the passive when the battle starts.
    local done
    M7.keep(function()
        local passive = GC.AbilityJsonTable.GetTurnBasedAbility('Avatar_Phainon_00_PassiveSkill02')
        if passive == nil or passive == done then return end
        done = passive
        local tasks = passive.OnStart
        for i = 0, tasks.Length - 1 do
            local ok, key = pcall(function() return tasks[i].DynamicKey.Value end)
            if ok and key == 'Skill22_Energy_Max' then M7.set(tasks[i], 'Value', M7.dynamic(8)) end
        end
    end)
end)
M7.effect('form:1407:1', function(M7)
    M7.skill(140703, { [1] = 250, [2] = 6, [4] = 0.4 })
    M7.skill(140704, { [3] = 10 })
end)
M7.effect('form:1409:1', function(M7)
    M7.skill(140903, { [3] = 1, [4] = 2000, [5] = 9 })
    M7.skill(140904, { [5] = 20 })
end)
M7.effect('form:1308:1', function(M7)
    M7.skill(130802, { [3] = 5 })
    M7.skill(130804, { [2] = 0.6 })
end)

M7.effect('rank:1408901', function(M7)
    -- Khaslana's own action bar manager keeps every teammate that carries this flag on the field.
    M7.inject('M7StayTeammate', { BehaviorFlagList = { 'STAT_ForceActionable' } }, true)
    M7.inject('M7StayListener', { _CallbackList = { { Event = 'OnListenCharacterCreate', CallbackConfig = { {
        T = 'PredicateTaskList', Predicate = { T = 'ByTargetTeam', TargetType = 'ParamEntity', Team = 'TeamLight' },
        SuccessTaskList = { { T = 'AddModifier', TargetType = 'ParamEntity', ModifierName = 'M7StayTeammate' } } } } } } })
end)
M7.effect('rank:1407901', function(M7) M7.skill(140702, { [1] = 0.8, [2] = 2 }) end)
M7.effect('rank:1212901', function(M7)
    -- Base and enhanced Jingliu are different skills with the same order of these parameters.
    for _, id in ipairs { 121204, 1121204 } do M7.skill(id, { [2] = 0.25, [7] = 1 }) end
    for _, id in ipairs { 121202, 1121202 } do M7.skill(id, { [2] = 2 }) end
end)
M7.effect('rank:1310901', function(M7)
    for _, id in ipairs { 131003, 1131003 } do M7.skill(id, { [1] = 1, [3] = 200, [4] = 30 }) end
end)
