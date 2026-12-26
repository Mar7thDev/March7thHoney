using Google.Protobuf;
using March7thHoney.Command.Command;
using March7thHoney.Command.Command.Cmd;
using March7thHoney.Internationalization;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Newtonsoft.Json;

internal static class ActivityEntryRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var player = new PlayerInstance(60813);
        await player.InitializeAsync();
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        var missions = player.MissionManager ?? throw new InvalidOperationException("No mission manager");
        var oldSchedule = GameData.ActivityConfig;
        var oldRules = GameData.ContentAccess;
        async Task<T> Send<T>(int command, IMessage req, int response, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(command) ?? throw new InvalidOperationException($"Missing {command}");
            var frames = await capture(() => handler.OnHandle(connection, [], req.ToByteArray()));
            return parser.ParseFrom(frames.Last(f => f.Id == response).Body);
        }
        async Task<ContentPackageData> Query() => (await Send(CmdIds.ContentPackageGetDataCsReq,
            new ContentPackageGetDataCsReq(), CmdIds.ContentPackageGetDataScRsp, ContentPackageGetDataScRsp.Parser)).Data;
        Task<EnterSceneScRsp> Enter(uint content, uint entry) => Send(CmdIds.EnterSceneCsReq,
            new EnterSceneCsReq { EntryId = entry, SceneIdentifier = new SceneIdentifier { ContentId = content } },
            CmdIds.EnterSceneScRsp, EnterSceneScRsp.Parser);
        static ContentPackageStatus State(ContentPackageData data, uint content) =>
            data.ContentPackageList.Single(row => row.ContentId == content).Status;
        try
        {
            GameData.ContentAccess = JsonConvert.DeserializeObject<Dictionary<int, ContentAccessRule>>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ContentAccess.json"))) ?? [];
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            var schedule = await Send(CmdIds.GetActivityScheduleConfigCsReq, new GetActivityScheduleConfigCsReq(),
                CmdIds.GetActivityScheduleConfigScRsp, GetActivityScheduleConfigScRsp.Parser);
            foreach (var (module, panel) in new (uint, uint)[]
                     {
                         (5001501, 50015), (5001701, 50017), (5002202, 50022), (5003301, 50033), (7110201, 71102),
                         (5017001, 50170), (5017101, 50171), (5017102, 50171), (6002401, 60024), (2101301, 21013),
                         (1002101, 10191), (1002601, 10201), (1010801, 10200), (1006201, 10066)
                     })
                check($"activity {module} is advertised under ActivityConfig row {panel}",
                    schedule.ScheduleData.Any(row => row.ActivityId == module && row.PanelId == panel));
            missions.Data.EnableMissionOverride = true;
            player.Data.Level = 20;
            var locked = await Query();
            check("unreached stories below the early access level do not advertise a finished guide",
                State(locked, 150015) == ContentPackageStatus.None &&
                (await Enter(150015, 102010105)).Retcode != 0 && !missions.Data.RunningMainMissionIds.Contains(8024101));
            player.Data.Level = 21;
            var menu = await Query();
            var sender = new ProbeSender(player.Uid);
            var guide = new CommandActivity();
            var priorLanguage = I18NManager.LanguageOverride;
            try
            {
                foreach (var language in new[] { "CHS", "CHT", "EN" })
                {
                    I18NManager.LanguageOverride = language;
                    await guide.Show(new CommandArg("", sender, connection));
                    var index = sender.Messages.Last();
                    await guide.Show(new CommandArg("sword", sender, connection));
                    check($"activity guide lists routes and early access in {language} without changing the tracker",
                        index.Contains("galaxy") && index.Contains("saucer") && !index.Contains("Game.Command.Activity.") &&
                        sender.Messages.Last().Contains(I18NManager.Translate("Game.Command.Activity.Early")) &&
                        !sender.Messages.Last().Contains("Game.Command.Activity.") &&
                        missions.GetMainMissionStatus(8024101) == MissionPhaseEnum.None);
                }
            }
            finally { I18NManager.LanguageOverride = priorLanguage; }
            check("the early access menu offers the training, photography, rhythm and GridFight guides",
                new uint[] { 150015, 150017, 130013, 171002 }.All(id => State(menu, id) == ContentPackageStatus.Init));
            check("a new GridFight guide starts with Jade and cannot land directly at the later console",
                (await Enter(171002, 2032203)).Retcode != 0 && missions.GetMainMissionStatus(8037100) == MissionPhaseEnum.None);
            check("Our Wondrous Journey requires Equilibrium Trial III even for early access",
                State(menu, 150138) == ContentPackageStatus.None);
            missions.Data.SetMainMissionStatus(4020103, MissionPhaseEnum.Finish);
            check("the journey guide appears after its trial", State(await Query(), 150138) == ContentPackageStatus.Init);
            check("a different activity's destination cannot start the selected guide",
                (await Enter(150015, 1030601)).Retcode != 0 && (await Query()).CurContentId == 0);
            var entered = await Enter(150015, 102010105);
            var current = await Query();
            check("choosing the training entry changes the scene, arms the guide and tracks its first talk",
                entered.Retcode == 0 && entered.SceneIdentifier?.ContentId == 150015 &&
                player.SceneInstance?.ToProto().SceneIdentifier.ContentId == 150015 &&
                current.CurContentId == 150015 && State(current, 150015) == ContentPackageStatus.Doing &&
                missions.GetSubMissionStatus(802410101) == MissionPhaseEnum.Accept &&
                missions.Data.TrackingMainMissionId == 8024101);
            await capture(async () => await missions.HandleTalkStr("Mission_802410101"));
            var map = await Send(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 10201001, ContentId = 150015 } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser);
            // Group 275 is client-loaded. Its marker must be present in the map snapshot.
            var local = player.SceneInstance?.BuildClientFloorSavedData().GetValueOrDefault("FSV_SwordTrainingActivityEntry");
            var target = map.SceneMapInfo.Single(x => x.FloorId == 10201001);
            check($"the intro exposes the training NPC (live flag {local}, map flag " +
                $"{target.FloorSavedValueMap.GetValueOrDefault("FSV_SwordTrainingActivityEntry")})",
                local == 1 && target.MazeGroupList.Any(g => g.GroupId == 275));
            missions.Data.SetMainMissionStatus(3040020, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(304002003, MissionPhaseEnum.Accept);
            Task<FinishFirstTalkByPerformanceNpcScRsp> Meet(uint id) => Send(CmdIds.FinishFirstTalkByPerformanceNpcCsReq,
                new FinishFirstTalkByPerformanceNpcCsReq { PerformanceId = id }, CmdIds.FinishFirstTalkByPerformanceNpcScRsp,
                FinishFirstTalkByPerformanceNpcScRsp.Parser);
            check("first talk rejects an unknown performance without advancing the active objective",
                (await Meet(uint.MaxValue)).Retcode != 0 && missions.GetSubMissionStatus(304002003) == MissionPhaseEnum.Accept);
            check("a first meeting closes the matching story step and a repeat is harmless",
                (await Meet(504036001)).Retcode == 0 && (await Meet(504036001)).Retcode == 0 &&
                missions.GetSubMissionStatus(304002003) == MissionPhaseEnum.Finish);
            var conversations = await Send(CmdIds.GetFirstTalkByPerformanceNpcCsReq,
                new GetFirstTalkByPerformanceNpcCsReq { PerformanceIdList = { 504036001u, 504033012u } },
                CmdIds.GetFirstTalkByPerformanceNpcScRsp, GetFirstTalkByPerformanceNpcScRsp.Parser);
            check("the map restores only the performances this account has met",
                conversations.NpcMeetStatusList.Select(row => row.IsMeet).SequenceEqual([true, false]));
            missions.Data.SetMainMissionStatus(2021701, MissionPhaseEnum.Finish);
            missions.Data.SetMainMissionStatus(2022101, MissionPhaseEnum.Finish);
            missions.Data.SetMainMissionStatus(1021702, MissionPhaseEnum.Finish);
            check("meeting all real story gates releases the package", State(await Query(), 150015) == ContentPackageStatus.Release);
            check("a newly released package is cleared from both the save and the scene",
                player.ActivityManager?.CurrentContentId == 0 && player.SceneInstance?.ToProto().SceneIdentifier.ContentId == 0);
            missions.Data.EnableMissionOverride = false;
            check("mission-disabled accounts can reach the normal activity without replaying a guide",
                State(await Query(), 150017) == ContentPackageStatus.Release &&
                (await Enter(0, 102010102)).Retcode == 0 && (await Query()).CurContentId == 0);
        }
        finally
        {
            GameData.ContentAccess = oldRules;
            GameData.ActivityConfig = oldSchedule;
            player.Connection = null;
        }
    }
}
