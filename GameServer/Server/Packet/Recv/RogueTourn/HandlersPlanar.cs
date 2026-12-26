using March7thHoney.GameServer.Game.RogueTourn;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.RogueTourn;

// 4.8.51 RogueTournModule passes ID, difficulty, archive slot and challenge count to
// RogueTournRelicCocoonCollection.SetBattleCocoonData in that order.
[Opcode(CmdIds.RogueTournEnterRogueCocoonSceneCsReq)]
public sealed class HandlerRogueTournEnterRogueCocoonSceneCsReq : Handler<RogueTournEnterRogueCocoonSceneCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, RogueTournEnterRogueCocoonSceneCsReq req)
    {
        var rc = player.RogueTournManager is { } manager
            ? await manager.EnterPlanar((int)req.NBLMAGLGCGN, (int)req.Difficulty, (int)req.DCNNFJLABPL,
                (int)req.HECCOBFBJFI, req.AvatarList)
            : Retcode.RetRogueStatusNotMatch;
        var reply = new RogueTournEnterRogueCocoonSceneScRsp { Retcode = (uint)rc };
        if (rc == Retcode.RetSucc) reply.IDCMACCPCBH = RogueTournProtoBuilder.BuildEnterInfo(player);
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournEnterRogueCocoonSceneScRsp, reply));
    }
}

[Opcode(CmdIds.RogueTournGetCurRogueCocoonInfoCsReq)]
public sealed class HandlerRogueTournGetCurRogueCocoonInfoCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var reply = new RogueTournGetCurRogueCocoonInfoScRsp();
        if (player.RogueTournManager?.CurrentPlanar is { } state)
        {
            reply.NBLMAGLGCGN = (uint)state.Id;
            reply.Difficulty = (uint)state.Difficulty;
            reply.DCNNFJLABPL = (uint)state.Slot;
            reply.HECCOBFBJFI = (uint)state.Runs;
        }
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournGetCurRogueCocoonInfoScRsp, reply));
    }
}

[Opcode(CmdIds.RogueTournLeaveRogueCocoonSceneCsReq)]
public sealed class HandlerRogueTournLeaveRogueCocoonSceneCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var rc = player.RogueTournManager is { } manager
            ? await manager.LeavePlanar() : Retcode.RetRogueStatusNotMatch;
        var reply = new RogueTournLeaveRogueCocoonSceneScRsp { Retcode = (uint)rc };
        if (rc == Retcode.RetSucc) reply.IDCMACCPCBH = RogueTournProtoBuilder.BuildEnterInfo(player);
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournLeaveRogueCocoonSceneScRsp, reply));
    }
}

[Opcode(CmdIds.RogueTournReEnterRogueCocoonStageCsReq)]
public sealed class HandlerRogueTournReEnterRogueCocoonStageCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var reply = new RogueTournReEnterRogueCocoonStageScRsp { Retcode = (uint)Retcode.RetRogueStatusNotMatch };
        if (player.RogueTournManager is { } manager)
        {
            var (rc, battle) = await manager.StartPlanarCombat(0, true);
            reply.Retcode = (uint)rc;
            if (battle != null) reply.BattleInfo = battle.ToProto();
        }
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournReEnterRogueCocoonStageScRsp, reply));
        if (reply.BattleInfo != null && player.SceneInstance is { } scene) await scene.OnEnterStage();
    }
}

[Opcode(CmdIds.ExchangeRogueRewardKeyCsReq)]
public sealed class HandlerExchangeRogueRewardKey : Handler<ExchangeRogueRewardKeyCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, ExchangeRogueRewardKeyCsReq req)
    {
        var rc = player.InventoryManager is { } inventory && player.BattleInstance == null
            ? await inventory.ExchangeImmersifiers(req.Count) : Retcode.RetRogueStatusNotMatch;
        await connection.SendPacket(BasePacket.Create(CmdIds.ExchangeRogueRewardKeyScRsp,
            new ExchangeRogueRewardKeyScRsp { Retcode = (uint)rc, Count = rc == Retcode.RetSucc ? req.Count : 0 }));
    }
}

[Opcode(CmdIds.RogueTournUseSuperRewardKeyCsReq)]
public sealed class HandlerRogueTournUseSuperRewardKey : Handler<RogueTournUseSuperRewardKeyCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, RogueTournUseSuperRewardKeyCsReq req)
    {
        var reply = new RogueTournUseSuperRewardKeyScRsp
        {
            Retcode = (uint)Retcode.RetRogueStatusNotMatch, DropData = new ItemList(), Reward = new ItemList()
        };
        if (player.RogueTournManager is { } manager)
        {
            var (rc, payout) = await manager.ExtractInstantly((int)req.CocoonId, (int)req.Difficulty, (int)req.Count);
            reply.Retcode = (uint)rc;
            if (payout != null)
            {
                reply.DropData.ItemList_.Add(payout.Drops.Select(item => item.ToProto()));
                reply.Reward.ItemList_.Add(payout.Bonus.Select(item => item.ToProto()));
            }
        }
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournUseSuperRewardKeyScRsp, reply));
    }
}

[Opcode(CmdIds.RogueTournRenameArchiveCsReq)]
public sealed class HandlerRogueTournRenameArchive : Handler<RogueTournRenameArchiveCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, RogueTournRenameArchiveCsReq req)
    {
        var rc = player.RogueTournManager?.ChangeArchive(req.NPHAJEKCBKF, req.Name) ?? Retcode.RetFail;
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournRenameArchiveScRsp,
            new RogueTournRenameArchiveScRsp { Retcode = (uint)rc, NPHAJEKCBKF = req.NPHAJEKCBKF, Name = req.Name }));
    }
}

[Opcode(CmdIds.RogueTournDeleteArchiveCsReq)]
public sealed class HandlerRogueTournDeleteArchive : Handler<RogueTournDeleteArchiveCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, RogueTournDeleteArchiveCsReq req)
    {
        var rc = player.RogueTournManager?.ChangeArchive(req.NPHAJEKCBKF, null) ?? Retcode.RetFail;
        await connection.SendPacket(BasePacket.Create(CmdIds.RogueTournDeleteArchiveScRsp,
            new RogueTournDeleteArchiveScRsp { Retcode = (uint)rc, NPHAJEKCBKF = req.NPHAJEKCBKF }));
    }
}
