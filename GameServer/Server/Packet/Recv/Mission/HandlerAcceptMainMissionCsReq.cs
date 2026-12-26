using March7thHoney.GameServer.Game.Activity.AetherDivide;
using March7thHoney.GameServer.Game.Activity.ClockPark;
using March7thHoney.GameServer.Server.Packet.Send.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Mission;

[Opcode(CmdIds.AcceptMainMissionCsReq)]
public class HandlerAcceptMainMissionCsReq : Handler<AcceptMainMissionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, AcceptMainMissionCsReq req)
    {
        var missionId = req.MainMissionId;
        // Each Critter Pick investigation is owned by its raid. A free-standing accept would
        // complete the companion storyline without visiting the investigation floor.
        if (missionId is >= 4070011 and <= 4070013 ||
            player.GetComponentOrDefault<AetherDivideManager>()?.CanAccept((int)missionId) == false)
        {
            await connection.SendPacket(new PacketAcceptMainMissionScRsp(missionId, Retcode.RetFail));
            return;
        }
        if (player.MissionManager is not { } missions || !missions.IsMainMissionScheduled((int)missionId) ||
            !missions.CanManuallyAcceptWorldMission((int)missionId) || !ClockParkManager.CanAcceptMission(player, missionId))
        {
            await connection.SendPacket(new PacketAcceptMainMissionScRsp(missionId, Retcode.RetFail));
            return;
        }

        await missions.AcceptMainMission((int)missionId);

        await connection.SendPacket(new PacketAcceptMainMissionScRsp(missionId));
    }
}
