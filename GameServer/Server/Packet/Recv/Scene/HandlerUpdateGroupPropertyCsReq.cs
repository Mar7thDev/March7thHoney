using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

[Opcode(CmdIds.UpdateGroupPropertyCsReq)]
public class HandlerUpdateGroupPropertyCsReq : Handler<UpdateGroupPropertyCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, UpdateGroupPropertyCsReq req)
    {
        if (req.FloorId != player.SceneInstance!.FloorId)
        {
            await connection.SendPacket(new PacketUpdateGroupPropertyScRsp(Retcode.RetReqParaInvalid));
            return;
        }

        // try to get group
        var scene = player.SceneInstance;
        if (req.CDMKBCHLPAB.Count > 0)
        {
            await UpdateSeveral(connection, scene, req);
            return;
        }

        if (!scene.Groups.Contains((int)req.GroupId))
        {
            await connection.SendPacket(new PacketUpdateGroupPropertyScRsp(Retcode.RetGroupNotExist));
            return;
        }

        // update group property
        var res = await scene.UpdateGroupProperty((int)req.GroupId, req.PropertyName, req.OLBEPIBLDBD,
            deferFollowUp: true);
        await connection.SendPacket(new PacketUpdateGroupPropertyScRsp(res, req));
        // Finishing a sub-mission can sync or teleport; the client gets the answer to its own request first.
        await scene.HandleGroupPropertyFollowUp(res);
    }

    // The flying saucer's puzzles set all their properties with one request: CDMKBCHLPAB lists group IMNGBHHAKAN,
    // name HMELFPDPCFC and value OLBEPIBLDBD, and the single-property fields stay empty.
    private static async Task UpdateSeveral(Connection connection, SceneInstance scene, UpdateGroupPropertyCsReq req)
    {
        if (req.CDMKBCHLPAB.Any(x => !scene.Groups.Contains((int)x.IMNGBHHAKAN)))
        {
            await connection.SendPacket(new PacketUpdateGroupPropertyScRsp(Retcode.RetGroupNotExist));
            return;
        }

        var results = new List<GroupPropertyRefreshData>();
        foreach (var change in req.CDMKBCHLPAB)
            results.Add(await scene.UpdateGroupProperty((int)change.IMNGBHHAKAN, change.HMELFPDPCFC,
                change.OLBEPIBLDBD, deferFollowUp: true));
        await connection.SendPacket(new PacketUpdateGroupPropertyScRsp(results, req));
        foreach (var result in results) await scene.HandleGroupPropertyFollowUp(result);
    }
}

