using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.TarotBook;
using March7thHoney.GameServer.Server.Packet.Send.TarotBook;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.TarotBook;

[Opcode(CmdIds.TarotBookGetDataCsReq)]
public sealed class HandlerTarotBookGetData : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookGetDataScRsp,
            TarotBookPackets.Query(player.GetComponent<TarotBookManager>())));
    }
}

[Opcode(CmdIds.TarotBookOpenPackCsReq)]
public sealed class HandlerTarotBookOpenPack : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<TarotBookManager>();
        var (result, book, granted) = manager.Open(false);
        if (result == Retcode.RetSucc) await manager.Advance(MissionFinishTypeEnum.TarotBookOpenPackCnt);
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookOpenPackScRsp,
            TarotBookPackets.Open(manager, result, book, granted)));
    }
}

[Opcode(CmdIds.TarotBookMultiOpenPackAndUnlockStoryCsReq)]
public sealed class HandlerTarotBookMultiOpenPackAndUnlockStory : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<TarotBookManager>();
        var (result, book, unlocked) = manager.Open(true);
        if (result == Retcode.RetSucc)
            await manager.Advance(MissionFinishTypeEnum.TarotBookOpenPackCnt,
                MissionFinishTypeEnum.TarotBookUnlockGivenStoryCnt,
                MissionFinishTypeEnum.TarotBookUnlockGivenCharacterStoryCnt);
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookMultiOpenPackAndUnlockStoryScRsp,
            TarotBookPackets.Bulk(manager, result, book, unlocked)));
    }
}

[Opcode(CmdIds.TarotBookUnlockStoryCsReq)]
public sealed class HandlerTarotBookUnlockStory : Handler<TarotBookUnlockStoryCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TarotBookUnlockStoryCsReq req)
    {
        var manager = player.GetComponent<TarotBookManager>();
        var ids = req.OCFCIANNKKI.ToArray();
        var (result, book) = manager.Unlock(ids);
        if (result == Retcode.RetSucc)
            await manager.Advance(MissionFinishTypeEnum.TarotBookUnlockGivenStoryCnt,
                MissionFinishTypeEnum.TarotBookUnlockGivenCharacterStoryCnt);
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookUnlockStoryScRsp,
            TarotBookPackets.Unlock(result, book, ids)));
    }
}

[Opcode(CmdIds.TarotBookFinishStoryCsReq)]
public sealed class HandlerTarotBookFinishStory : Handler<TarotBookFinishStoryCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TarotBookFinishStoryCsReq req)
    {
        var manager = player.GetComponent<TarotBookManager>();
        var (result, book) = manager.Read(req.LNAHJENGELA);
        if (result == Retcode.RetSucc)
            await manager.Advance(MissionFinishTypeEnum.TarotBookFinishGivenStoryCnt,
                MissionFinishTypeEnum.TarotBookFinishStoryCnt);
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookFinishStoryScRsp,
            TarotBookPackets.Read(result, book, req.LNAHJENGELA)));
    }
}

[Opcode(CmdIds.TarotBookUnlockInteractionCsReq)]
public sealed class HandlerTarotBookUnlockInteraction : Handler<TarotBookUnlockInteractionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TarotBookUnlockInteractionCsReq req)
    {
        var (result, added) = player.GetComponent<TarotBookManager>().UnlockInteractions(req.FEEGJLAMKLJ.ToArray());
        var rsp = new TarotBookUnlockInteractionScRsp { Retcode = (uint)result };
        rsp.CLNOMEFFHKG.AddRange(added);
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookUnlockInteractionScRsp, rsp));
    }
}

[Opcode(CmdIds.TarotBookFinishInteractionCsReq)]
public sealed class HandlerTarotBookFinishInteraction : Handler<TarotBookFinishInteractionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TarotBookFinishInteractionCsReq req)
    {
        var manager = player.GetComponent<TarotBookManager>();
        var result = manager.FinishInteraction(req.INJAGFDOFEJ);
        if (result == Retcode.RetSucc) await manager.Advance(MissionFinishTypeEnum.TarotBookFinishInteraction);
        await connection.SendPacket(BasePacket.Create(CmdIds.TarotBookFinishInteractionScRsp,
            new TarotBookFinishInteractionScRsp { Retcode = (uint)result, INJAGFDOFEJ = req.INJAGFDOFEJ }));
    }
}
