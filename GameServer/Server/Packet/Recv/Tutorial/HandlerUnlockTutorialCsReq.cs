using March7thHoney.GameServer.Game.Tutorial;
using March7thHoney.GameServer.Server.Packet.Send.Tutorial;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Tutorial;

[Opcode(CmdIds.UnlockTutorialCsReq)]
public class HandlerUnlockTutorialCsReq : Handler<UnlockTutorialCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, UnlockTutorialCsReq req)
    {
        var tutorialId = (int)req.HPIMDINCCNN;

        // The client has already started the tutorial when it sends this (TutorialData.try_unlock), so the answer only
        // records it as open; FinishTutorialCsReq follows when its script ends or a finish trigger fires.
        const TutorialStatus status = TutorialStatus.TutorialUnlock;
        TutorialHelper.RecordTutorial(player, tutorialId, status);

        await connection.SendPacket(new PacketUnlockTutorialScRsp(req.HPIMDINCCNN,
            player.TutorialData!.Tutorials.GetValueOrDefault(tutorialId, status)));
    }
}
