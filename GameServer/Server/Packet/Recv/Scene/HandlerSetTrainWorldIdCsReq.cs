using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

/// <summary>
///     Star map jump on the train. AdventureModule.JumpToPlayerWorldFloor sends it for the worlds of the constant
///     Map_LastTrainExterior_WorldIDList (701) and continues only when the response arrives. CFDCEEMIOCO is the world
///     and JKNIJAKICDG the floor, read from the offsets the request is built with.
/// </summary>
[Opcode(CmdIds.SetTrainWorldIdCsReq)]
public class HandlerSetTrainWorldIdCsReq : Handler<SetTrainWorldIdCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SetTrainWorldIdCsReq req)
    {
        var parked = player.SetTrainWorld((int)req.CFDCEEMIOCO, (int)req.JKNIJAKICDG);
        await connection.SendPacket(new PacketSetTrainWorldIdScRsp(player,
            parked ? Retcode.RetSucc : Retcode.RetReqParaInvalid));

        if (parked && player.MissionManager != null)
            await player.MissionManager.HandleFinishType(MissionFinishTypeEnum.StarRoadJump);
    }
}
