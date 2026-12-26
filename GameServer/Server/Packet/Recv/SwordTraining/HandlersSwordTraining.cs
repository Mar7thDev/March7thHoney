using March7thHoney.GameServer.Game.Activity.SwordTraining;
using March7thHoney.GameServer.Server.Packet.Send.SwordTraining;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.SwordTraining;

[Opcode(CmdIds.GetSwordTrainingDataCsReq)]
public sealed class HandlerGetSwordTrainingData : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(BasePacket.Create(CmdIds.GetSwordTrainingDataScRsp,
            SwordTrainingPackets.Query(player.GetComponent<SwordTrainingManager>().Data)));
    }
}

[Opcode(CmdIds.SwordTrainingStartGameCsReq)]
public sealed class HandlerSwordTrainingStartGame : Handler<SwordTrainingStartGameCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingStartGameCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.Start((int)req.GameStoryLineId, false));
        var rsp = new SwordTrainingStartGameScRsp { Retcode = (uint)result };
        if (result == Retcode.RetSucc) rsp.AJGOEJHKOKE = SwordTrainingPackets.Game(manager.Data.Run);
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingStartGameScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingResumeGameCsReq)]
public sealed class HandlerSwordTrainingResumeGame : Handler<SwordTrainingResumeGameCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingResumeGameCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.Start((int)req.GameStoryLineId, true));
        var rsp = new SwordTrainingResumeGameScRsp { Retcode = (uint)result };
        if (result == Retcode.RetSucc) rsp.AJGOEJHKOKE = SwordTrainingPackets.Game(manager.Data.Run);
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingResumeGameScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingRestoreGameCsReq)]
public sealed class HandlerSwordTrainingRestoreGame : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(manager.Restore);
        var rsp = new SwordTrainingRestoreGameScRsp { Retcode = (uint)result };
        if (result == Retcode.RetSucc) rsp.AJGOEJHKOKE = SwordTrainingPackets.Game(manager.Data.Run);
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingRestoreGameScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingTurnActionCsReq)]
public sealed class HandlerSwordTrainingTurnAction : Handler<SwordTrainingTurnActionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingTurnActionCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.Plan(req.CCPADEMEHBA.Select(i => (int)i).ToArray(),
            req.GJEPAKHPFCG.Select(i => (int)i).ToArray()));
        var rsp = new SwordTrainingTurnActionScRsp { Retcode = (uint)result };
        if (result == Retcode.RetSucc) rsp.CCPADEMEHBA.AddRange(req.CCPADEMEHBA);
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingTurnActionScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingDailyPhaseConfirmCsReq)]
public sealed class HandlerSwordTrainingDailyPhaseConfirm : Handler<SwordTrainingDailyPhaseConfirmCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingDailyPhaseConfirmCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.ConfirmPhase((int)req.GCBHFKKGPHC));
        var rsp = new SwordTrainingDailyPhaseConfirmScRsp { Retcode = (uint)result };
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingDailyPhaseConfirmScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingDialogueSelectOptionCsReq)]
public sealed class HandlerSwordTrainingDialogueSelectOption : Handler<SwordTrainingDialogueSelectOptionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingDialogueSelectOptionCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.Dialogue((int)req.HAFOKMHCGFM));
        var rsp = new SwordTrainingDialogueSelectOptionScRsp { Retcode = (uint)result };
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingDialogueSelectOptionScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingLearnSkillCsReq)]
public sealed class HandlerSwordTrainingLearnSkill : Handler<SwordTrainingLearnSkillCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingLearnSkillCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.Learn((int)req.SkillId));
        var rsp = new SwordTrainingLearnSkillScRsp { Retcode = (uint)result };
        rsp.SkillId = req.SkillId;
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingLearnSkillScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingSetSkillTraceCsReq)]
public sealed class HandlerSwordTrainingSetSkillTrace : Handler<SwordTrainingSetSkillTraceCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingSetSkillTraceCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.Trace((int)req.SkillId));
        var rsp = new SwordTrainingSetSkillTraceScRsp { Retcode = (uint)result };
        rsp.SkillId = req.SkillId;
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingSetSkillTraceScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingStoryConfirmCsReq)]
public sealed class HandlerSwordTrainingStoryConfirm : Handler<SwordTrainingStoryConfirmCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingStoryConfirmCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.ConfirmStory((int)req.LNAHJENGELA), atomicReward: true);
        var rsp = new SwordTrainingStoryConfirmScRsp { Retcode = (uint)result };
        rsp.LNAHJENGELA = req.LNAHJENGELA;
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingStoryConfirmScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingSelectEndingCsReq)]
public sealed class HandlerSwordTrainingSelectEnding : Handler<SwordTrainingSelectEndingCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwordTrainingSelectEndingCsReq req)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(() => manager.ChooseEnding((int)req.PFOLEGLCLFE));
        var rsp = new SwordTrainingSelectEndingScRsp { Retcode = (uint)result };
        rsp.PFOLEGLCLFE = req.PFOLEGLCLFE;
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingSelectEndingScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingExamResultConfirmCsReq)]
public sealed class HandlerSwordTrainingExamResultConfirm : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(manager.ConfirmExam);
        var rsp = new SwordTrainingExamResultConfirmScRsp { Retcode = (uint)result };
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingExamResultConfirmScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingGiveUpGameCsReq)]
public sealed class HandlerSwordTrainingGiveUpGame : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(manager.GiveUp);
        var rsp = new SwordTrainingGiveUpGameScRsp { Retcode = (uint)result };
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingGiveUpGameScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingMarkEndingViewedCsReq)]
public sealed class HandlerSwordTrainingMarkEndingViewed : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var result = await manager.Execute(manager.MarkViewed);
        var rsp = new SwordTrainingMarkEndingViewedScRsp { Retcode = (uint)result };
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingMarkEndingViewedScRsp, rsp));
    }
}

[Opcode(CmdIds.EnterSwordTrainingExamCsReq)]
public sealed class HandlerEnterSwordTrainingExam : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var (result, battle) = await manager.StartBattle(false);
        var rsp = new EnterSwordTrainingExamScRsp { Retcode = (uint)result };
        if (battle != null) rsp.BattleInfo = battle;
        await connection.SendPacket(BasePacket.Create(CmdIds.EnterSwordTrainingExamScRsp, rsp));
    }
}

[Opcode(CmdIds.SwordTrainingStoryBattleCsReq)]
public sealed class HandlerSwordTrainingStoryBattle : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<SwordTrainingManager>();
        var (result, battle) = await manager.StartBattle(true);
        var rsp = new SwordTrainingStoryBattleScRsp { Retcode = (uint)result };
        if (battle != null) rsp.BattleInfo = battle;
        await connection.SendPacket(BasePacket.Create(CmdIds.SwordTrainingStoryBattleScRsp, rsp));
    }
}
