using March7thHoney.GameServer.Game.Tutorial;
using March7thHoney.GameServer.Server.ClientLua;
using March7thHoney.GameServer.Server.Packet.Send.Tutorial;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Server.Packet.Recv.Tutorial;

[Opcode(CmdIds.GetTutorialCsReq)]
public class HandlerGetTutorialCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await SendPlayerData(connection);
        if (!player.MissionEnabled) return; // story off: the client keeps its tutorial module idle

        // A fresh account reports the six system tutorials the official server pre-finishes; story tutorials
        // (1xxx) are opened by the client itself and persisted from then on.
        TutorialHelper.SeedFreshAccount(player);

        // The client restarts an open tutorial on login unless its RestoreType is AutoFinish, so one that cannot
        // close would hold player input after every login (3006, 4003): those are reported finished.
        TutorialHelper.CloseStuckTutorials(player);

        await connection.SendPacket(new PacketGetTutorialScRsp(player));
    }

    private async Task SendPlayerData(Connection connection)
    {
        var filePath = Path.Combine(ClientLuaDirectory.Root, "welcome.lua");
        if (File.Exists(filePath))
        {
            var fileBytes = await File.ReadAllBytesAsync(filePath);
            await connection.ClientLua.SendScriptAsync("welcome.lua", fileBytes);
        }
    }
}
