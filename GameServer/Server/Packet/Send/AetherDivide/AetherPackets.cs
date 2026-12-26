using March7thHoney.Data;
using March7thHoney.Database.AetherDivide;
using March7thHoney.GameServer.Game.Activity.AetherDivide;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.AetherDivide;

internal static class AetherPackets
{
    internal static SpBarInfo Bar(int spirit, int energy)
    {
        var maximum = Math.Max(0, GameData.AetherDivide.Spirits.GetValueOrDefault(spirit)?.Energy ?? 0);
        return new SpBarInfo { CurSp = (uint)Math.Clamp(energy, 0, maximum), MaxSp = (uint)maximum };
    }

    internal static GHBICGMEFPL Spirit(AetherDivideManager manager, AetherSpirit spirit)
    {
        var row = new GHBICGMEFPL
        {
            APGDJGPGGMO = (uint)spirit.Id, Promotion = (uint)spirit.Level, Exp = (uint)spirit.Exp,
            EKKHLMEKJMK = (uint)manager.Fragments(spirit.Id), SpBar = Bar(spirit.Id, spirit.Energy)
        };
        foreach (var (slot, id) in spirit.Chips.OrderBy(x => x.Key))
            row.LICLEEICAOE.Add(new POPJNEHGMIH { Slot = (uint)slot, ItemId = (uint)id });
        return row;
    }

    internal static DMGDLEHEDFB Chip(AetherDivideManager manager, int id)
    {
        var (count, owner) = manager.Chip(id);
        return new DMGDLEHEDFB { ItemId = (uint)id, Num = (uint)count, JMMCEJOKMMG = (uint)owner };
    }

    internal static OCCAABPFBLF Team(AetherRecord state, int slot)
    {
        var team = new OCCAABPFBLF { Slot = (uint)slot };
        if (state.Teams.TryGetValue(slot, out var members)) team.AJHCCDONNEK.Add(members.Select(id => (uint)id));
        return team;
    }

    internal static BasePacket Lineup(AetherRecord state, int slot) =>
        BasePacket.Create(CmdIds.AetherDivideLineupScNotify, new AetherDivideLineupScNotify { Lineup = Team(state, slot) });

    internal static BasePacket Spirits(AetherDivideManager manager, IEnumerable<AetherSpirit> spirits) =>
        BasePacket.Create(CmdIds.AetherDivideSpiritInfoScNotify,
            new AetherDivideSpiritInfoScNotify { FGBAPJKDFOC = { spirits.Select(s => Spirit(manager, s)) } });

    // AetherDivideModule._OnCmdGetAetherDivideInfoScRsp initializes the trainer and inventory
    // before binding lineups. Slots are 1..6, even when the inactive slots are empty.
    internal static BasePacket Query(AetherDivideManager manager, AetherRecord state)
    {
        var reply = new GetAetherDivideInfoScRsp
        {
            BDNOLFBJBGJ = (uint)state.CurrentSlot, FOCACJHLKDB = (uint)(1 + state.Badges.Length),
            JAOAHONIBJI = (uint)state.EndlessMission
        };
        foreach (var spirit in state.Spirits.Values) reply.CCHDKJMFNEP.Add(Spirit(manager, spirit));
        foreach (var item in state.KnownChips) reply.SkillList.Add(Chip(manager, item));
        for (var slot = 1; slot <= 6; slot++) reply.LineupList.Add(Team(state, slot));
        return BasePacket.Create(CmdIds.GetAetherDivideInfoScRsp, reply);
    }

    internal static BasePacket Challenges(AetherRecord state) => BasePacket.Create(CmdIds.GetAetherDivideChallengeInfoScRsp,
        new GetAetherDivideChallengeInfoScRsp
        {
            DIGFECBHCPP = (uint)state.LastChallengeSlot, OHJHICLJABM = { state.Completed.Select(id => (uint)id) },
            NADKCDEOIHJ = { state.Claimed.Select(id => (uint)id) }
        });

    internal static AetherDivideBattleInfo Battle(AetherEncounter encounter)
    {
        var battle = encounter.Instance;
        var result = new AetherDivideBattleInfo
        {
            StageId = (uint)battle.StageId, BattleId = (uint)battle.BattleId, LogicRandomSeed = encounter.Seed
        };
        foreach (var row in battle.Stages)
            result.MonsterWaveList.Add(row.ToProto());
        foreach (var (index, spirit) in encounter.Team)
        {
            var avatar = new AetherAvatarInfo
            {
                Id = (uint)spirit.Id, Index = (uint)index, Promotion = (uint)spirit.Level,
                SpBar = Bar(spirit.Id, spirit.Energy),
                AGBMHEMIAIH = (AABGIFAEEEK)(encounter.Trial ? 2 : 1)
            };
            avatar.LICLEEICAOE.Add(spirit.Chips.OrderBy(c => c.Key).Select(c => (uint)c.Value));
            result.BattleAvatarList.Add(avatar);
        }
        return result;
    }

    internal static BasePacket Settle(PVEBattleResultCsReq request, AetherEncounter encounter,
        IEnumerable<March7thHoney.Database.Inventory.ItemData> drops) => BasePacket.Create(CmdIds.PVEBattleResultScRsp,
        new PVEBattleResultScRsp
        {
            EndStatus = request.EndStatus, BattleId = (uint)encounter.Instance.BattleId,
            StageId = (uint)encounter.Instance.StageId, EventId = (uint)encounter.Instance.EventId,
            CheckIdentical = true, DropData = new ItemList { ItemList_ = { drops.Select(item => item.ToProto()) } },
            MultipleDropData = new ItemList(), ItemListUnk1 = new ItemList(), ItemListUnk2 = new ItemList()
        });
}
