using March7thHoney.GameServer.Game.LuaMod;
using March7thHoney.GameServer.Server.Packet.Send.Avatar;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Avatar;

[Opcode(CmdIds.SetAvatarEnhancedIdCsReq)]
public class HandlerSetAvatarEnhancedIdCsReq : Handler<SetAvatarEnhancedIdCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SetAvatarEnhancedIdCsReq req)
    {
        if (player.AvatarManager is not { } manager)
        {
            await connection.SendPacket(new PacketSetAvatarEnhancedIdScRsp(Retcode.RetAvatarNotExist));
            return;
        }

        var (code, avatar, path) = manager.SetEnhancement(req.AvatarId, req.EnhancedId);
        if (code != Retcode.RetSucc || avatar == null || path == null)
        {
            await connection.SendPacket(new PacketSetAvatarEnhancedIdScRsp(code));
            return;
        }

        await connection.SendPacket(new PacketSetAvatarEnhancedIdScRsp((uint)path.PathId, path.EnhanceId));
        await player.SendPacket(new PacketPlayerSyncScNotify(avatar));
        await LuaModEngine.OnEnhancedAsync(player, path.PathId, path.EnhanceId);
    }
}
