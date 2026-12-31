-- The player gives the boss its orders: it waits in its turn and the skill keys cast its skills.
local GC, UE = M7.GC, CS.UnityEngine
-- Q and E are the keys of a character's basic attack and skill; the others follow where the battle has no use for them.
-- 1 to 4 stay the ultimates of the characters, A and D still choose the target.
local KEYS = { 'Q', 'E', 'R', 'F', 'T', 'H', 'J', 'K', 'L' }

local function text_of(id) return CS.RPG.Client.TextmapStatic.GetSimpleText(id) end
local function skill_list(boss)
    local all, usable = CS.System.Collections.Generic.List(GC.SkillData)(), {}
    boss:GetComponent(typeof(GC.SkillCharacterComponent)):FillAllSkillData(all)
    for i = 0, all.Count - 1 do
        local row = all[i].SkillConfigID > 0 and GC.MonsterSkillExcelTable.GetData(all[i].SkillConfigID, 1)
        local name = row and text_of(row.SkillName)
        if name and name ~= '' and not tostring(all[i].Config.Name):find('Passive') then
            local ok, kind = pcall(function() return tostring(all[i].Config.TargetInfo.TargetType) end)
            usable[#usable + 1] = { index = i, id = row.SkillID, name = name, row = row, on_self = ok and kind:find('^Caster') ~= nil }
        end
    end
    table.sort(usable, function(a, b) return a.id < b.id end)
    while #usable > #KEYS do table.remove(usable) end
    return usable
end

-- Most monster skills have a placeholder icon. They borrow one from a character of the same element.
local ICON_OWNER = { Physical = 1302, Fire = 1003, Ice = 1212, Thunder = 1005, Wind = 1205, Quantum = 1102, Imaginary = 1304 }
local ICON_KINDS = { 'Normal', 'BP', 'Ultra', 'Passive', 'Maze' }
local function element_of(skill) return tostring(skill.row.DamageType):match('^%a+') end
local function find_icons(skills)
    local owner
    for _, skill in ipairs(skills) do owner = owner or ICON_OWNER[element_of(skill)] end
    for i, skill in ipairs(skills) do
        local own = tostring(skill.row.IconPath)
        if own:find('%.png$') and not own:find('SkillIcon_1001_') then
            skill.icon = own
        else
            local id = ICON_OWNER[element_of(skill)] or owner or 1212
            skill.icon = string.format('SpriteOutput/SkillIcons/Avatar/%d/SkillIcon_%d_%s.png', id, id, ICON_KINDS[(i - 1) % #ICON_KINDS + 1])
        end
    end
end

-- The buttons are copies of the client's own skill button without its behaviour, so they look like a character's.
local HIDDEN = { 'Bg', 'UltraFrame', 'EnhanceFrame', 'LongPressEff', 'BanMark', 'LockedPanel', 'AdditionStatusContainer', 'SpecialMarkContainer',
    'SkillTag/WeakPoint', 'SkillTag/StatusHintPanel', 'NormalFrame/ImageInCharge', 'NormalFrame/PressEff', 'NormalFrame/SelectionMark' }
local SHOWN = { 'NormalFrame', 'NormalFrame/ImageNormal', 'IconSkill', 'SkillTag', 'KeyMapInfo' }
local KEPT = { RectTransform = true, CanvasRenderer = true, CanvasGroup = true }
local KEY_PANEL = 'KeyMapInfo/KeyMapInfoPanel(Clone)'
local panel
local function set_active(root, path, on)
    local part = root:Find(path)
    if part ~= nil then part.gameObject:SetActive(on) end
end
local function set_text(root, path, text)
    local part = root:Find(path)
    if part ~= nil then part:GetComponent(typeof(UE.UI.Text)).text = text end
end
local function strip(object, kept)
    local parts = object:GetComponents(typeof(UE.Component))
    for i = parts.Length - 1, 0, -1 do
        if not kept[parts[i]:GetType().Name] then UE.Object.DestroyImmediate(parts[i]) end
    end
end

local function build_panel(skills)
    local ui, source = UE.GameObject.Find('BattleGamePhaseUI(Clone)'), nil
    if ui == nil then return end
    local all = ui:GetComponentsInChildren(typeof(UE.Canvas), true)
    for i = 0, all.Length - 1 do
        if all[i].name == 'ActiveCharacterSkill' then source = all[i].transform:Find('BattleSkillButtonPanelV2/SkillButton01/BattleSkillButtonV2') end
    end
    if source == nil then return end
    find_icons(skills)
    -- The copies are made under an inactive parent: the behaviour of the original is gone before it could wake up.
    local holder = UE.GameObject('M7BossButtons')
    holder:SetActive(false)
    local area = holder:AddComponent(typeof(UE.RectTransform))
    area:SetParent(ui.transform, false)
    area.anchorMin, area.anchorMax = UE.Vector2.zero, UE.Vector2.one
    area.offsetMin, area.offsetMax = UE.Vector2.zero, UE.Vector2.zero
    local made = { object = holder, buttons = {} }
    for i, skill in ipairs(skills) do
        local copy = UE.Object.Instantiate(source.gameObject, area)
        local root = copy.transform
        strip(copy, KEPT)
        copy:SetActive(true)
        root.anchorMin, root.anchorMax, root.pivot = UE.Vector2(1, 0), UE.Vector2(1, 0), UE.Vector2(0.5, 0.5)
        root.anchoredPosition, root.localScale = UE.Vector2(-120 - (#skills - i) * 152, 130), UE.Vector3.one
        for _, path in ipairs(HIDDEN) do set_active(root, path, false) end
        for _, path in ipairs(SHOWN) do set_active(root, path, true) end
        local icon = root:Find('IconSkill'):GetComponent(typeof(UE.UI.Image))
        icon:SafeSetSprite(skill.icon, false)
        icon.color = UE.Color.white
        local tip = root:Find('KeyMapInfo'):GetComponent('MonoInControlTip')
        if tip ~= nil then UE.Object.DestroyImmediate(tip) end
        set_active(root, KEY_PANEL, true)
        set_active(root, KEY_PANEL .. '/KeyMapInfo', true)
        made.buttons[i] = { rect = root, skill = skill, key = KEYS[i] }
    end
    made.ui = ui.transform
    holder:SetActive(true)
    for _, button in ipairs(made.buttons) do
        set_text(button.rect, 'SkillTag/Text', button.skill.name)
        set_text(button.rect, KEY_PANEL .. '/KeyMapInfo/Text', button.key)
    end
    local canvas = holder:GetComponentInParent(typeof(UE.Canvas))
    made.camera = canvas ~= nil and canvas.rootCanvas.worldCamera or nil
    holder:SetActive(false)
    return made
end
-- The sign of the enemy's turn and the characters' skill points give their place to the buttons.
local PLACE = { 'TurnHintMark', 'ActiveCharacterSkill/BPInfoPanel' }
local function show(on)
    if panel == nil or panel.object.activeSelf == on then return end
    panel.object:SetActive(on)
    for _, path in ipairs(PLACE) do set_active(panel.ui, path, not on) end
end
local function hide() pcall(show, false) end
local function remove()
    if panel ~= nil then pcall(function() UE.Object.Destroy(panel.object) end) end
    panel = nil
end
M7.undo(remove)

-- The skill whose key went down or whose button was clicked in this frame.
local function ordered()
    if M7.boss_order then
        local button = panel.buttons[M7.boss_order]
        M7.boss_order = nil
        if button then return button.skill end
    end
    local click, pointer = UE.Input.GetMouseButtonDown(0), UE.Input.mousePosition
    for _, button in ipairs(panel.buttons) do
        local over = UE.RectTransformUtility.RectangleContainsScreenPoint(button.rect, UE.Vector2(pointer.x, pointer.y), panel.camera)
        set_active(button.rect, 'NormalFrame/ImageSelection', over)
        if UE.Input.GetKeyDown(UE.KeyCode[button.key]) or (click and over) then return button.skill end
    end
end

-- A unit whose AI component has no config needs no decision, and its turn then waits for an order. (With a config but
-- no usable decision the turn is skipped.) The two names are obfuscated and belong to client 4.8.51.
function M7.take_control(boss)
    local part = boss:GetComponent(typeof(CS.NKIKDLEONLC))
    xlua.access(part, 'OFKGLJOAMLD', nil)
end

-- A character's turn hides its teammates; the client keeps hiding them while the boss waits.
local HIDERS = { 'Dither', 'Camera', 'CameraForceHide', 'TeamManager', 'Skill', 'CharacterFormation', 'TeamFormation' }
local function reveal(units)
    for _, unit in ipairs(units) do
        if M7.alive(unit) then
            local part = unit:GetComponent(typeof(GC.CharacterVisibleComponent))
            for _, reason in ipairs(HIDERS) do pcall(function() part:SetVisible(true, false, GC.CharacterVisibleReason[reason]) end) end
        end
    end
end
-- The client makes a target mark for every unit when the battle starts and keeps it off; it follows its unit by itself.
-- The mark for an enemy is part of it also for a character.
local function mark(ui, unit)
    local layer = ui.transform:Find('DynamicUI')
    local chosen = unit and 'LightTarget' .. unit:GetComponent(typeof(GC.CharacterDataComponent)).CharacterID .. 'FromDefault'
    for i = 0, layer.childCount - 1 do
        local item = layer:GetChild(i)
        if item.name:find('^LightTarget') then
            local on = item.name == chosen
            if on then
                set_active(item, 'Content/NormalTarget', true)
                set_active(item, 'Content/TeamTarget', false)
            end
            if item.gameObject.activeSelf ~= on then item.gameObject:SetActive(on) end
        end
    end
end

-- The banner of an extra action is shown in every frame in which the turn waits with this flag set. A monster decides
-- at once and shows it once; here the flag is put away while the boss waits and returned with the order.
local EXTRA = '<OneMoreActionFlag>k__BackingField'

function M7.play_boss(mode, boss, foes)
    local machine, extra, ui = xlua.access(mode, '_TurnStateFSM'), false, UE.GameObject.Find('BattleGamePhaseUI(Clone)')
    local function return_flag()
        if extra then xlua.access(machine, EXTRA, true) end
        extra = false
    end
    local skills, chosen, next_reveal, marked = skill_list(boss), 1, 0, nil
    local team = mode.OwnerBattleInstanceRef.GameWorldRef.EntityManagerRef:GetTeamEntity(boss.Team)
    local lock = team:GetComponent(typeof(GC.TeamDataComponent))
    local function target()
        for _ = 1, #foes do
            if foes[chosen] and M7.alive(foes[chosen]) then return foes[chosen] end
            chosen = chosen % #foes + 1
        end
    end
    M7.every(function()
        if M7.battle() == nil or not M7.alive(boss) then remove() return true end
        local mine = M7.is_turn_of(mode, boss)
        local waiting = mode:GetTurnState() == GC.TurnState.SelfWaitActionOrder1
        if not (mine and waiting) then
            return_flag()
            hide()
            if marked then mark(ui, nil) end
            marked = nil
            return
        end
        if xlua.access(machine, EXTRA) then
            extra = true
            xlua.access(machine, EXTRA, false)
        end
        if M7.now() > next_reveal then
            next_reveal = M7.now() + 0.25
            reveal(foes)
        end

        local input = UE.Input
        local step = (input.GetKeyDown(UE.KeyCode.D) and 1) or (input.GetKeyDown(UE.KeyCode.A) and -1) or 0
        if step ~= 0 then
            for _ = 1, #foes do
                chosen = (chosen - 1 + step) % #foes + 1
                if M7.alive(foes[chosen]) then break end
            end
        end
        local victim = target()
        if victim == nil then return end
        pcall(function() lock.LockTarget = victim end)
        panel = panel or build_panel(skills)
        if panel == nil then return end
        show(true)
        if marked ~= victim.RuntimeID then
            marked = victim.RuntimeID
            mark(ui, victim)
        end
        local skill = ordered()
        if skill == nil then return end
        -- The client refuses a skill whose target does not fit its config, such as an opponent for a summon.
        local aim = skill.on_self and boss or victim
        return_flag()
        local ok, sent, problem = pcall(function() return mode:TryAddTurnSelfAction(boss, skill.index, aim, false, 0) end)
        if not (ok and sent) then
            M7.log('boss skill', skill.name, ok, sent, problem)
            M7.hint('现在放不出：' .. skill.name)
        end
    end)
end

function M7.is_turn_of(mode, unit)
    local actor = xlua.access(mode, '_CurrentTurnActionEntity')
    return actor ~= nil and actor.RuntimeID == unit.RuntimeID
end

-- A fight between monsters has no character for the stock cameras to follow. This view stands beside both teams.
function M7.arena_camera(mode, left, right)
    local function centre(units)
        local sum, count, height = UE.Vector3.zero, 0, 1.6
        for _, unit in ipairs(units) do
            local body = unit.UnityGO
            if M7.alive(unit) and body ~= nil then
                sum, count = sum + body.transform.position, count + 1
                local ok, tall = pcall(function() return unit:GetComponent(typeof(GC.CharacterDataComponent)).JsonConfig.HitBoxHeight end)
                if ok and type(tall) == 'number' and tall > height then height = tall end
            end
        end
        if count == 0 then return nil end
        return sum / count, height
    end
    local position, look
    M7.every(function()
        if M7.battle() == nil then return true end
        local a, tall_a = centre(left)
        local b, tall_b = centre(right)
        local camera = UE.Camera.main
        if a == nil or b == nil or camera == nil or M7.state(mode) ~= 'Battle' then
            position = nil
            return
        end
        local up, middle = UE.Vector3.up, (a + b) * 0.5
        local side = UE.Vector3.Cross(up, (b - a).normalized).normalized
        local gap, tall = UE.Vector3.Distance(a, b), math.max(tall_a, tall_b)
        local to, at = middle - side * (gap * 0.75 + tall * 1.4 + 2.5) + up * (tall * 0.7 + 1.2), middle + up * (tall * 0.45)
        local blend = math.min(UE.Time.unscaledDeltaTime * 4, 1)
        look = position and look and UE.Vector3.Lerp(look, at, blend) or at
        position = position and UE.Vector3.Lerp(position, to, blend) or to
        camera.transform.position = position
        camera.transform:LookAt(look)
    end)
end
