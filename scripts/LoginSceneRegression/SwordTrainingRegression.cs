using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;

internal static class SwordTrainingRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var saved = GameData.SwordTrainingConfig;
        int[] commands = [CmdIds.GetSwordTrainingDataCsReq, CmdIds.SwordTrainingStartGameCsReq,
            CmdIds.SwordTrainingTurnActionCsReq, CmdIds.SwordTrainingDailyPhaseConfirmCsReq,
            CmdIds.SwordTrainingLearnSkillCsReq, CmdIds.SwordTrainingSetSkillTraceCsReq, CmdIds.EnterSwordTrainingExamCsReq,
            CmdIds.SwordTrainingExamResultConfirmCsReq, CmdIds.SwordTrainingDialogueSelectOptionCsReq,
            CmdIds.SwordTrainingGiveUpGameCsReq, CmdIds.SwordTrainingResumeGameCsReq, CmdIds.SwordTrainingRestoreGameCsReq,
            CmdIds.SwordTrainingStoryConfirmCsReq, CmdIds.SwordTrainingSelectEndingCsReq,
            CmdIds.SwordTrainingMarkEndingViewedCsReq, CmdIds.SwordTrainingStoryBattleCsReq];
        check("the training trial avatar and exam stages are present",
            GameData.SpecialAvatarData.Values.Any(a => a.SpecialAvatarID == 1036022) &&
            Enumerable.Range(418001, 6).All(GameData.StageConfigData.ContainsKey));
        var registered = commands.All(id => HandlerManager.GetHandler(id) != null);
        check("Sword Training routes training, skills, exams, endings and recovery", registered);
        if (!registered) return;
        var player = new PlayerInstance(60812);
        await player.InitializeAsync();
        player.Data.Level = 21;
        await player.TryEnterScene(102010105, 0, false);
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        async Task<T> Send<T>(int command, IMessage req, int response, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(command) ?? throw new InvalidOperationException($"Missing {command}");
            var frames = await capture(() => handler.OnHandle(connection, [], req.ToByteArray()));
            return parser.ParseFrom(frames.Single(f => f.Id == response).Body);
        }
        Task<GetSwordTrainingDataScRsp> Query() => Send(CmdIds.GetSwordTrainingDataCsReq, new GetSwordTrainingDataCsReq(),
            CmdIds.GetSwordTrainingDataScRsp, GetSwordTrainingDataScRsp.Parser);
        Task<SwordTrainingStartGameScRsp> Start(uint line) => Send(CmdIds.SwordTrainingStartGameCsReq,
            new SwordTrainingStartGameCsReq { GameStoryLineId = line }, CmdIds.SwordTrainingStartGameScRsp,
            SwordTrainingStartGameScRsp.Parser);
        Task<SwordTrainingTurnActionScRsp> Plan(params uint[] actions) => Send(CmdIds.SwordTrainingTurnActionCsReq,
            new SwordTrainingTurnActionCsReq { CCPADEMEHBA = { actions } }, CmdIds.SwordTrainingTurnActionScRsp,
            SwordTrainingTurnActionScRsp.Parser);
        Task<SwordTrainingDailyPhaseConfirmScRsp> Phase(int phase) => Send(CmdIds.SwordTrainingDailyPhaseConfirmCsReq,
            new SwordTrainingDailyPhaseConfirmCsReq { GCBHFKKGPHC = (SwordTrainingDailyPhaseType)phase },
            CmdIds.SwordTrainingDailyPhaseConfirmScRsp, SwordTrainingDailyPhaseConfirmScRsp.Parser);
        Task<SwordTrainingLearnSkillScRsp> Learn(uint id) => Send(CmdIds.SwordTrainingLearnSkillCsReq,
            new SwordTrainingLearnSkillCsReq { SkillId = id }, CmdIds.SwordTrainingLearnSkillScRsp,
            SwordTrainingLearnSkillScRsp.Parser);
        Task<SwordTrainingStoryConfirmScRsp> Story(uint id) => Send(CmdIds.SwordTrainingStoryConfirmCsReq,
            new SwordTrainingStoryConfirmCsReq { LNAHJENGELA = id }, CmdIds.SwordTrainingStoryConfirmScRsp,
            SwordTrainingStoryConfirmScRsp.Parser);
        Task<EnterSwordTrainingExamScRsp> Exam() => Send(CmdIds.EnterSwordTrainingExamCsReq,
            new EnterSwordTrainingExamCsReq(), CmdIds.EnterSwordTrainingExamScRsp, EnterSwordTrainingExamScRsp.Parser);
        async Task Settle(SceneBattleInfo battle, BattleEndStatus status)
        {
            var result = new PVEBattleResultCsReq
            {
                StageId = battle.StageId, BattleId = battle.BattleId, EndStatus = status, Stt = new BattleStatistics()
            };
            await Send(CmdIds.PVEBattleResultCsReq, result, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
        }
        async Task PlayDay(EINKHFKDCCD game)
        {
            if (game.FMIGOKIDKJL.KGPMPPHJHLD is { } pending) await Story(pending.LNAHJENGELA);
            var action = game.GFAANLGDEOB.NMIJKPKNPLE;
            var request = new SwordTrainingTurnActionCsReq { CCPADEMEHBA = { 1, 2, 3, 5 } };
            var turn = GameData.SwordTrainingConfig.Turns[(int)game.GFAANLGDEOB.AFPHLNMGPHK];
            request.GJEPAKHPFCG.AddRange(action.COOMKNFDNLH.Take(turn.Picks).Select(offer => offer.JALHKMEOOPN));
            var plan = await Send(CmdIds.SwordTrainingTurnActionCsReq, request, CmdIds.SwordTrainingTurnActionScRsp,
                SwordTrainingTurnActionScRsp.Parser);
            if (plan.Retcode != 0) throw new InvalidDataException($"Plan failed on day {game.IMGDMDDKHDL}: {plan.Retcode}");
            for (var phase = 1; phase <= 4; phase++)
            {
                var rc = await Phase(phase);
                if (rc.Retcode != 0) throw new InvalidDataException($"Phase {phase}: {rc.Retcode}");
                if (phase == 2 && (await Query()).AJGOEJHKOKE.FMIGOKIDKJL.NCLBFAALLFJ is { } choice)
                {
                    var option = GameData.SwordTrainingConfig.Options.Keys.First(id => id / 10 == choice.DialogueId);
                    await Send(CmdIds.SwordTrainingDialogueSelectOptionCsReq, new SwordTrainingDialogueSelectOptionCsReq
                    { HAFOKMHCGFM = (uint)option }, CmdIds.SwordTrainingDialogueSelectOptionScRsp,
                        SwordTrainingDialogueSelectOptionScRsp.Parser);
                }
            }
        }
        try
        {
            Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
            File.Copy(Path.Combine(repository, "Config/Custom/SwordTraining.json"), Path.Combine(scratch, "Custom/SwordTraining.json"), true);
            GameData.SwordTrainingConfig = ResourceManager.LoadCustomFile<SwordTrainingConfig>("SwordTraining", "SwordTraining")
                ?? throw new InvalidDataException("Missing SwordTraining.json");
            check("initial data has no run and locked routes stay locked",
                (await Query()).AJGOEJHKOKE == null && (await Start(0)).Retcode != 0 && (await Start(2)).Retcode != 0);
            var start = await Start(1);
            if (start.AJGOEJHKOKE == null)
            {
                check($"training guide can enter the first day (retcode {start.Retcode})", false);
                return;
            }
            check("the first route starts at turn 101 and cannot be overwritten",
                start.AJGOEJHKOKE?.GFAANLGDEOB.AFPHLNMGPHK == 101 && (await Start(1)).Retcode != 0);
            check("learning requirements, action whitelist and daily order are enforced",
                (await Learn(101)).Retcode != 0 && (await Plan(1, 1, 1, 7)).Retcode != 0 &&
                (await Plan(1, 1, 1)).Retcode != 0 && (await Phase(1)).Retcode != 0);
            check("an accepted plan is visible through the game query and cannot be replaced",
                (await Plan(1, 2, 3, 5)).Retcode == 0 && (await Plan(4, 4, 4, 4)).Retcode != 0 &&
                (await Query()).AJGOEJHKOKE.GFAANLGDEOB.NMIJKPKNPLE.JAJNHOKCAHH.SequenceEqual(new uint[] { 1, 2, 3, 5 }));
            check("confirming morning advances once",
                (await Phase(2)).Retcode != 0 && (await Phase(1)).Retcode == 0 && (await Phase(1)).Retcode != 0);
            for (var i = 2; i <= 4; i++) await Phase(i);
            var day2 = (await Query()).AJGOEJHKOKE;
            check("a full day advances the turn and the first skill is learned only once",
                day2.GFAANLGDEOB.AFPHLNMGPHK == 102 && day2.HCEAHMKBFFK.StatusList.Any(s => (int)s.EGBFNFCEPHD == 1 && s.Value >= 60)
                && (await Learn(101)).Retcode == 0 && (await Learn(101)).Retcode != 0 && (await Learn(102)).Retcode != 0);
            var before = player.Data.Hcoin;
            var seenFailure = false;
            for (var step = 0; step < 26; step++)
            {
                var game = (await Query()).AJGOEJHKOKE;
                if (game.FMIGOKIDKJL.OLHMHOOMGCK != null) break;
                if (game.GFAANLGDEOB.FKPDOHGKJJK == null)
                {
                    await PlayDay(game);
                    continue;
                }
                var exam = await Exam();
                check($"the examination uses a separate trial team (retcode {exam.Retcode})", exam.Retcode == 0 &&
                    exam.BattleInfo?.BattleAvatarList.Count == 1 && (await Exam()).Retcode != 0);
                if (exam.BattleInfo == null) return;
                if (!seenFailure)
                {
                    await Settle(exam.BattleInfo, BattleEndStatus.BattleEndLose);
                    var restored = await Send(CmdIds.SwordTrainingRestoreGameCsReq, new SwordTrainingRestoreGameCsReq(),
                        CmdIds.SwordTrainingRestoreGameScRsp, SwordTrainingRestoreGameScRsp.Parser);
                    check("a failed exam restores the checkpoint without settling", restored.Retcode == 0 &&
                        restored.AJGOEJHKOKE.IMGDMDDKHDL == 1 && player.Data.Hcoin == before);
                    seenFailure = true;
                    continue;
                }
                await Settle(exam.BattleInfo, BattleEndStatus.BattleEndWin);
                await Send(CmdIds.SwordTrainingExamResultConfirmCsReq, new SwordTrainingExamResultConfirmCsReq(),
                    CmdIds.SwordTrainingExamResultConfirmScRsp, SwordTrainingExamResultConfirmScRsp.Parser);
            }
            var choice = await Send(CmdIds.SwordTrainingSelectEndingCsReq,
                new SwordTrainingSelectEndingCsReq { PFOLEGLCLFE = 11 }, CmdIds.SwordTrainingSelectEndingScRsp,
                SwordTrainingSelectEndingScRsp.Parser);
            var confirmed = await Story(11);
            check($"the ending settles the route and unlocks the next one (choice {choice.Retcode}, confirm {confirmed.Retcode})",
                choice.Retcode == 0 && confirmed.Retcode == 0 && (await Query()).IEPANMCFKJL.Contains(1u) &&
                player.Data.Hcoin == before + GameData.RewardDataData[240011].Hcoin && (await Story(11)).Retcode != 0 &&
                (await Start(2)).Retcode == 0);
        }
        finally
        {
            player.Connection = null;
            GameData.SwordTrainingConfig = saved;
        }
    }
}
