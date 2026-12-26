using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Generated;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.Activities;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using AvatarData = March7thHoney.Database.Avatar.AvatarData;

internal static class AvatarEnhancementRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var stages = new Dictionary<int, int>
        {
            [1203] = 312039, [1222] = 312229, [1315] = 313152, [1317] = 313172
        };
        if (!stages.Keys.All(id => GameData.AvatarConfigData.GetValueOrDefault(id)?.SkillTree.ContainsKey(1) == true))
        {
            Console.WriteLine("SKIP Coda Amplification requires the season 4 enhancement trees.");
            return;
        }
        var schedule = GameData.ActivityConfig;
        var player = new PlayerInstance(650170);
        try
        {
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ??
                throw new InvalidDataException("Missing activity schedule.");
            await player.InitializeAsync();
            var avatars = player.AvatarManager ?? throw new InvalidOperationException("Missing avatar manager.");
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing mission manager.");
            var inventory = player.InventoryManager ?? throw new InvalidOperationException("Missing inventory manager.");
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage request)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Missing {id}.");
                return capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            }
            async Task<GetMissionStatusScRsp> Entry()
            {
                var frames = await Send(CmdIds.GetMissionStatusCsReq, new GetMissionStatusCsReq { MainMissionIdList = { 1000510 } });
                return GetMissionStatusScRsp.Parser.ParseFrom(frames.Single(frame => frame.Id == CmdIds.GetMissionStatusScRsp).Body);
            }
            async Task<GetAvatarDataScRsp> Roster()
            {
                var frames = await Send(CmdIds.GetAvatarDataCsReq, new GetAvatarDataCsReq { IsGetAll = true });
                return GetAvatarDataScRsp.Parser.ParseFrom(frames.Single(frame => frame.Id == CmdIds.GetAvatarDataScRsp).Body);
            }
            async Task<(SetAvatarEnhancedIdScRsp Response, AvatarPathData? Path)> Toggle(uint id, uint mode)
            {
                var frames = await Send(CmdIds.SetAvatarEnhancedIdCsReq,
                    new SetAvatarEnhancedIdCsReq { AvatarId = id, EnhancedId = mode });
                var reply = SetAvatarEnhancedIdScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.SetAvatarEnhancedIdScRsp).Body);
                var paths = frames.Where(f => f.Id == CmdIds.PlayerSyncScNotify)
                    .Select(f => PlayerSyncScNotify.Parser.ParseFrom(f.Body).AvatarSync)
                    .OfType<AvatarSync>().SelectMany(sync => sync.AvatarPathDataInfoList);
                return (reply, paths.FirstOrDefault(path => path.AvatarId == id));
            }

            var scheduleFrames = await Send(CmdIds.GetActivityScheduleConfigCsReq, new GetActivityScheduleConfigCsReq());
            var advertised = GetActivityScheduleConfigScRsp.Parser.ParseFrom(
                scheduleFrames.Single(frame => frame.Id == CmdIds.GetActivityScheduleConfigScRsp).Body);
            missions.Data.EnableMissionOverride = true;
            missions.Data.SetMainMissionStatus(1000510, MissionPhaseEnum.Accept);
            var hidden = await Entry();
            missions.Data.SetMainMissionStatus(1000510, MissionPhaseEnum.Finish);
            check("Coda Amplification advertises 5017001 on 50170 and reports the client's main mission gate",
                advertised.ScheduleData.Any(row => row.ActivityId == 5017001 && row.PanelId == 50170) &&
                hidden.UnfinishedMainMissionIdList.Contains(1000510) &&
                (await Entry()).FinishedMainMissionIdList.Contains(1000510));
            check("an unowned enhanced avatar cannot be obtained through a toggle",
                (await Toggle(1203, 1)).Response.Retcode != 0 && avatars.GetFormalAvatar(1203) == null);

            foreach (var id in stages.Keys)
                await capture(async () => await avatars.AddAvatar(id, false, false));
            var roster = await Roster();
            check("new season 4 avatars are enhanced and unrelated avatars keep the ordinary form",
                stages.Keys.All(id => roster.AvatarPathDataInfoList.Any(row => row.AvatarId == id && row.UnkEnhancedId == 1)) &&
                avatars.GetFormalAvatar(1001)?.GetCurPathInfo().EnhanceId == 0);

            var avatar = avatars.GetFormalAvatar(1203) ?? throw new InvalidOperationException("Missing Luocha.");
            var path = avatar.GetCurPathInfo();
            var config = GameData.AvatarConfigData[1203];
            int Point(int branch, int slot) => config.SkillTree[branch].Single(row => row.GetMultiPointId() == slot).PointID;
            path.GetSkillTree()[Point(1, 1)] = 4;
            path.GetSkillTree()[Point(1, 6)] = 1;
            path.Rank = 2;
            var invalid = await Toggle(1203, 17);
            check("an invalid enhancement never turns off the current branch or emits a misleading roster update",
                invalid.Response.Retcode != 0 && invalid.Path == null && path.EnhanceId == 1 &&
                (await Toggle(uint.MaxValue, 1)).Response.Retcode != 0);
            var off = await Toggle(1203, 0);
            check("switching off maps upgraded and unlocked traces by their anchor and keeps rank",
                off.Response is { Retcode: 0, GrowthAvatarId: 1203, UnkEnhancedId: 0 } &&
                off.Path is { UnkEnhancedId: 0, Rank: 2 } &&
                path.GetSkillTree().GetValueOrDefault(Point(0, 1)) == 4 &&
                path.GetSkillTree().GetValueOrDefault(Point(0, 6)) == 1 &&
                !path.GetSkillTree().ContainsKey(Point(1, 1)));
            path.GetSkillTree()[Point(0, 2)] = 5;
            var on = await Toggle(1203, 1);
            var lineup = player.LineupManager?.GetCurLineup() ?? throw new InvalidOperationException("Missing lineup.");
            var collection = new PlayerDataCollection(player.Data, inventory.Data, lineup);
            var battle = avatar.ToBattleProto(collection, 1203);
            check("switching back retains the upgraded branch and puts only enhanced point IDs into battle",
                on.Response is { Retcode: 0, GrowthAvatarId: 1203, UnkEnhancedId: 1 } &&
                on.Path?.UnkEnhancedId == 1 && battle.EnhancedId == 1 &&
                battle.SkilltreeList.Any(point => point.PointId == Point(1, 2) && point.Level == 5) &&
                battle.SkilltreeList.All(point => config.SkillTree[1].Any(row => row.PointID == point.PointId)));
            await Toggle(1203, 0);
            await Toggle(1203, 0);
            await capture(async () => await avatars.AddAvatar(1203, false, false));
            check("a duplicate grant and a repeated request preserve an explicit off selection",
                path.EnhanceId == 0 && path.GetSkillTree()[Point(0, 2)] == 5);

            // The 4.8.51 hint table names these stages, but the supplied AvatarDemoConfig omits their
            // actual demo rows. A stage row alone cannot authorize a trial party or reward.
            var missing = stages.Values.Where(stage => TrialActivityInstance.GetTrialStage(stage) == null).ToArray();
            foreach (var stage in missing)
            {
                var response = await Send(CmdIds.StartTrialActivityCsReq,
                    new StartTrialActivityCsReq { StageId = (uint)stage });
                var denied = StartTrialActivityScRsp.Parser.ParseFrom(response.Single(f => f.Id == CmdIds.StartTrialActivityScRsp).Body);
                check($"a missing Coda trial row {stage} cannot fabricate a battle, saved clear or claim",
                    denied.Retcode != 0 && player.BattleInstance == null &&
                    player.ActivityManager?.Data.TrialActivityData.Activities.All(x => x.StageId != stage) == true);
            }

            var db = DatabaseHelper.Instance ?? throw new InvalidOperationException("Missing temporary database.");
            db.SaveUidData(player.Uid);
            await using var sqlite = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await sqlite.OpenAsync();
            var restored = EntityStores.Map[typeof(AvatarData)].LoadAll(sqlite).OfType<AvatarData>()
                .Single(row => row.Uid == player.Uid).FindByAnyId(1203)?.GetCurPathInfo();
            check("the saved enhancement selection and both sets of trace IDs survive SQLite",
                restored?.EnhanceId == 0 && restored.GetSkillTree().GetValueOrDefault(Point(0, 2)) == 5 &&
                restored.EnhanceInfos[1].SkillTree.GetValueOrDefault(Point(1, 2)) == 5);
        }
        finally
        {
            GameData.ActivityConfig = schedule;
            player.Connection = null;
        }
    }
}
