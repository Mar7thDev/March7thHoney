using March7thHoney.GameServer.Game.Activity.BoxingClub;
using March7thHoney.GameServer.Server.Packet.Send.BoxingClub;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.BoxingClub;

[Opcode(CmdIds.GetBoxingClubInfoCsReq)]
public sealed class HandlerGetBoxingClubInfoCsReq : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player)
    {
        var response = new GetBoxingClubInfoScRsp();
        response.ChallengeList.AddRange(player.GetComponent<BoxingClubManager>().Query());
        return connection.SendPacket(BasePacket.Create(CmdIds.GetBoxingClubInfoScRsp, response));
    }
}

[Opcode(CmdIds.StartBoxingClubBattleCsReq)]
public sealed class HandlerStartBoxingClubBattleCsReq : Handler<StartBoxingClubBattleCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, StartBoxingClubBattleCsReq request)
    {
        var (code, battle) = player.GetComponent<BoxingClubManager>().Start(request.ChallengeId);
        return connection.SendPacket(BoxingClubPackets.Start(request.ChallengeId, code, battle));
    }
}

[Opcode(CmdIds.MatchBoxingClubOpponentCsReq)]
public sealed class HandlerMatchBoxingClubOpponentCsReq : Handler<MatchBoxingClubOpponentCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, MatchBoxingClubOpponentCsReq request)
    {
        var (code, state) = player.GetComponent<BoxingClubManager>().Match(request);
        return connection.SendPacket(BasePacket.Create(CmdIds.MatchBoxingClubOpponentScRsp,
            new MatchBoxingClubOpponentScRsp { Retcode = (uint)code, OCDLPDDMCLP = state }));
    }
}

[Opcode(CmdIds.ChooseBoxingClubResonanceCsReq)]
public sealed class HandlerChooseBoxingClubResonanceCsReq : Handler<ChooseBoxingClubResonanceCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, ChooseBoxingClubResonanceCsReq request)
    {
        var (code, state) = player.GetComponent<BoxingClubManager>().ChooseCore(request);
        return connection.SendPacket(BasePacket.Create(CmdIds.ChooseBoxingClubResonanceScRsp,
            new ChooseBoxingClubResonanceScRsp { Retcode = (uint)code, OCDLPDDMCLP = state }));
    }
}

[Opcode(CmdIds.SetBoxingClubResonanceCsReq)]
public sealed class HandlerSetBoxingClubResonanceCsReq : Handler<SetBoxingClubResonanceCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, SetBoxingClubResonanceCsReq request)
    {
        var (code, state) = player.GetComponent<BoxingClubManager>().SetExhibitionTeam(request);
        return connection.SendPacket(BasePacket.Create(CmdIds.SetBoxingClubResonanceScRsp,
            new SetBoxingClubResonanceScRsp { Retcode = (uint)code, OCDLPDDMCLP = state }));
    }
}

[Opcode(CmdIds.ChooseBoxingClubStageOptionalBuffCsReq)]
public sealed class HandlerChooseBoxingClubStageOptionalBuffCsReq : Handler<ChooseBoxingClubStageOptionalBuffCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player,
        ChooseBoxingClubStageOptionalBuffCsReq request)
    {
        var (code, state) = player.GetComponent<BoxingClubManager>().ChooseBuff(request);
        return connection.SendPacket(BasePacket.Create(CmdIds.ChooseBoxingClubStageOptionalBuffScRsp,
            new ChooseBoxingClubStageOptionalBuffScRsp { Retcode = (uint)code, OCDLPDDMCLP = state }));
    }
}

[Opcode(CmdIds.GiveUpBoxingClubChallengeCsReq)]
public sealed class HandlerGiveUpBoxingClubChallengeCsReq : Handler<GiveUpBoxingClubChallengeCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, GiveUpBoxingClubChallengeCsReq request)
    {
        var (code, state) = player.GetComponent<BoxingClubManager>().GiveUp(request.ChallengeId);
        return connection.SendPacket(BasePacket.Create(CmdIds.GiveUpBoxingClubChallengeScRsp,
            new GiveUpBoxingClubChallengeScRsp { Retcode = (uint)code, OCDLPDDMCLP = state }));
    }
}
