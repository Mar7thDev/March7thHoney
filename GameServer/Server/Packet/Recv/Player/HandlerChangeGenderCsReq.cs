using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Player;

[Opcode(CmdIds.ChangeGenderCsReq)]
public class HandlerChangeGenderCsReq : Handler<ChangeGenderCsReq>
{
    // PlayerModule._OnCmdPlayerSqueezedScNotify runs _KickOffByChangeGender for 6, which restarts the client.
    private const GGHJCJPPEFE ChangeGenderKickType = (GGHJCJPPEFE)6;

    protected override async Task OnHandle(Connection connection, PlayerInstance player, ChangeGenderCsReq req)
    {
        // EIKFAFMFFAG = target gender: PlayerModule.ChangeToAnotherGender fills it with the other GenderType.
        if (!player.AvatarManager!.ChangeHeroGender(req.EIKFAFMFFAG))
        {
            await connection.SendPacket(new PacketChangeGenderScRsp(Retcode.RetReqParaInvalid));
            return;
        }

        await connection.SendPacket(new PacketChangeGenderScRsp(Retcode.RetSucc));
        // The success response does nothing in the client; the kick makes it log in again with the new model. The
        // client closes the connection itself. Stopping it here could discard the notify before it is sent.
        await connection.SendPacket(new PacketPlayerSqueezedScNotify(ChangeGenderKickType));
    }
}
