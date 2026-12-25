using March7thHoney.GameServer.Game.Activity.VersionReward;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.VersionReward;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Recv.VersionReward;

// Version reward requests, all empty, sent by the client's ActivityVersionRewardModule.

/// <summary>GetData (IPJDFENFBND, 10999), sent at every login and daily refresh whether or not a term is running.</summary>
[Opcode(CmdIds.IPJDFENFBND)]
public sealed class HandlerVersionRewardGetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(new PacketVersionRewardGetDataScRsp(player.GetComponent<VersionRewardManager>()));
    }
}

/// <summary>Claims the listed weeks that are due.</summary>
[Opcode(CmdIds.TakeWeeklyRewardCsReq)]
public sealed class HandlerTakeWeeklyRewardCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var (retcode, rewards) = await player.GetComponent<VersionRewardManager>().TakeRewards(false);
        await connection.SendPacket(new PacketTakeWeeklyRewardScRsp(retcode, rewards));
    }
}

/// <summary>Claims the weeks after the listed ones.</summary>
[Opcode(CmdIds.TakeRepeatRewardCsReq)]
public sealed class HandlerTakeRepeatRewardCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var (retcode, rewards) = await player.GetComponent<VersionRewardManager>().TakeRewards(true);
        await connection.SendPacket(new PacketTakeRepeatRewardScRsp(retcode, rewards));
    }
}
