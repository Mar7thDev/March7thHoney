using Google.Protobuf;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

public abstract class WolfBroHandler<T> : Handler<T> where T : IMessage<T>, new()
{
    protected sealed override async Task OnHandle(Connection connection, PlayerInstance player, T request)
    {
        var reply = new SceneInstance.BoardReply(Retcode.RetReqParaInvalid);
        if (player.SceneInstance is { } scene)
        {
            await scene.BoardRequests.WaitAsync();
            try
            {
                if (ReferenceEquals(player.SceneInstance, scene))
                    reply = await Perform(scene, request);
            }
            finally
            {
                scene.BoardRequests.Release();
            }
        }
        await connection.SendPacket(PacketWolfBro.Reply(request, reply));
        if (reply.Game != null && request is WolfBroGameActivateBulletCsReq or LBMFCJLHNAA)
            await connection.SendPacket(PacketWolfBro.Notify(reply.Game));
    }

    private static async ValueTask<SceneInstance.BoardReply> Perform(SceneInstance scene, IMessage request) =>
        request switch
        {
            StartWolfBroGameCsReq start when start.IDANCEPOOEI != null =>
                scene.OpenHanu(start.Id, start.Motion, start.IDANCEPOOEI),
            GetWolfBroGameDataCsReq info => scene.OpenHanu(info.Id),
            ArchiveWolfBroGameCsReq save => scene.SaveHanu(save.Id, save.Motion),
            RestoreWolfBroGameArchiveCsReq restore => scene.RestoreHanu(restore.Id),
            QuitWolfBroGameCsReq quit => scene.QuitHanu(quit.Id),
            WolfBroGameActivateBulletCsReq activate => await scene.ActivateHanu(activate),
            WolfBroGamePickupBulletCsReq pickup => await scene.PickUpHanu(pickup.GGDCDJDBCCN),
            OKEFGCNNEKI shot => await scene.FireHanu(shot.AssistMonsterEntityIdList, false),
            LBMFCJLHNAA blast => await scene.FireHanu(blast.AssistMonsterEntityIdList, true),
            _ => new SceneInstance.BoardReply(Retcode.RetReqParaInvalid)
        };
}

[Opcode(CmdIds.StartWolfBroGameCsReq)]
public sealed class HandlerStartWolfBroGameCsReq : WolfBroHandler<StartWolfBroGameCsReq>;

[Opcode(CmdIds.GetWolfBroGameDataCsReq)]
public sealed class HandlerGetWolfBroGameDataCsReq : WolfBroHandler<GetWolfBroGameDataCsReq>;

[Opcode(CmdIds.ArchiveWolfBroGameCsReq)]
public sealed class HandlerArchiveWolfBroGameCsReq : WolfBroHandler<ArchiveWolfBroGameCsReq>;

[Opcode(CmdIds.RestoreWolfBroGameArchiveCsReq)]
public sealed class HandlerRestoreWolfBroGameArchiveCsReq : WolfBroHandler<RestoreWolfBroGameArchiveCsReq>;

[Opcode(CmdIds.QuitWolfBroGameCsReq)]
public sealed class HandlerQuitWolfBroGameCsReq : WolfBroHandler<QuitWolfBroGameCsReq>;

[Opcode(CmdIds.WolfBroGameActivateBulletCsReq)]
public sealed class HandlerWolfBroGameActivateBulletCsReq : WolfBroHandler<WolfBroGameActivateBulletCsReq>;

[Opcode(CmdIds.WolfBroGamePickupBulletCsReq)]
public sealed class HandlerWolfBroGamePickupBulletCsReq : WolfBroHandler<WolfBroGamePickupBulletCsReq>;

// WolfBroPuzzleBoard.HitTargets sends 6503 with entity IDs. BoomPropHitTargets sends 6511.
[Opcode(CmdIds.OKEFGCNNEKI)]
public sealed class HandlerWolfBroGameUseBulletCsReq : WolfBroHandler<OKEFGCNNEKI>;

[Opcode(CmdIds.LBMFCJLHNAA)]
public sealed class HandlerWolfBroGameExplodeMonsterCsReq : WolfBroHandler<LBMFCJLHNAA>;
