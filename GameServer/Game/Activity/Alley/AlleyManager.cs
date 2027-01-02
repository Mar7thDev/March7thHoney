using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Alley;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission.FinishType;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.Alley;

/// <summary>Sent with the AlleyLogisticsShopLink finish type: the shops an accepted submission linked.</summary>
public sealed record AlleyShopsLinked(IReadOnlyCollection<int> Shops);

/// <summary>
///     Aurum Alley. The client only submits a shipment or a logistics map it considers complete; the server checks
///     the order, pays the funds, scores the map and derives every unlock from the finished alley missions.
/// </summary>
public sealed class AlleyManager(PlayerInstance player) : BasePlayerComponent(player)
{
    public const int FundsItemId = 281001;
    private const int FundsCap = 999999;
    private const int PrestigeItemId = 270001;

    private readonly PlayerAlleyData _data =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerAlleyData>(player.Uid);
    private readonly SemaphoreSlim _operations = new(1, 1);
    private readonly Dictionary<int, AlleyEventState> _sentStates = [];
    private static AlleyConfig Rules => GameData.AlleyConfig;
    public PlayerAlleyData Data => _data;

    private bool Finished(int main) => Player.MissionManager?.GetMainMissionStatus(main) == MissionPhaseEnum.Finish;

    private bool Taken(int main) => Player.MissionManager?.GetMainMissionStatus(main) is
        MissionPhaseEnum.Accept or MissionPhaseEnum.Finish;

    private void Save() => DatabaseHelper.MarkDirty(Player.Uid);

    #region Unlocks

    private IEnumerable<AlleyEffectRule> Effects(string type) => Rules.Missions
        .Where(mission => Finished(mission.Key))
        .SelectMany(mission => mission.Value)
        .Where(effect => effect.Type == type);

    public List<int> Shops() => Effects("UpgradeShop").Select(e => e.Param1).Distinct().Order().ToList();

    private List<(int Map, int Layer)> Maps() =>
        Effects("SetLogisticsMap").Select(e => (e.Param1, e.Param2)).Distinct().Order().ToList();

    private int Tiers(int layer) => Effects("UnlockLayerReward").Count(e => e.Param1 == layer);

    private bool Passes(AlleyConditionRule condition) => condition.Type switch
    {
        "FinishMainMission" => Finished(condition.Param),
        "TakeMainMission" => Player.MissionManager?.GetMainMissionStatus(condition.Param) == MissionPhaseEnum.Accept,
        "AlleyCoin" => _data.Funds >= condition.Param,
        _ => false
    };

    private AlleyGridRule? Grid(int map) =>
        Rules.Grids.LastOrDefault(grid => grid.Map == map && grid.Conditions.All(Passes));

    private List<AlleyOrderRule> OpenOrders() =>
        Rules.Orders.Where(order => Finished(order.Unlock)).OrderBy(order => order.Id).ToList();

    private List<AlleySpecialOrderRule> OpenSpecialOrders() =>
        Rules.SpecialOrders.Where(order => Finished(order.Unlock)).ToList();

    /// <summary>Never shipped orders first, by id; after that the shipped ones in turn.</summary>
    private int CurrentOrder()
    {
        var open = OpenOrders();
        if (open.Any(order => order.Id == _data.CurrentOrder)) return _data.CurrentOrder;
        var next = open.FirstOrDefault(order => !_data.DoneOrders.Contains(order.Id)) ??
                   open.FirstOrDefault(order => order.Id > _data.LastOrder) ?? open.FirstOrDefault();
        var id = next?.Id ?? 0;
        if (id != _data.CurrentOrder)
        {
            _data.CurrentOrder = id;
            Save();
        }

        return id;
    }

    #endregion

    #region State messages

    private AlleyEventState State(AlleyEventRule rule)
    {
        if (_data.ClaimedEvents.Contains(rule.Id)) return AlleyEventState.AlleyEventRewarded;
        if (Finished(rule.End)) return AlleyEventState.AlleyEventFinish;
        return Taken(rule.Start) ? AlleyEventState.AlleyEventDoing : AlleyEventState.AlleyStateNone;
    }

    private static CEKIFBMPEFH Event(int id, AlleyEventState state) =>
        new() { EventId = (uint)id, State = state, FHMBKAPPAGO = 1 };

    public KPBAIEMEFFH Orders()
    {
        var current = CurrentOrder();
        var info = new KPBAIEMEFFH
        {
            OCNLDDNIHOH = (uint)current,
            FPDGKFHFIEE = _data.DoneOrders.Contains(current),
            BCOAIDIFBBG = (uint)_data.ShippedOrders,
            EBOMMHDNBJL = (uint)OpenOrders().Count(order => !_data.DoneOrders.Contains(order.Id))
        };
        info.DNLGMDCMFGF.AddRange(OpenSpecialOrders().Where(order => !_data.DoneSpecialOrders.Contains(order.Id))
            .Select(order => (uint)order.Id));
        info.EPEELMJDJKP.AddRange(_data.DoneSpecialOrders.Select(id => (uint)id));
        return info;
    }

    private static BOLCGIOGIBP Score(int map, int tiers, int paid, int max) => new()
    {
        MapId = (uint)map, AAMKNOOMEOO = (uint)Math.Max(tiers, 1), EFBOOJGNKOH = (uint)paid,
        MaxScore = (uint)max, LLEPGPKGBGM = (uint)max, FMCPHDJEIDC = (uint)max
    };

    private IEnumerable<IODAFIBPAGM> SavedMaps() => _data.Maps.OrderBy(map => map.Key)
        .Select(map => IODAFIBPAGM.Parser.ParseFrom(Convert.FromBase64String(map.Value)));

    public GDGEIAHNDAD Logistics()
    {
        var info = new GDGEIAHNDAD();
        info.IFOKHMFNNNF.AddRange(Shops().Select(id => (uint)id));
        foreach (var (map, layer) in Maps())
        {
            info.OELPOFLBMIE.Add(new JEEHGNIBIFE { MapId = (uint)map, APNAFLBGENA = (uint)layer });
            info.ALOOPKCJFEA.Add(Score(map, Tiers(layer), _data.PaidTiers.GetValueOrDefault(map),
                _data.MaxScores.GetValueOrDefault(map)));
        }

        info.CFNKOBKJKNK.AddRange(SavedMaps());
        return info;
    }

    public GetSaveLogisticsMapScRsp SavedMapsRsp()
    {
        var rsp = new GetSaveLogisticsMapScRsp();
        rsp.CFNKOBKJKNK.AddRange(SavedMaps());
        return rsp;
    }

    public GetAlleyInfoScRsp Query()
    {
        var rsp = new GetAlleyInfoScRsp
        {
            CurFund = (uint)_data.Funds, Level = (uint)_data.PrestigeLevel, HAMAOOBGMLO = Orders(),
            NFJKAILEFAD = Logistics(), EEAACLBJODA = new PICDJHEPJLC()
        };
        rsp.KENFKICLMGJ.AddRange(_data.TakenPrestige.Select(level => (uint)level));
        rsp.LAANLLFBLDP.AddRange(_data.ClaimedEvents.Select(id => (uint)id));
        foreach (var rule in Rules.Events)
        {
            var state = State(rule);
            _sentStates[rule.Id] = state;
            if (state != AlleyEventState.AlleyStateNone) rsp.PMIFFBHOOOO.Add(Event(rule.Id, state));
        }

        return rsp;
    }

    private async ValueTask Send(int cmdId, IMessage message) =>
        await Player.SendPacket(BasePacket.Create(cmdId, message));

    private ValueTask SendOrders() =>
        Send(CmdIds.AlleyOrderChangedScNotify, new AlleyOrderChangedScNotify { NGKPDFJBNMF = Orders() });

    private ValueTask SendEvent(int id, AlleyEventState state)
    {
        _sentStates[id] = state;
        return Send(CmdIds.AlleyEventChangeNotify, new AlleyEventChangeNotify { OOOACLEFDGM = Event(id, state) });
    }

    #endregion

    #region Funds and missions

    private async ValueTask SetFunds(int delta)
    {
        _data.Funds = (int)Math.Clamp((long)_data.Funds + delta, 0, FundsCap);
        Save();
        await Send(CmdIds.AlleyFundsScNotify, new AlleyFundsScNotify { CurFund = (uint)_data.Funds });
    }

    private async ValueTask CheckFundSteps()
    {
        if (Player.MissionManager is { } missions) await missions.HandleFinishType(MissionFinishTypeEnum.ItemNum);
    }

    public async ValueTask ChangeFunds(int delta)
    {
        await SetFunds(delta);
        await CheckFundSteps();
    }

    /// <summary>Pushes what an alley mission changed, and accepts the side missions no client request asks for.</summary>
    public async ValueTask OnMissionFinished(int subMissionId)
    {
        var main = subMissionId / 100;
        if (main != 1021702 && main is < 8003200 or > 8003299) return;
        if (!Finished(main))
        {
            await SendChangedEvents();
            return;
        }

        // The two special-order side missions open with the second stage of special orders.
        if (main == 8003220)
        {
            await Accept(8003278);
            await Accept(8003279);
        }

        await Send(CmdIds.LogisticsInfoScNotify, new LogisticsInfoScNotify { NFJKAILEFAD = Logistics() });
        await SendOrders();
        await SendChangedEvents();
    }

    private async ValueTask SendChangedEvents()
    {
        foreach (var rule in Rules.Events)
        {
            var state = State(rule);
            if (state != AlleyEventState.AlleyStateNone && _sentStates.GetValueOrDefault(rule.Id) != state)
                await SendEvent(rule.Id, state);
        }
    }

    private async ValueTask<bool> Accept(int main)
    {
        if (Player.MissionManager is not { } missions ||
            missions.GetMainMissionStatus(main) != MissionPhaseEnum.None ||
            !GameData.MainMissionData.ContainsKey(main)) return false;
        await missions.AcceptMainMission(main);
        return true;
    }

    #endregion

    #region Shipments

    private static bool Fills(AlleyOrderRule order, AlleyPlacingShip ship) => order.Content.All(need =>
        ship.GoodsList.Count(goods => goods.GoodsId == need.Goods) >= need.Count);

    private static AlleyGoodsRule? Goods(uint id) => Rules.Goods.FirstOrDefault(goods => goods.Id == id);

    private static bool Meets(AlleyEffectRule condition, AlleyPlacingShip ship) => condition.Type switch
    {
        "ProfitGreater" => ship.GoodsList.Sum(goods => Goods(goods.GoodsId)?.Profit ?? 0) >= condition.Param1,
        "GoodsNumGreater" => ship.GoodsList.Count >= condition.Param1,
        "SpecifiedTypeGoodsNumGreater" =>
            ship.GoodsList.Count(goods => Goods(goods.GoodsId)?.Type == condition.Param2) >= condition.Param1,
        // Free anchors need the model geometry, which the request does not carry.
        "RemainAnchorLessOrEqual" => true,
        _ => false
    };

    public async ValueTask<AlleyPlacingGameScRsp> Ship(AlleyPlacingGameCsReq req)
    {
        var rsp = new AlleyPlacingGameScRsp { Retcode = (uint)Retcode.RetFail };
        var ship = req.GPOMFKNHCPB;
        if (ship == null || ship.GoodsList.Count is 0 or > 500 || ship.GoodsList.Any(g => Goods(g.GoodsId) == null))
            return rsp;

        await _operations.WaitAsync();
        try
        {
            var special = (int)req.CAAHDGFMNNO;
            var goodsProfit = ship.GoodsList.Sum(goods => Goods(goods.GoodsId)!.Profit);
            var orderProfit = 0;
            var order = 0;
            if (special > 0)
            {
                var rule = OpenSpecialOrders().FirstOrDefault(o => o.Id == special);
                if (rule == null || _data.DoneSpecialOrders.Contains(special) ||
                    !rule.Conditions.All(c => Meets(c, ship))) return rsp;
                _data.DoneSpecialOrders.Add(special);
                if (rule.Reward > 0) await Player.InventoryManager!.HandleReward(rule.Reward, true);
                rsp.AJBEOCIEPKP = (uint)special;
            }
            else
            {
                order = CurrentOrder();
                var rule = Rules.Orders.FirstOrDefault(o => o.Id == order);
                if (rule == null || !Fills(rule, ship)) return rsp;
                orderProfit = rule.Profit > 0
                    ? rule.Profit
                    : rule.Content.Sum(c => c.Count * (Goods((uint)c.Goods)?.Profit ?? 0)) * 3;
                if (!_data.DoneOrders.Contains(order)) _data.DoneOrders.Add(order);
                _data.ShippedOrders++;
                _data.LastOrder = order;
                _data.CurrentOrder = 0;
                rsp.CIBNBDLMEIC = (uint)order;
            }

            var earned = Math.Min(goodsProfit + orderProfit, FundsCap - _data.Funds);
            rsp.Retcode = 0;
            rsp.BIJPMOBEIJC = (uint)goodsProfit;
            rsp.LFMHGMJELEE = (uint)orderProfit;
            rsp.JKBINMNFPKK = (uint)earned;
            // The result screen reads funds, the next order and the event when it opens: push them first.
            await SetFunds(earned);
            await SendOrders();

            foreach (var rule in Rules.Events.Where(e => order > 0 && e.TriggerOrder == order))
                if (await Accept(rule.Start))
                {
                    rsp.EventId = (uint)rule.Id;
                    await SendEvent(rule.Id, AlleyEventState.AlleyEventDoing);
                }
        }
        finally
        {
            _operations.Release();
        }

        return rsp;
    }

    /// <summary>Mission progress for an accepted shipment, raised after its response was sent.</summary>
    public async ValueTask AdvanceShipmentSteps(bool special)
    {
        var missions = Player.MissionManager!;
        if (special) await missions.HandleFinishType(MissionFinishTypeEnum.AlleySpecialOrderFinishById);
        else
            await missions.HandleFinishType(MissionFinishTypeEnum.AlleyNormalOrderFinish,
                new MissionCountEvent(MissionFinishTypeEnum.AlleyNormalOrderFinish));
        await CheckFundSteps();
    }

    public bool ShipRaidOrder(int orderId, AlleyPlacingShip? ship)
    {
        var rule = Rules.RaidOrders.FirstOrDefault(order => order.Id == orderId);
        if (rule == null || ship == null || !Fills(rule, ship)) return false;
        if (!_data.DoneRaidOrders.Contains(orderId))
        {
            _data.DoneRaidOrders.Add(orderId);
            Save();
        }

        return true;
    }

    #endregion

    #region Logistics

    public async ValueTask<(LogisticsGameScRsp Response, List<int> Linked)> SubmitMap(LogisticsGameCsReq req)
    {
        var rsp = new LogisticsGameScRsp { Retcode = (uint)Retcode.RetFail, CNCJKGEDEII = req.CNCJKGEDEII };
        List<int> linked = [];
        if (req.MDNBOBFGKFN.Count != 1) return (rsp, linked);
        var map = req.MDNBOBFGKFN[0];
        var mapId = (int)map.MapId;

        await _operations.WaitAsync();
        try
        {
            var unlocked = Maps().Where(m => m.Map == mapId).ToList();
            if (unlocked.Count == 0 || Grid(mapId) is not { } grid) return (rsp, linked);
            var shops = Shops();
            var docks = grid.Docks.Where(d => d.Unlock.All(Passes)).Select(d => (d.X, d.Y)).ToHashSet();
            var buffs = grid.Buffs
                .Where(b => b.Unlock.All(Passes) && !(b.Remove.Count > 0 && b.Remove.All(Passes)))
                .GroupBy(b => (b.X, b.Y))
                .ToDictionary(g => g.Key, g => Rules.Buffs.GetValueOrDefault(g.First().Grid));

            var score = 0;
            foreach (var line in map.JNGNGMJCAAI)
            {
                var shop = (int)line.ShopId;
                var cells = AlleyRoute.Cells(line);
                if (!shops.Contains(shop) || linked.Contains(shop) || cells.Count < 2 || !docks.Contains(cells[^1]))
                    continue;
                linked.Add(shop);
                score += AlleyRoute.Energy(cells, Rules.ShopEnergy.GetValueOrDefault(shop),
                    (x, y) => buffs.GetValueOrDefault((x, y)));
            }

            if (linked.Count == 0) return (rsp, linked);

            var layer = unlocked[^1].Layer;
            var tiers = Tiers(layer);
            var previous = _data.MaxScores.GetValueOrDefault(mapId);
            var max = Math.Max(previous, score);
            var paid = _data.PaidTiers.GetValueOrDefault(mapId);
            var rows = Rules.MapRewards.Where(r => r.Layer == layer).OrderBy(r => r.Score).ToList();

            var reward = new ItemList();
            while (paid < Math.Min(tiers, rows.Count) && max >= rows[paid].Score)
            {
                var items = await Player.InventoryManager!.HandleReward(rows[paid].Reward, true);
                reward.ItemList_.AddRange(items.Select(item => item.ToProto()));
                paid++;
            }

            _data.Maps[mapId] = Convert.ToBase64String(map.ToByteArray());
            _data.MaxScores[mapId] = max;
            _data.PaidTiers[mapId] = paid;
            Save();

            var result = Score(mapId, tiers, paid, max);
            result.LLEPGPKGBGM = (uint)previous;
            result.FMCPHDJEIDC = (uint)score;
            result.Reward = reward;
            rsp.ALOOPKCJFEA.Add(result);
            rsp.Retcode = 0;
        }
        finally
        {
            _operations.Release();
        }

        return (rsp, linked);
    }

    #endregion

    #region Prestige and event rewards

    public async ValueTask<bool> LevelUpPrestige()
    {
        await _operations.WaitAsync();
        try
        {
            var next = Rules.Prestige.FirstOrDefault(p => p.Level == _data.PrestigeLevel + 1);
            var inventory = Player.InventoryManager!;
            if (next == null || inventory.GetRemovableCount(PrestigeItemId) < next.Cost) return false;
            await inventory.RemoveItem(PrestigeItemId, next.Cost);
            _data.PrestigeLevel = next.Level;
            Save();
            return true;
        }
        finally
        {
            _operations.Release();
        }
    }

    public async ValueTask<ItemList?> TakePrestigeReward(int level)
    {
        await _operations.WaitAsync();
        try
        {
            var rule = Rules.Prestige.FirstOrDefault(p => p.Level == level);
            if (rule == null || level > _data.PrestigeLevel || _data.TakenPrestige.Contains(level)) return null;
            _data.TakenPrestige.Add(level);
            Save();
            return await Grant(rule.Reward);
        }
        finally
        {
            _operations.Release();
        }
    }

    public async ValueTask<ItemList?> TakeEventReward(int eventId)
    {
        ItemList reward;
        await _operations.WaitAsync();
        try
        {
            var rule = Rules.Events.FirstOrDefault(e => e.Id == eventId);
            if (rule == null || State(rule) != AlleyEventState.AlleyEventFinish) return null;
            _data.ClaimedEvents.Add(eventId);
            Save();
            reward = await Grant(rule.Reward);
        }
        finally
        {
            _operations.Release();
        }

        _sentStates[eventId] = AlleyEventState.AlleyEventRewarded;
        await Send(CmdIds.AlleyEventChangeNotify, new AlleyEventChangeNotify
        {
            OOOACLEFDGM = Event(eventId, AlleyEventState.AlleyEventRewarded), KHANHNFACLN = (uint)eventId
        });
        return reward;
    }

    private async ValueTask<ItemList> Grant(int rewardId)
    {
        var list = new ItemList();
        if (rewardId <= 0) return list;
        List<ItemData> items = await Player.InventoryManager!.HandleReward(rewardId);
        list.ItemList_.AddRange(items.Select(item => item.ToProto()));
        return list;
    }

    #endregion
}
