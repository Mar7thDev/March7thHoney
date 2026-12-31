-- Enhancement forms and ExRanks of mods, added to the client's own tables so that the stock pages show them.
local M7, GC = _G.M7, CS.RPG.GameCore
local AnyType = CS.UnityEngine.AnyType
xlua.private_accessible(AnyType)

-- The tables are keyed by a hash of unsigned ids. Create() would take the signed overload and hash differently.
local function key(...)
    local result = GC.CommonIndexKey()
    result:Init()
    for i = 1, select('#', ...) do result:CombineHash(AnyType.CreateWithULong((select(i, ...))), 0) end
    return result
end
M7.table_key = key
local function add(dict, id, row)
    if dict:ContainsKey(id) then dict:Remove(id) end
    dict:Add(id, row)
    M7.undo(function() dict:Remove(id) end)
end

-- Client 4.8.51 names of the tables whose class names are obfuscated.
local HINTS = CS.HDOJNJCHMMH     -- AvatarEnhancedHintConfig
local EXRANKS = CS.LMLLMDCKLBI   -- AvatarExRankConfig
local PLAYERS = CS.KPHDOAPIFJN   -- EnhancedAdventurePlayer
local ROWS = 'POIJCHCCDMH'       -- their row dictionary
local EXRANK = { id = 'PHFMCACHFIJ', avatar = 'ACCJKGEKHKP', key = 'OIBKPJEGPOK', name = 'OENAMINOLLF', desc = 'NMAHGFAPENI',
    simple = 'AGOHEFBOPNO', skills = 'BDECHFIJBFA', icon = 'OLOIFNNLKJP', figure = 'AIAFHMFPFMN', prefab = 'DPPHHNMHPAK',
    abilities = 'NNFEGHLLEPH', params = 'NNACKOBKFGE', cost = 'PKBNJLOLPBM', sort = 'ODEKADIBFAO', extra = 'NJNDLOFDBHB' }

-- The client counts a trace as learned only when the trace belongs to the form the character is in, and remembers the
-- form of each trace on first use. A mod's form shares the base traces, so they are assigned to the form in use.
local function claim_traces(avatar, form)
    local container = xlua.access(CS.RPG.Client.GlobalVars, 's_DiContainer')
    local lookup = container:KHJNHDOJDDP(typeof(CS.HPJEECIEDAB), nil)
    local known, trees = xlua.access(lookup, 'LCIBIGFOMCA'), GC.AvatarSkillTreeExcelTable
    local points = trees.GetAvatarSkillTreeIdList(avatar, 0):GetEnumerator()
    while points:MoveNext() do
        local id = points.Current
        local row = trees.GetData(id, 1)
        local own = row.EnhancedID
        known:Remove(id)
        row.EnhancedID = form
        pcall(function() lookup:HIGHCBNFGFK(id) end)
        row.EnhancedID = own
    end
end
local shared_traces = {} -- the forms of the mods, by the key of the 'forms' signal
M7.on('forms', function(state)
    for key, on in pairs(state) do
        local form = shared_traces[key]
        if form then claim_traces(form.avatar, on and form.id or 0) end
    end
end)

function M7.define_enhancement(mod, form)
    M7.load('form:' .. form.avatar .. ':' .. form.id, function()
        local table_, trees = GC.EnhancedAvatarExcelTable, GC.AvatarSkillTreeExcelTable
        table_.GetData(form.avatar, form.id)
        local base = GC.AvatarExcelTable.GetData(form.avatar)
        local row = GC.EnhancedAvatarRow()
        row.AvatarID, row.EnhancedID = form.avatar, form.id
        for _, field in ipairs { 'JsonPath', 'AIPath', 'SkillList', 'RankIDList', 'LabelList', 'SPNeed' } do row[field] = base[field] end
        add(table_.dataDict, key(form.avatar, form.id), row)

        -- Without its overworld row the client fails whenever it shows the character.
        local player = GC.AdventurePlayerExcelTable.GetData(form.avatar)
        local walker = GC.EnhancedAdventurePlayerRow()
        walker.ID, walker.EnhancedID = form.avatar, form.id
        walker.PlayerJsonPath, walker.MazeSkillIdList = player.PlayerJsonPath, player.MazeSkillIdList
        PLAYERS.LMBKNCAIDLC(form.avatar, form.id)
        add(PLAYERS[ROWS](), key(form.avatar, form.id), walker)

        -- The form keeps the character's own traces.
        local list = trees.GetAvatarSkillTreeIdList(form.avatar, 0)
        add(xlua.access(trees, 'avatarSkillTreeIdMap'), GC.AvatarIndex(form.avatar, form.id), list)
        table_.GetMaxEnhancedID(form.avatar) -- builds the index on first use
        add(xlua.access(table_, '_AvatarIDToMaxEnhancedID'), form.avatar, form.id)

        local hint = GC.AvatarEnhancedHintRow()
        hint.SeasonID, hint.AvatarID, hint.EnhancedID, hint.EnhancedDescNum = 4, form.avatar, form.id, #(form.desc or {})
        for i, text in ipairs(form.desc or {}) do hint['EnhancedDesc' .. i] = M7.text(text) end
        add(HINTS[ROWS](), key(form.avatar, form.id), hint)

        local name = 'form:' .. form.avatar .. ':' .. form.id
        shared_traces[name] = form
        M7.undo(function()
            shared_traces[name] = nil
            claim_traces(form.avatar, 0)
        end)
    end)
end

-- The page of an ExRank loads an activation effect and plays clips whose names hold the id of the character. Only
-- characters with an official ExRank have them, so the others borrow Acheron's.
local OFFICIAL = { [1204] = true, [1213] = true, [1308] = true }
local function add_clips(glasses, id)
    local borrowed, states = {}, glasses:GetEnumerator()
    while states:MoveNext() do
        if states.Current.name:find('_1308$') then borrowed[#borrowed + 1] = states.Current.name end
    end
    for _, name in ipairs(borrowed) do
        local own = name:gsub('1308$', tostring(id))
        if glasses:GetClip(own) == nil then glasses:AddClip(glasses:GetClip(name), own) end
    end
end
-- Puts the character's own splash art in place of the borrowed background. The client keeps backgrounds for later use, so
-- one is restored before it shows another character. The art is not part of the background's animation and is hidden
-- with it.
local UE = CS.UnityEngine
local arts, dressed = setmetatable({}, { __mode = 'k' }), {}
local function undress(id)
    local entry = dressed[id]
    if entry == nil then return end
    dressed[id] = nil
    pcall(function() UE.Object.DestroyImmediate(entry.art) end)
    for _, part in ipairs(entry.hidden) do pcall(function() part:SetActive(true) end) end
end
local function dress(owner, panel, id)
    local art, hidden = UE.GameObject('M7Art'), {}
    local image, rect = art:AddComponent(typeof(UE.UI.Image)), art:GetComponent(typeof(UE.RectTransform))
    for i = 0, panel.childCount - 1 do
        local part = panel:GetChild(i).gameObject
        if part.activeSelf then hidden[#hidden + 1] = part part:SetActive(false) end
    end
    dressed[panel:GetInstanceID()] = { art = art, hidden = hidden }
    art.layer = panel.gameObject.layer
    rect:SetParent(panel, false)
    image:SafeSetSprite(GC.AvatarExcelTable.GetData(id).AvatarCutinFrontImgPath, false)
    image.raycastTarget = false
    image.color = UE.Color(0.7, 0.7, 0.7, 1) -- keeps the white text readable
    image:SetNativeSize()
    arts[owner] = art
end
M7.every(function()
    local loaded = package.loaded
    local rank_panel = loaded['Ui.AvatarEducation.AvatarEidolon.UI3D.AvatarEidolonExRankUI3DPanel']
    local eidolon_panel = loaded['Ui.UI3DSystem.UI3DEidolonPanel']
    local load_prefab = rank_panel and rawget(rank_panel, 'load_active_prefab')
    local load_art = eidolon_panel and rawget(eidolon_panel, '_load_ex_rank_bg')
    if load_prefab == nil or load_art == nil then return end
    local function borrower(eidolon)
        local id = eidolon and tonumber(tostring(eidolon.AvatarID))
        return id and not OFFICIAL[id] and id or nil
    end
    rank_panel.load_active_prefab = function(self, eidolon, ...)
        local id = borrower(eidolon)
        if id == nil then return load_prefab(self, eidolon, ...) end
        local copy = {}
        for _, field in ipairs { 'UI3DActivePrefabPath', 'UI3DGlassesActivePrefabPath' } do copy[field] = eidolon[field]:gsub(tostring(id), '1308') end
        return load_prefab(self, setmetatable(copy, { __index = function(_, field) return eidolon[field] end }), ...)
    end
    eidolon_panel._load_ex_rank_bg = function(self, eidolon, ...)
        load_art(self, eidolon, ...)
        local id, node = borrower(eidolon), self._node_ex_rank_bg
        if id then add_clips(self._root_anim, id) end
        arts[self] = nil
        if node == nil or node.childCount == 0 then return end
        local panel = node:GetChild(node.childCount - 1)
        undress(panel:GetInstanceID())
        if id then pcall(dress, self, panel, id) end
    end
    local show_background = rawget(eidolon_panel, 'set_ex_rank_bg_active')
    eidolon_panel.set_ex_rank_bg_active = function(self, on, ...)
        show_background(self, on, ...)
        if arts[self] ~= nil then pcall(function() arts[self]:SetActive(on == true) end) end
    end
    M7.undo(function()
        rank_panel.load_active_prefab, eidolon_panel._load_ex_rank_bg = load_prefab, load_art
        eidolon_panel.set_ex_rank_bg_active = show_background
        for id in pairs(dressed) do undress(id) end
    end)
    return true
end)

-- The client lists a character's ExRanks once, when it receives the character. That is before this script runs, so the
-- list of a character that already exists is rebuilt.
local function refresh_list(id)
    local factory = CS.CNEJPIDOOAL
    xlua.private_accessible(factory)
    local owned = CS.RPG.Client.AvatarHelper.GetAllObtainedSpecificPathAvatars()
    for i = 0, owned.Count - 1 do
        local avatar = owned[i]
        if avatar:GetAvatarID() == id then
            local wrapped, inner = pcall(xlua.access, avatar, '_Source')
            local parts = xlua.access(wrapped and inner or avatar, '_Components'):GetEnumerator()
            while parts:MoveNext() do
                local part = parts.Current.Value
                if tostring(part):find('^LBNENBNFPAD') then
                    local prototype = xlua.access(part, '<Prototype>k__BackingField')
                    xlua.access(prototype, '<ExEidolonIdentifiers>k__BackingField', factory.JPJDMBEMNAD(id))
                end
            end
        end
    end
end

function M7.define_exrank(mod, rank)
    M7.load('exrank:' .. rank.id, function()
        local rows = EXRANKS[ROWS]()
        local model = EXRANKS.LMBKNCAIDLC(rank.like or 130801)
        local row = CS.EIBJGIEGOML()
        for _, field in pairs(EXRANK) do row[field] = model[field] end
        row[EXRANK.id], row[EXRANK.avatar] = rank.id, rank.avatar
        row[EXRANK.abilities] = CS.System.Array.CreateInstance(typeof(CS.System.String), 0)
        row[EXRANK.skills] = CS.System.Array.CreateInstance(typeof(CS.System.UInt32), 0)
        row[EXRANK.icon] = rank.icon or string.format('SpriteOutput/SkillIcons/Avatar/%d/SkillIcon_%d_Passive.png', rank.avatar, rank.avatar)
        -- The server activates it for free; the page wants a cost, so it shows no credits.
        local cost = GC.ItemConfig()
        cost.ItemID, cost.ItemNum = 2, 0
        row[EXRANK.cost] = cost
        if rank.simple or rank.desc then row[EXRANK.simple] = M7.text(rank.simple or rank.desc) end
        if rank.name then row[EXRANK.name] = M7.text_key(rank.name) end
        if rank.desc then row[EXRANK.desc] = M7.text_key(rank.desc) end
        add(rows, key(rank.id), row)

        -- The per-character lists are built once; put this row in the list of its character.
        EXRANKS.GNPCAPHBHCK(rank.avatar)
        local lists = xlua.access(EXRANKS, 'OLDOFLDPMFP')
        local found, own = lists:TryGetValue(rank.avatar)
        if not found then
            own = CS.System.Activator.CreateInstance(EXRANKS.GNPCAPHBHCK(rank.like and math.floor(rank.like / 100) or 1308):GetType())
            add(lists, rank.avatar, own)
        end
        own:Add(row)
        refresh_list(rank.avatar)
        M7.undo(function()
            own:Remove(row)
            refresh_list(rank.avatar)
        end)
    end)
end

-- New texts. A text is addressed by the hash of its key, as stock tables address theirs. The table keeps only its
-- recently used rows, so rows that dropped out are put back.
local source = GC.TextmapExcelTable
local cache = xlua.access(source, 'LRUCache')
local names, rows = {}, {}
local function keep(name)
    local row = rows[name]
    if source.GetData(row.ID) == nil then cache:Set(source.IndexKey(row.ID), row) end
end
function M7.text_key(text)
    if names[text] then return names[text] end
    local sum = 5381
    for i = 1, #text do sum = (sum * 33 + string.byte(text, i)) % 4294967296 end
    local name = string.format('M7Text_%d_%.0f', #text, sum)
    local row = GC.TextmapRow()
    row.ID, row.Text, row.HasParam = CS.RPG.Client.TextID(name), text, false
    names[text], rows[name] = name, row
    keep(name)
    return name
end
function M7.text(text) return CS.RPG.Client.TextID(M7.text_key(text)) end
local next_check = 0
M7.every(function()
    if M7.now() < next_check then return end
    next_check = M7.now() + 2
    for name in pairs(rows) do keep(name) end
end)
