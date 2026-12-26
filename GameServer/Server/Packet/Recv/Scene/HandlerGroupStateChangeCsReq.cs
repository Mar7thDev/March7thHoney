using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

[Opcode(CmdIds.GroupStateChangeCsReq)]
public sealed class HandlerGroupStateChangeCsReq : Handler<GroupStateChangeCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, GroupStateChangeCsReq req)
    {
        var state = req.GroupStateInfo;
        var changed = false;
        var result = state != null && player.SceneInstance is { } scene
            ? scene.ChangeGroupState(state, out changed)
            : Retcode.RetReqParaInvalid;
        await connection.SendPacket(new PacketGroupStateChangeScRsp(result, state));
        if (changed && state != null && player.SceneInstance is { } current && current.EntryId == state.EntryId)
        {
            await current.OnFilmingBoardHit(state);
            if (player.MissionManager is { } missions)
                await missions.HandleFinishType(MissionFinishTypeEnum.GroupState, state);
        }
    }
}
