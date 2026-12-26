using March7thHoney.GameServer.Game.Activity.LimaoNews;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.LimaoNews;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.LimaoNews;

[Opcode(CmdIds.LimaoNewsGetDataCsReq)]
public sealed class HandlerLimaoNewsGetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var data = await player.GetComponent<LimaoNewsManager>().GetData();
        await connection.SendPacket(new PacketLimaoNewsGetDataScRsp(data));
    }
}

[Opcode(CmdIds.LimaoNewsSetMainPageFlagCsReq)]
public sealed class HandlerLimaoNewsSetMainPageFlagCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var result = await player.GetComponent<LimaoNewsManager>().EnterMainPage();
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsSetMainPageFlagScRsp,
            new LimaoNewsSetMainPageFlagScRsp { Retcode = (uint)result }));
    }
}

[Opcode(CmdIds.LimaoNewsTrackSurveyCsReq)]
public sealed class HandlerLimaoNewsTrackSurveyCsReq : Handler<LimaoNewsTrackSurveyCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, LimaoNewsTrackSurveyCsReq req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().TrackSurvey(req.KPKJALDCMIK);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsTrackSurveyScRsp,
            new LimaoNewsTrackSurveyScRsp { Retcode = (uint)result, KPKJALDCMIK = req.KPKJALDCMIK }));
    }
}

// RefreshLimaoNewsOfficeSurveyWithFilter constructs DPAJAECBCPA. The client sends survey types,
// location ids and states in that order. The filtered board is carried by the change notification.
[Opcode(CmdIds.JKLDNBFNOGA)]
public sealed class HandlerLimaoNewsOfficeSurveyWithFilterCsReq : Handler<DPAJAECBCPA>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, DPAJAECBCPA req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().FilterSurveys(req);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsOfficeSurveyWithFilterScRsp,
            new LimaoNewsOfficeSurveyWithFilterScRsp { Retcode = (uint)result }));
    }
}

[Opcode(CmdIds.LimaoNewsCompleteOfficeSurveyListCsReq)]
public sealed class HandlerLimaoNewsCompleteOfficeSurveyListCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var result = await player.GetComponent<LimaoNewsManager>().FilterSurveys(null);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsCompleteOfficeSurveyListScRsp,
            new LimaoNewsCompleteOfficeSurveyListScRsp { Retcode = (uint)result }));
    }
}

[Opcode(CmdIds.LimaoNewsSubmitPostCsReq)]
public sealed class HandlerLimaoNewsSubmitPostCsReq : Handler<LimaoNewsSubmitPostCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, LimaoNewsSubmitPostCsReq req)
    {
        var (result, post) = await player.GetComponent<LimaoNewsManager>().SubmitPost(req.CBGODLHCLPK);
        await connection.SendPacket(new PacketLimaoNewsSubmitPostScRsp(result, post));
    }
}

[Opcode(CmdIds.LimaoNewsSubmitIssueCsReq)]
public sealed class HandlerLimaoNewsSubmitIssueCsReq : Handler<LimaoNewsSubmitIssueCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, LimaoNewsSubmitIssueCsReq req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().SubmitIssue(req.LFPABLEIKKE);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsSubmitIssueScRsp,
            new LimaoNewsSubmitIssueScRsp { Retcode = (uint)result, LFPABLEIKKE = req.LFPABLEIKKE }));
    }
}

// The post id is the same CBGODLHCLPK getter the submit and reply commands use. Interview ids use
// BEOHGAADKPH instead. Both requests and their responses carry the desired upvote state.
[Opcode(CmdIds.JOGEHJJCHNM)]
public sealed class HandlerLimaoNewsUpvotePostCsReq : Handler<LFGKIJMBKJG>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, LFGKIJMBKJG req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().Vote(req.CBGODLHCLPK, req.KBLBFGANMPJ, false);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsUpvotePostScRsp, new LimaoNewsUpvotePostScRsp
        {
            Retcode = (uint)result, CBGODLHCLPK = req.CBGODLHCLPK, KBLBFGANMPJ = req.KBLBFGANMPJ
        }));
    }
}

[Opcode(CmdIds.OKDICCOLPLG)]
public sealed class HandlerLimaoNewsUpvoteInterviewCsReq : Handler<PLADCLDJGKK>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, PLADCLDJGKK req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().Vote(req.BEOHGAADKPH, req.KBLBFGANMPJ, true);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsUpvoteInterviewScRsp,
            new LimaoNewsUpvoteInterviewScRsp
            {
                Retcode = (uint)result, BEOHGAADKPH = req.BEOHGAADKPH, KBLBFGANMPJ = req.KBLBFGANMPJ
            }));
    }
}

[Opcode(CmdIds.LimaoNewsFinishClientEventCsReq)]
public sealed class HandlerLimaoNewsFinishClientEventCsReq : Handler<LimaoNewsFinishClientEventCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        LimaoNewsFinishClientEventCsReq req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().FinishEvent(req.EventId, req.Param);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsFinishClientEventScRsp,
            new LimaoNewsFinishClientEventScRsp { Retcode = (uint)result, EventId = req.EventId, Param = req.Param }));
    }
}

[Opcode(CmdIds.LimaoNewsFinishClientReplyCsReq)]
public sealed class HandlerLimaoNewsFinishClientReplyCsReq : Handler<LimaoNewsFinishClientReplyCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        LimaoNewsFinishClientReplyCsReq req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().FinishReply(req.CBGODLHCLPK, req.BOGIJENAEHJ);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsFinishClientReplyScRsp,
            new LimaoNewsFinishClientReplyScRsp
            {
                Retcode = (uint)result, CBGODLHCLPK = req.CBGODLHCLPK, BOGIJENAEHJ = req.BOGIJENAEHJ
            }));
    }
}

[Opcode(CmdIds.LimaoNewsFinishClientMessageCsReq)]
public sealed class HandlerLimaoNewsFinishClientMessageCsReq : Handler<LimaoNewsFinishClientMessageCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        LimaoNewsFinishClientMessageCsReq req)
    {
        var result = await player.GetComponent<LimaoNewsManager>().FinishMessage(req.NNDNCAEGDFI, req.AKEFNAJMCCM);
        await connection.SendPacket(BasePacket.Create(CmdIds.LimaoNewsFinishClientMessageScRsp,
            new LimaoNewsFinishClientMessageScRsp { Retcode = (uint)result, NNDNCAEGDFI = req.NNDNCAEGDFI }));
    }
}
