using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.FlyingSaucer;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Drop;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Server.Packet.Send.FlyingSaucer;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.FlyingSaucer;

/// <summary>
///     The flying saucer (client namespace RPG.Client.FlyingSaucer) and the shooter Raiden it flies into (client module
///     RaidenModule), used by the 5.0 story maps. Both run on the client; the server owns the sessions, the talent tree,
///     the skins and what the pickups in the levels give. Field meanings were read from the 4.8.51 client code; the
///     request that belongs to each reply is documented on the handlers.
/// </summary>
/// <remarks>
///     Level variables and prop states are ordinary group properties, so they are saved and restored with the scene and
///     need nothing here.
/// </remarks>
public class FlyingSaucerManager(PlayerInstance player) : BasePlayerComponent(player)
{
    /// <summary>RaidenModule.RevivalCoinItemID.</summary>
    private const int RevivalCoinItemId = 450002;

    /// <summary>State of a ReviveCoin prop after it was picked up (named so in its level graph).</summary>
    private const int CoinPickedUp = 1;

    private readonly Lock _progressLock = new();
    private readonly SemaphoreSlim _pickupGate = new(1, 1);

    public PlayerFlyingSaucerData Data { get; } =
        (DatabaseHelper.Instance ?? throw new InvalidOperationException("Database not initialized"))
        .GetInstanceOrCreateNew<PlayerFlyingSaucerData>(player.Uid);

    private static FlyingSaucerConfig Config => GameData.FlyingSaucerConfig;

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    #region Global data

    /// <summary>Skins and Raiden data. The client dereferences the Raiden part, so it is always present.</summary>
    public FHKACKCAGGA ToGlobalProto()
    {
        var owned = Config.Skins.Where(OwnsSkin).ToList();
        var equipped = owned.Find(skin => skin.Id == Data.SkinId) ?? owned.Find(skin => skin.ItemId == 0);
        var proto = new FHKACKCAGGA { NHBMHFEMGKP = (uint)(equipped?.Id ?? 0), GINCJNMBENC = ToRaidenProto() };
        proto.LPCJHKGNMOF.AddRange(owned.Select(x => (uint)x.Id));
        return proto;
    }

    /// <summary>FKOBAOBKLNO is left out: the client does not read it when it applies this message.</summary>
    public MIEMGAFFFDA ToRaidenProto()
    {
        var proto = new MIEMGAFFFDA
        {
            GPKMILCHAJA = (uint)Data.Difficulty,
            MLBKDEPLJGB = (uint)Data.TalentPoints,
            DCCPHDHHHHG = (uint)Data.HeartFragments
        };
        proto.HILIDBEAMNM.AddRange(Data.SkillIds.Select(x => (uint)x));
        return proto;
    }

    public async ValueTask NotifyGlobalData()
    {
        await Player.SendPacket(new PacketFlyingSaucerGlobalDataScNotify(ToGlobalProto()));
    }

    private bool OwnsSkin(FlyingSaucerSkinConfig skin) =>
        skin.ItemId == 0 || Player.InventoryManager?.GetRemovableCount(skin.ItemId) > 0;

    public Retcode ChangeSkin(uint skinId)
    {
        var skin = Config.Skins.FirstOrDefault(x => x.Id == skinId);
        if (skin == null || !OwnsSkin(skin)) return Retcode.RetReqParaInvalid;
        Data.SkinId = skin.Id;
        MarkDirty();
        return Retcode.RetSucc;
    }

    public Retcode SetDifficulty(uint difficulty)
    {
        if (difficulty > 1) return Retcode.RetReqParaInvalid;
        Data.Difficulty = (int)difficulty;
        MarkDirty();
        return Retcode.RetSucc;
    }

    #endregion

    #region Talents

    /// <summary>
    ///     Buys the talents in the given order, all or none, under the rules of the client's own offline simulation
    ///     (RaidenModule.OfflineUnlockTalentPointSkills): only talent rows; owned ones are skipped; the skill a talent
    ///     upgrades and its prerequisites are unlocked; points owned including spent ones reach the row's limit; and
    ///     the cost is affordable.
    /// </summary>
    public Retcode UnlockTalents(IReadOnlyCollection<uint> talentIds)
    {
        lock (_progressLock) return UnlockTalentsCore(talentIds);
    }

    private Retcode UnlockTalentsCore(IReadOnlyCollection<uint> talentIds)
    {
        if (talentIds.Count == 0) return Retcode.RetReqParaInvalid;

        var skills = Data.SkillIds.ToList();
        var points = Data.TalentPoints;
        var totalPoints = points + skills.Sum(id => GetTalentCost(id));
        foreach (var id in talentIds)
        {
            var talent = Config.GetSkill((int)id);
            if (talent is not { ActiveType: RaidenSkillActiveType.TalentPoint }) return Retcode.RetReqParaInvalid;
            if (skills.Contains(talent.Id)) continue;
            if (talent.RelatedSkillId != 0 && !skills.Contains(talent.RelatedSkillId) ||
                !talent.Prerequisites.All(skills.Contains) ||
                totalPoints < talent.PointLimit || points < talent.Cost)
                return Retcode.RetReqParaInvalid;

            points -= talent.Cost;
            skills.Add(talent.Id);
        }

        Data.SkillIds = skills;
        Data.TalentPoints = points;
        MarkDirty();
        return Retcode.RetSucc;
    }

    /// <summary>Refunds the named talents. The client names the dependent ones itself.</summary>
    public Retcode ResetTalents(IReadOnlyCollection<uint> talentIds)
    {
        if (talentIds.Count == 0 || talentIds.Any(id =>
                Config.GetSkill((int)id) is not { ActiveType: RaidenSkillActiveType.TalentPoint }))
            return Retcode.RetReqParaInvalid;

        lock (_progressLock)
        {
            var removed = Data.SkillIds.Where(id => talentIds.Contains((uint)id)).ToHashSet();
            if (removed.Count == 0) return Retcode.RetSucc;
            // The client supplies the whole refund branch. A partial request cannot leave a child skill
            // whose prerequisite was just refunded.
            var kept = Data.SkillIds.Where(id => !removed.Contains(id)).ToList();
            if (kept.Any(id => Config.GetSkill(id)?.Prerequisites.Any(removed.Contains) == true))
                return Retcode.RetReqParaInvalid;

            Data.TalentPoints += removed.Sum(GetTalentCost);
            Data.SkillIds = kept;
            MarkDirty();
            return Retcode.RetSucc;
        }
    }

    private static int GetTalentCost(int skillId) =>
        Config.GetSkill(skillId) is { ActiveType: RaidenSkillActiveType.TalentPoint } talent ? talent.Cost : 0;

    #endregion

    #region Pickups

    /// <summary>
    ///     Raiden batches mix puzzle counters and collectible states. Validate the actual property bounds
    ///     before any member of the batch is written, rather than granting a pickup from a partial request.
    /// </summary>
    public static bool IsValidProperty(SceneInstance scene, int groupId, string name, int value)
    {
        if (scene.Excel.WorldID != 701 || scene.FloorInfo?.Groups.GetValueOrDefault(groupId) is not { } group)
            return true;
        if (!Config.Levels.Any(row => row.FloorId == scene.FloorId && row.GroupId == groupId) &&
            !Config.Pickups.Any(row => row.FloorId == scene.FloorId && row.GroupId == groupId) &&
            !group.PropList.Any(prop => prop.PropID == 106019)) return true;

        var property = group.GroupPropertyMap.Values.FirstOrDefault(row => row.Name == name);
        return property != null && property.Side != GroupPropertySideEnum.ServerOnly &&
               (property.MaxValue <= property.MinValue || value >= property.MinValue && value <= property.MaxValue);
    }

    /// <summary>
    ///     Grants what a changed group property stands for. The client sends no request for a pickup: it only sets the
    ///     prop's state property and waits for the result to be pushed.
    /// </summary>
    public async ValueTask OnGroupPropertyChanged(int floorId, GroupPropertyRefreshData data)
    {
        var changed = false;
        lock (_progressLock)
        {
            foreach (var pickup in Config.Pickups)
                if (pickup.FloorId == floorId && pickup.GroupId == data.GroupId && pickup.Property == data.PropertyName &&
                    pickup.Value == data.NewValue)
                    changed |= Collect(pickup);
        }
        if (changed) await NotifyGlobalData();

        var coin = data.NewValue == CoinPickedUp && Config.RevivalCoins.Any(x =>
            x.FloorId == floorId && x.GroupId == data.GroupId && x.Property == data.PropertyName);
        var chest = Config.Chests.FirstOrDefault(x => x.FloorId == floorId && x.GroupId == data.GroupId &&
                                                      x.Property == data.PropertyName && x.Value == data.NewValue);
        if (!coin && chest == null || Player.InventoryManager is not { } inventory) return;

        await _pickupGate.WaitAsync();
        try
        {
            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            var key = $"{floorId}:{data.GroupId}:{data.PropertyName}";
            if (coin && !Data.CollectedRevivalCoins.Contains(key) &&
                await inventory.AddItem(RevivalCoinItemId, 1) != null)
            {
                Data.CollectedRevivalCoins.Add(key);
                MarkDirty();
            }

            if (chest == null || Data.OpenedChestIds.Contains(chest.ChestId)) return;
            var items = DropService.CalculateDropsFromProp(chest.ChestId);
            if (items.Count == 0) return;
            items.AddRange(DropService.MissionItemsOfChest(chest.ChestId, Player.Data.WorldLevel));
            await inventory.AddItems(items);
            Data.OpenedChestIds.Add(chest.ChestId);
            MarkDirty();
            await Player.SendPacket(new PacketOpenChestScNotify(chest.ChestId));
        }
        finally
        {
            _pickupGate.Release();
        }
    }

    /// <summary>
    ///     Grants pickups whose property was saved without the grant, which is the case for a player who picked them up
    ///     before the server knew them.
    /// </summary>
    public void CollectSavedPickups()
    {
        if (Player.SceneData?.GroupPropertyData is not { } saved) return;
        lock (_progressLock)
        {
            foreach (var pickup in Config.Pickups)
                if (saved.TryGetValue(pickup.FloorId, out var groups) &&
                    groups.TryGetValue(pickup.GroupId, out var properties) &&
                    properties.TryGetValue(pickup.Property, out var value) && value == pickup.Value)
                    Collect(pickup);
        }
    }

    // One point or fragment per prop: the level graphs of the TalentPoint props pass 1 to the client's offline
    // counterpart, and the table has no amount.
    private bool Collect(FlyingSaucerPickupConfig pickup)
    {
        if (Data.CollectedPickupIds.Contains(pickup.Id)) return false;
        switch (pickup.Type)
        {
            case FlyingSaucerPickupType.TalentPoint:
                Data.TalentPoints++;
                break;
            case FlyingSaucerPickupType.HeartFragment:
                Data.HeartFragments++;
                break;
            case FlyingSaucerPickupType.Skill when pickup.SkillId != 0:
                if (!Data.SkillIds.Contains(pickup.SkillId)) Data.SkillIds.Add(pickup.SkillId);
                break;
            default:
                return false;
        }

        Data.CollectedPickupIds.Add(pickup.Id);
        MarkDirty();
        return true;
    }

    #endregion

    #region Saucer

    private uint NextSessionId()
    {
        // A zero id means there is no session. Never reuse either live id on wraparound.
        do
        {
            Data.LastSessionId = Data.LastSessionId == uint.MaxValue ? 1 : Data.LastSessionId + 1;
        } while (Data.LastSessionId == Data.Saucer.SessionId || Data.LastSessionId == Data.Level.SessionId);
        return Data.LastSessionId;
    }

    /// <summary>Boards a saucer and returns its session, which the client checks against its request.</summary>
    public DPGJOIHOIJP EnterSaucer(uint groupId, uint enterPropId, uint groundId, MotionInfo? motion)
    {
        Data.Saucer = new FlyingSaucerSession
        {
            SessionId = NextSessionId(),
            FloorId = Player.Data.FloorId,
            GroupId = groupId,
            EnterPropId = enterPropId,
            GroundId = groundId
        };
        SetSaucerMotion(motion);
        MarkDirty();

        var proto = ToSaucerProto()!;
        // Leaving a level compares this motion with the requested one, so it goes back unchanged.
        if (motion != null) proto.LAOOMFFKKPD = motion.Clone();
        return proto;
    }

    public void LeaveSaucer()
    {
        Data.Saucer = new FlyingSaucerSession();
        MarkDirty();
    }

    /// <summary>The saucer flew onto another ground. Null without a saucer.</summary>
    public DPGJOIHOIJP? UpdateSaucerGround(uint groundId, MotionInfo? motion)
    {
        if (Data.Saucer.SessionId == 0) return null;
        Data.Saucer.GroundId = groundId;
        SetSaucerMotion(motion);
        MarkDirty();
        return ToSaucerProto();
    }

    public DPGJOIHOIJP? UpdateSaucerRevivePoint(uint revivePointId)
    {
        if (Data.Saucer.SessionId == 0) return null;
        Data.Saucer.RevivePointId = revivePointId;
        MarkDirty();
        return ToSaucerProto();
    }

    private void SetSaucerMotion(MotionInfo? motion)
    {
        if (motion?.Pos != null) Data.Saucer.Pos = motion.Pos.ToPosition();
        if (motion?.Rot != null) Data.Saucer.Rot = motion.Rot.ToPosition();
    }

    private DPGJOIHOIJP? ToSaucerProto()
    {
        var saucer = Data.Saucer;
        if (saucer.SessionId == 0) return null;
        return new DPGJOIHOIJP
        {
            JKIHICLOPKM = saucer.SessionId,
            IMNGBHHAKAN = saucer.GroupId,
            IFHDJGEFOFH = saucer.EnterPropId,
            KOGINPDLJHL = saucer.GroundId,
            GNIDDPLCHGA = saucer.RevivePointId,
            LAOOMFFKKPD = new MotionInfo { Pos = saucer.Pos.ToVector(), Rot = saucer.Rot.ToVector() }
        };
    }

    #endregion

    #region Raiden level

    /// <summary>
    ///     Starts a level, from the map or from another level. The client wants its own level reference back and a new
    ///     session id. Null for a request without a level.
    /// </summary>
    public FFOAKLMLECC? EnterLevel(AACNECPEHFH? level, uint entranceEntityId, ulong? sourceSessionId = null)
    {
        if (level == null || Player.SceneInstance is not { } scene || scene.FloorId != Player.Data.FloorId ||
            !scene.Groups.Contains((int)level.IMNGBHHAKAN) ||
            Config.GetLevel(scene.FloorId, level.IMNGBHHAKAN, level.PBKFNKMGLCB) is not { } target) return null;

        lock (_progressLock)
        {
            if (sourceSessionId is { } source)
            {
                if (!IsCurrentSession(source)) return null;
            }
            else if (Data.Level.SessionId != 0 && Data.Level.FloorId == scene.FloorId &&
                     Data.Level.GroupId == level.IMNGBHHAKAN && Data.Level.InstanceId == level.PBKFNKMGLCB &&
                     Data.Level.EntranceEntityId == entranceEntityId)
            {
                // A repeated enter after a lost reply must not erase a checkpoint. Entering another level replaces a
                // session whose leave request never arrived.
                return ToLevelProto();
            }

            // RaidenModule._ResolveInitialRevivePoint chooses the entrance when it is a revive point,
            // otherwise the first revive point in level order.
            var points = target.RevivePoints;
            Data.Level = new RaidenLevelSession
            {
                SessionId = NextSessionId(),
                FloorId = scene.FloorId,
                GroupId = level.IMNGBHHAKAN,
                InstanceId = level.PBKFNKMGLCB,
                EntranceEntityId = entranceEntityId,
                RevivePointId = points.Count == 0 || points.Contains((int)entranceEntityId)
                    ? entranceEntityId : (uint)points[0]
            };
            MarkDirty();
            return ToLevelProto();
        }
    }

    private bool IsCurrentSession(ulong id) => id != 0 && Data.Level.SessionId == id &&
                                               Data.Level.FloorId == Player.SceneInstance?.FloorId;

    public bool UpdateLevelRevivePoint(ulong sessionId, uint revivePointId)
    {
        lock (_progressLock)
        {
            if (!IsCurrentSession(sessionId) || Config.GetLevel(Data.Level.FloorId, Data.Level.GroupId,
                    Data.Level.InstanceId)?.RevivePoints.Contains((int)revivePointId) != true) return false;
            Data.Level.RevivePointId = revivePointId;
            MarkDirty();
            return true;
        }
    }

    /// <summary>
    ///     The 4.8.51 RequestRevive sends an empty request, including in roller levels without a server
    ///     session. A nonzero id, when supplied, must belong to the active session before a coin is spent.
    /// </summary>
    public async ValueTask<Retcode> Revive(ulong sessionId)
    {
        if (sessionId != 0 && !IsCurrentSession(sessionId)) return Retcode.RetReqParaInvalid;
        if (Player.SceneInstance?.Excel.WorldID != 701) return Retcode.RetReqParaInvalid;
        return await Player.InventoryManager!.TryRemoveItems([(RevivalCoinItemId, 1L)])
            ? Retcode.RetSucc
            : Retcode.RetItemCostNotEnough;
    }

    /// <summary>
    ///     Leaves the level and puts the player where the exit says: into a saucer when the exit carries one, or on the
    ///     landing spot. Returns the sessions that remain.
    /// </summary>
    public EEICMIDKAMJ? LeaveLevel(ulong sessionId, APIIFPFJCDF? exit)
    {
        lock (_progressLock)
        {
            if (!IsCurrentSession(sessionId)) return null;
            return ApplyExit(exit);
        }
    }

    private EEICMIDKAMJ ApplyExit(APIIFPFJCDF? exit)
    {
        Data.Level = new RaidenLevelSession();
        MarkDirty();

        if (exit?.KLDGMNCPKGO is { Pos: not null, Rot: not null } landing)
        {
            Player.Data.Pos = landing.Pos.ToPosition();
            Player.Data.Rot = landing.Rot.ToPosition();
        }

        if (exit?.PIELMOENLCP is { } entry)
            return new EEICMIDKAMJ
            {
                HMIIFBIAPPB = EnterSaucer(entry.IMNGBHHAKAN, entry.IFHDJGEFOFH, entry.KOGINPDLJHL, entry.LAOOMFFKKPD)
            };

        // The team leader walks away from the exit, so nobody is left in the saucer that flew in.
        if (exit?.ONMMFHGLGKF == OIDLHMJFIFB.Fldkonbfoma) LeaveSaucer();
        return new EEICMIDKAMJ { HMIIFBIAPPB = ToSaucerProto() };
    }

    private FFOAKLMLECC? ToLevelProto()
    {
        var level = Data.Level;
        if (level.SessionId == 0) return null;
        return new FFOAKLMLECC
        {
            JKIHICLOPKM = level.SessionId,
            GBNDACHEEGE = level.EntranceEntityId,
            GNIDDPLCHGA = level.RevivePointId,
            OEIBHLMDJKA = new AACNECPEHFH { IMNGBHHAKAN = level.GroupId, PBKFNKMGLCB = level.InstanceId }
        };
    }

    #endregion

    #region Scene

    /// <summary>
    ///     The scene was built anew. Only a login on the same floor resumes the sessions; any other scene change left the
    ///     saucer and the level behind.
    /// </summary>
    public void OnSceneRebuilt(int floorId, bool isLogin)
    {
        if (!isLogin || Data.Saucer.FloorId != floorId) Data.Saucer = new FlyingSaucerSession();
        if (!isLogin || Data.Level.FloorId != floorId ||
            Config.GetLevel(floorId, Data.Level.GroupId, Data.Level.InstanceId) == null)
            Data.Level = new RaidenLevelSession();
        MarkDirty();
    }

    /// <summary>
    ///     The sessions for SceneInfo. The client restores both from there when it creates the map
    ///     (RaidenModule._OnMapCreated for the level), so FlyingSaucerDataScNotify is not needed.
    /// </summary>
    public EEICMIDKAMJ ToSceneProto() => new() { HMIIFBIAPPB = ToSaucerProto(), BHOFCIGOIEK = ToLevelProto() };

    #endregion
}
