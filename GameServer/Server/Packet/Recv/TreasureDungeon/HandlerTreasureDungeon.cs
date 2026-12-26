using Google.Protobuf;
using March7thHoney.GameServer.Game.Activity.TreasureDungeon;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.TreasureDungeon;

public abstract class TreasureDungeonHandler<T> : Handler<T> where T : IMessage<T>, new()
{
    protected sealed override async Task OnHandle(Connection connection, PlayerInstance player, T request)
    {
        var manager = player.GetComponent<TreasureDungeonManager>();
        await manager.Requests.WaitAsync();
        try
        {
            await Handle(connection, manager, request);
        }
        finally
        {
            manager.Requests.Release();
        }
    }

    protected abstract Task Handle(Connection connection, TreasureDungeonManager manager, T request);
}

[Opcode(CmdIds.EnterTreasureDungeonCsReq)]
public sealed class HandlerEnterTreasureDungeonCsReq : TreasureDungeonHandler<EnterTreasureDungeonCsReq>
{
    protected override Task Handle(Connection connection, TreasureDungeonManager manager, EnterTreasureDungeonCsReq request)
    {
        var result = manager.Enter(request);
        return connection.SendPacket(BasePacket.Create(CmdIds.EnterTreasureDungeonScRsp,
            new EnterTreasureDungeonScRsp { Retcode = (uint)result.Code, IMHNGDFGJJA = result.Level }));
    }
}

[Opcode(CmdIds.OpenTreasureDungeonGridCsReq)]
public sealed class HandlerOpenTreasureDungeonGridCsReq : TreasureDungeonHandler<OpenTreasureDungeonGridCsReq>
{
    protected override async Task Handle(Connection connection, TreasureDungeonManager manager,
        OpenTreasureDungeonGridCsReq request)
    {
        var result = manager.Flip(request);
        await connection.SendPacket(BasePacket.Create(CmdIds.OpenTreasureDungeonGridScRsp,
            new OpenTreasureDungeonGridScRsp { Retcode = (uint)result.Code, IMHNGDFGJJA = result.Level }));
        await manager.Report(result);
    }
}

[Opcode(CmdIds.InteractTreasureDungeonGridCsReq)]
public sealed class HandlerInteractTreasureDungeonGridCsReq : TreasureDungeonHandler<InteractTreasureDungeonGridCsReq>
{
    protected override async Task Handle(Connection connection, TreasureDungeonManager manager,
        InteractTreasureDungeonGridCsReq request)
    {
        var result = manager.Interact(request);
        await connection.SendPacket(BasePacket.Create(CmdIds.InteractTreasureDungeonGridScRsp,
            new InteractTreasureDungeonGridScRsp { Retcode = (uint)result.Code, IMHNGDFGJJA = result.Level }));
        await manager.Report(result);
    }
}

[Opcode(CmdIds.UseTreasureDungeonItemCsReq)]
public sealed class HandlerUseTreasureDungeonItemCsReq : TreasureDungeonHandler<UseTreasureDungeonItemCsReq>
{
    protected override async Task Handle(Connection connection, TreasureDungeonManager manager,
        UseTreasureDungeonItemCsReq request)
    {
        var result = manager.Use(request);
        await connection.SendPacket(BasePacket.Create(CmdIds.UseTreasureDungeonItemScRsp,
            new UseTreasureDungeonItemScRsp { Retcode = (uint)result.Code, IMHNGDFGJJA = result.Level }));
        await manager.Report(result);
    }
}

[Opcode(CmdIds.FightTreasureDungeonMonsterCsReq)]
public sealed class HandlerFightTreasureDungeonMonsterCsReq : TreasureDungeonHandler<FightTreasureDungeonMonsterCsReq>
{
    protected override Task Handle(Connection connection, TreasureDungeonManager manager,
        FightTreasureDungeonMonsterCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.FightTreasureDungeonMonsterScRsp, manager.Fight(request)));
}

[Opcode(CmdIds.QuitTreasureDungeonCsReq)]
public sealed class HandlerQuitTreasureDungeonCsReq : TreasureDungeonHandler<QuitTreasureDungeonCsReq>
{
    protected override async Task Handle(Connection connection, TreasureDungeonManager manager,
        QuitTreasureDungeonCsReq request)
    {
        var result = manager.Quit(request);
        await connection.SendPacket(BasePacket.Create(CmdIds.QuitTreasureDungeonScRsp,
            new QuitTreasureDungeonScRsp { Retcode = (uint)result.Code }));
        await manager.Report(result);
    }
}
