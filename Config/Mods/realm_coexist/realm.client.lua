-- Phainon, Castorice and Himeko (Nova) cannot use their realm skill while a teammate carries SpecialBattleArea.
-- That condition is removed from the avatars of each battle; the flag itself stays, because bosses read it.
local GC = M7.GC
local FLAG = GC.ModifierBehaviorFlag.SpecialBattleArea

local function is_realm(condition)
    local ok, flag = pcall(function() return condition.UsableCondition.Predicate.Flag end)
    return ok and flag == FLAG
end

-- Every skill holds its conditions as running predicates in the order of its config.
local function free_skills(entity)
    local skills = CS.System.Collections.Generic.List(GC.SkillData)()
    entity:GetComponent(typeof(GC.SkillCharacterComponent)):FillAllSkillData(skills)
    for i = 0, skills.Count - 1 do
        local list, running = skills[i].Config.UsableConditions, skills[i].UsableConditionDatas
        if list ~= nil and running ~= nil then
            for j = math.min(list.Length, running.Count) - 1, 0, -1 do if is_realm(list[j]) then running:RemoveAt(j) end end
        end
    end
end

M7.on('battle', function(mode)
    for _, entity in ipairs(M7.units(mode)) do if M7.is_avatar(entity) then free_skills(entity) end end
end)

-- Himeko (Nova) opens her realm by herself only when nobody else has one: look at her alone instead of the team.
local ALL = 'Caster.GetAllTeamMember - Caster.WithServantAndDummyCharacter'
local done
M7.keep(function()
    local ability = GC.AbilityJsonTable.GetTurnBasedAbility('Avatar_HimekoNova_00_PassiveSkill01')
    if ability == nil or ability == done then return end
    done = ability
    local listener
    local each = ability.Modifiers:GetEnumerator()
    while each:MoveNext() do
        if each.Current.Key == 'MAvatar_HimekoNova_00_OnlistenField' then listener = each.Current.Value end
    end
    if listener == nil then return end
    local self_only = GC.TargetAlias()
    self_only.Alias = 'Caster'
    local function visit(tasks)
        for j = 0, tasks.Length - 1 do
            local ok, list = pcall(function() return tasks[j].Predicate.PredicateList end)
            for i = 0, ok and list ~= nil and list.Length - 1 or -1 do
                local named, name = pcall(function() return list[i].TargetType.Alias end)
                if named and name == ALL then M7.set(list[i], 'TargetType', self_only) end
            end
        end
    end
    for i = 0, listener._CallbackList.Length - 1 do visit(listener._CallbackList[i].CallbackConfig) end
    pcall(function() for i = 0, listener.TaskListTemplate.Length - 1 do visit(listener.TaskListTemplate[i].TaskList) end end)
end)
