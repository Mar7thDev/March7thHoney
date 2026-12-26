using March7thHoney.GameServer.Game.Activity.AetherDivide;
using March7thHoney.GameServer.Server.Packet.Send.AetherDivide;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.AetherDivide;

[Opcode(CmdIds.GetAetherDivideInfoCsReq)]
public sealed class HandlerGetAetherDivideInfo : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        await connection.SendPacket(AetherPackets.Query(manager, await manager.Query()));
    }
}

[Opcode(CmdIds.GetAetherDivideChallengeInfoCsReq)]
public sealed class HandlerGetAetherDivideChallengeInfo : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var state = await player.GetComponent<AetherDivideManager>().Query();
        await connection.SendPacket(AetherPackets.Challenges(state));
    }
}

[Opcode(CmdIds.SetAetherDivideLineUpCsReq)]
public sealed class HandlerSetAetherDivideLineUp : Handler<SetAetherDivideLineUpCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SetAetherDivideLineUpCsReq req)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        var rc = req.Lineup == null ? Retcode.RetAetherDivideLineupInvalid :
            manager.SetTeam(req.Lineup.Slot, req.Lineup.AJHCCDONNEK);
        var rsp = new SetAetherDivideLineUpScRsp { Retcode = (uint)rc };
        if (req.Lineup != null && rc == Retcode.RetSucc)
            rsp.Lineup = AetherPackets.Team(manager.State, (int)req.Lineup.Slot);
        await connection.SendPacket(BasePacket.Create(CmdIds.SetAetherDivideLineUpScRsp, rsp));
    }
}

[Opcode(CmdIds.SwitchAetherDivideLineUpSlotCsReq)]
public sealed class HandlerSwitchAetherDivideLineUpSlot : Handler<SwitchAetherDivideLineUpSlotCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwitchAetherDivideLineUpSlotCsReq req)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        var rc = manager.Select(req.FDKFIOLMPHA);
        await connection.SendPacket(BasePacket.Create(CmdIds.SwitchAetherDivideLineUpSlotScRsp,
            new SwitchAetherDivideLineUpSlotScRsp { Retcode = (uint)rc, FDKFIOLMPHA = (uint)manager.State.CurrentSlot }));
    }
}

[Opcode(CmdIds.AetherDivideSpiritExpUpCsReq)]
public sealed class HandlerAetherDivideSpiritExpUp : Handler<AetherDivideSpiritExpUpCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, AetherDivideSpiritExpUpCsReq req)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        var (rc, spirit) = await manager.Train((int)req.APGDJGPGGMO, req.FHAEENDPAAG, req.NCAOMBHCGNA);
        var rsp = new AetherDivideSpiritExpUpScRsp { Retcode = (uint)rc };
        if (spirit != null) rsp.IAGNGEGKDOL = AetherPackets.Spirit(manager, spirit);
        await connection.SendPacket(BasePacket.Create(CmdIds.AetherDivideSpiritExpUpScRsp, rsp));
    }
}

[Opcode(CmdIds.EquipAetherDividePassiveSkillCsReq)]
public sealed class HandlerEquipAetherDividePassiveSkill : Handler<EquipAetherDividePassiveSkillCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EquipAetherDividePassiveSkillCsReq req)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        var (rc, spirit, item) = manager.Equip((int)req.APGDJGPGGMO, (int)req.Slot, (int)req.ItemId);
        var rsp = new EquipSkillCoreScRsp { Retcode = (uint)rc };
        if (spirit != null)
        {
            rsp.IAGNGEGKDOL = AetherPackets.Spirit(manager, spirit);
            rsp.LCCMCPMCLFH = AetherPackets.Chip(manager, item);
        }
        await connection.SendPacket(BasePacket.Create(CmdIds.EquipSkillCoreScRsp, rsp));
    }
}

[Opcode(CmdIds.TakeOffSkillCoreCsReq)]
public sealed class HandlerTakeOffSkillCore : Handler<TakeOffSkillCoreCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakeOffSkillCoreCsReq req)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        var (rc, spirit, item) = manager.Equip((int)req.APGDJGPGGMO, (int)req.Slot, null);
        var rsp = new TakeOffSkillCoreScRsp { Retcode = (uint)rc };
        if (spirit != null)
        {
            rsp.IAGNGEGKDOL = AetherPackets.Spirit(manager, spirit);
            rsp.LCCMCPMCLFH = AetherPackets.Chip(manager, item);
        }
        await connection.SendPacket(BasePacket.Create(CmdIds.TakeOffSkillCoreScRsp, rsp));
    }
}

[Opcode(CmdIds.StartAetherDivideChallengeBattleCsReq)]
public sealed class HandlerStartAetherDivideChallengeBattle : Handler<StartAetherDivideChallengeBattleCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, StartAetherDivideChallengeBattleCsReq req)
    {
        var (rc, match) = player.GetComponent<AetherDivideManager>().Challenge((int)req.ChallengeId, (int)req.FDKFIOLMPHA);
        var reply = new StartAetherDivideChallengeBattleScRsp { Retcode = (uint)rc };
        if (match != null) reply.BattleInfo = AetherPackets.Battle(match);
        await connection.SendPacket(BasePacket.Create(CmdIds.StartAetherDivideChallengeBattleScRsp, reply));
    }
}

[Opcode(CmdIds.StartAetherDivideStageBattleCsReq)]
public sealed class HandlerStartAetherDivideStageBattle : Handler<StartAetherDivideStageBattleCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, StartAetherDivideStageBattleCsReq req)
    {
        var (rc, match) = player.GetComponent<AetherDivideManager>().Stage((int)req.EventId);
        var reply = new StartAetherDivideStageBattleScRsp { Retcode = (uint)rc };
        if (match != null) reply.BattleInfo = AetherPackets.Battle(match);
        await connection.SendPacket(BasePacket.Create(CmdIds.StartAetherDivideStageBattleScRsp, reply));
    }
}

[Opcode(CmdIds.StartAetherDivideSceneBattleCsReq)]
public sealed class HandlerStartAetherDivideSceneBattle : Handler<StartAetherDivideSceneBattleCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, StartAetherDivideSceneBattleCsReq req)
    {
        var (rc, match) = player.GetComponent<AetherDivideManager>().Attack(req);
        var reply = new StartAetherDivideSceneBattleScRsp { Retcode = (uint)rc, CastEntityId = req.CastEntityId };
        if (match != null) reply.BattleInfo = AetherPackets.Battle(match);
        await connection.SendPacket(BasePacket.Create(CmdIds.StartAetherDivideSceneBattleScRsp, reply));
    }
}

[Opcode(CmdIds.AetherDivideTakeChallengeRewardCsReq)]
public sealed class HandlerAetherDivideTakeChallengeReward : Handler<AetherDivideTakeChallengeRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, AetherDivideTakeChallengeRewardCsReq req)
    {
        var (rc, items) = await player.GetComponent<AetherDivideManager>().Claim((int)req.GroupId);
        var reply = new AetherDivideTakeChallengeRewardScRsp
        {
            Retcode = (uint)rc, GroupId = req.GroupId, Reward = new ItemList { ItemList_ = { items.Select(i => i.ToProto()) } }
        };
        await connection.SendPacket(BasePacket.Create(CmdIds.AetherDivideTakeChallengeRewardScRsp, reply));
    }
}

[Opcode(CmdIds.AetherDivideRefreshEndlessCsReq)]
public sealed class HandlerAetherDivideRefreshEndless : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<AetherDivideManager>();
        var rc = await manager.NextOpponent(true);
        var reply = new AetherDivideRefreshEndlessScRsp { Retcode = (uint)rc, JAOAHONIBJI = (uint)manager.State.EndlessMission };
        await connection.SendPacket(BasePacket.Create(CmdIds.AetherDivideRefreshEndlessScRsp, reply));
    }
}

[Opcode(CmdIds.LeaveAetherDivideSceneCsReq)]
public sealed class HandlerLeaveAetherDivideScene : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var rc = await player.GetComponent<AetherDivideManager>().LeaveGym();
        await connection.SendPacket(BasePacket.Create(CmdIds.LeaveAetherDivideSceneScRsp,
            new LeaveAetherDivideSceneScRsp { Retcode = (uint)rc }));
    }
}
