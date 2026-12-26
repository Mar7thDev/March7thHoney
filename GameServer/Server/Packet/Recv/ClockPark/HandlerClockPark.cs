using Google.Protobuf;
using March7thHoney.GameServer.Game.Activity.ClockPark;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.ClockPark;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.ClockPark;

/// <summary>A script has one current wait state. Account for any reward before handling another request.</summary>
public abstract class ClockParkHandler<T> : Handler<T> where T : IMessage<T>, new()
{
    protected sealed override async Task OnHandle(Connection connection, PlayerInstance player, T request)
    {
        var manager = player.GetComponent<ClockParkManager>();
        await manager.Requests.WaitAsync();
        try
        {
            var before = manager.Data.Progress;
            await Handle(connection, manager, request);
            await manager.NotifyObjectives(before);
        }
        finally
        {
            manager.Requests.Release();
        }
    }

    protected abstract Task Handle(Connection connection, ClockParkManager manager, T request);
}

[Opcode(CmdIds.ClockParkGetInfoCsReq)]
public sealed class HandlerClockParkGetInfoCsReq : ClockParkHandler<ClockParkGetInfoCsReq>
{
    protected override Task Handle(Connection connection, ClockParkManager manager, ClockParkGetInfoCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.ClockParkGetInfoScRsp, manager.GetInfo()));
}

[Opcode(CmdIds.ClockParkStartScriptCsReq)]
public sealed class HandlerClockParkStartScriptCsReq : ClockParkHandler<ClockParkStartScriptCsReq>
{
    protected override Task Handle(Connection connection, ClockParkManager manager, ClockParkStartScriptCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.ClockParkStartScriptScRsp,
            new ClockParkStartScriptScRsp { ScriptId = request.ScriptId, Retcode = (uint)manager.Start(request) }));
}

[Opcode(CmdIds.ClockParkGetOngoingScriptInfoCsReq)]
public sealed class HandlerClockParkGetOngoingScriptInfoCsReq : ClockParkHandler<ClockParkGetOngoingScriptInfoCsReq>
{
    protected override Task Handle(Connection connection, ClockParkManager manager, ClockParkGetOngoingScriptInfoCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.ClockParkGetOngoingScriptInfoScRsp, manager.GetOngoing()));
}

[Opcode(CmdIds.ClockParkHandleWaitOperationCsReq)]
public sealed class HandlerClockParkHandleWaitOperationCsReq : ClockParkHandler<ClockParkHandleWaitOperationCsReq>
{
    protected override async Task Handle(Connection connection, ClockParkManager manager,
        ClockParkHandleWaitOperationCsReq request)
    {
        var step = await manager.Act(request);
        await connection.SendPacket(new PacketClockParkHandleWaitOperationScRsp(request.JGPHDBDHKKO, step));
        if (step.Settlement != null)
            await connection.SendPacket(new PacketClockParkFinishScriptScNotify(step.Settlement));
    }
}

[Opcode(CmdIds.ClockParkQuitScriptCsReq)]
public sealed class HandlerClockParkQuitScriptCsReq : ClockParkHandler<ClockParkQuitScriptCsReq>
{
    protected override async Task Handle(Connection connection, ClockParkManager manager, ClockParkQuitScriptCsReq request)
    {
        var step = await manager.Quit(request);
        await connection.SendPacket(BasePacket.Create(CmdIds.ClockParkQuitScriptScRsp,
            new ClockParkQuitScriptScRsp { Retcode = (uint)step.Code }));
        if (step.Settlement != null)
            await connection.SendPacket(new PacketClockParkFinishScriptScNotify(step.Settlement));
    }
}

[Opcode(CmdIds.ClockParkUseBuffCsReq)]
public sealed class HandlerClockParkUseBuffCsReq : ClockParkHandler<ClockParkUseBuffCsReq>
{
    protected override Task Handle(Connection connection, ClockParkManager manager, ClockParkUseBuffCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.ClockParkUseBuffScRsp, manager.UseBuff(request)));
}

[Opcode(CmdIds.ClockParkUnlockTalentCsReq)]
public sealed class HandlerClockParkUnlockTalentCsReq : ClockParkHandler<ClockParkUnlockTalentCsReq>
{
    // All TalentCanBeUsed lists are empty in OSBETAWin4.8.51. There is no cost or effect to apply.
    protected override Task Handle(Connection connection, ClockParkManager manager, ClockParkUnlockTalentCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.ClockParkUnlockTalentScRsp,
            new ClockParkUnlockTalentScRsp { CKHCLKOALKE = request.CKHCLKOALKE,
                Retcode = (uint)Retcode.RetClockParkConfigError }));
}
