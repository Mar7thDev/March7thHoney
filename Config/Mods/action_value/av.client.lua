-- Changes action values. A unit's value is its remaining distance times its time per unit of distance.
M7.on('av', function(args)
    local mode = M7.battle()
    if mode == nil then M7.hint('现在不在战斗中') return end
    for i, entity in ipairs(M7.units(mode)) do
        if args.index == 'all' or args.index == i then
            local ability = M7.ability(entity)
            local value = math.max(tonumber(args.value) or 0, 0)
            ability.ActionDelayDistance = M7.fixed(value * 100 / M7.number(ability.UnitActionDelay))
        end
    end
end)
