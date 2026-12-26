using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;

internal static class GridFightEntranceRegression
{
    public static async Task Run(KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        if (!GameData.MainMissionData.ContainsKey(8047206))
        {
            Console.WriteLine("SKIP the GridFight console flow requires the season 2 guide.");
            return;
        }
        var player = new PlayerInstance(60818);
        await player.InitializeAsync();
        var missions = player.MissionManager ?? throw new InvalidOperationException("Missing mission manager.");
        missions.Data.EnableMissionOverride = true;
        player.Data.Level = 70;
        missions.Data.SetMainMissionStatus(1034109, MissionPhaseEnum.Finish);
        var connection = new ProbeConnection(peer) { Player = player };
        var old = missions.GetSubMissionInfo(803710003);
        var newer = missions.GetSubMissionInfo(803710005);
        if (old == null || newer == null)
        {
            check("GridFight guide has its tutorial sub-missions", false);
            return;
        }
        var oldType = old.FinishType;
        var newerType = newer.FinishType;
        Task<List<(ushort Id, byte[] Body)>> Send(int command, IMessage request)
        {
            var handler = HandlerManager.GetHandler(command) ?? throw new InvalidOperationException($"Missing handler {command}.");
            return capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
        }
        Task<List<(ushort Id, byte[] Body)>> Talk(int sub) => Send(CmdIds.FinishTalkMissionCsReq,
            new FinishTalkMissionCsReq { TalkStr = $"Mission_{sub}", SubMissionId = (uint)sub });
        bool Active(int sub) => missions.GetSubMissionStatus(sub) == MissionPhaseEnum.Accept;
        bool Done(int sub) => missions.GetSubMissionStatus(sub) == MissionPhaseEnum.Finish;
        SceneMapInfo Map(uint floorId) => GetSceneMapInfoScRsp.Parser.ParseFrom(new PacketGetSceneMapInfoScRsp(
            new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = floorId } } },
            player).Data).SceneMapInfo.Single();
        try
        {
            old.FinishType = MissionFinishTypeEnum.Unknown;
            newer.FinishType = MissionFinishTypeEnum.GridFightFinishSeasonTutorial;
            var lobby = await player.TryEnterScene(1000001, 0, false);
            player.Connection = connection;
            await capture(async () => await missions.AcceptMainMission(8037100));
            var guideMap = Map(10000000);
            check("GridFight's entry mission activates Jade's client-owned group in the Parlor Car",
                lobby.Success && Active(803710001) && guideMap.ClientGroupMissionInfo.SubMissionStatusList
                    .Any(sub => sub.Id == 803710001 && sub.Status == MissionStatus.MissionDoing) &&
                guideMap.MazeGroupList.Any(group => group.GroupId == 272) &&
                player.SceneInstance?.FloorInfo?.Groups.GetValueOrDefault(272) is { LoadSide: GroupLoadSideEnum.Client } jade &&
                jade.NPCList.Any(npc => npc.ID == 400001));
            var early = await Send(CmdIds.GridFightFinishTutorialCsReq, new GridFightFinishTutorialCsReq());
            check("a tutorial request before the console gets an answer without skipping the opening talk",
                early.Any(frame => frame.Id == CmdIds.GridFightFinishTutorialScRsp) && Active(803710001) &&
                early.All(frame => frame.Id != CmdIds.GridFightSyncTutorialProgressIdScNotify));
            await Talk(803710001);
            check("Jade moves the guide to Dewlight Pavilion", player.SceneInstance?.FloorId == 20322001 && Active(803710002));
            await Talk(803710002);
            var console = Map(20322001);
            check($"the floor change exposes the console and leaves the first tutorial active " +
                  $"(FSV={console.FloorSavedValueMap.GetValueOrDefault("FSV_370GridFight")})",
                Active(803710003) && console.MazeGroupList.Any(group => group.GroupId == 372) &&
                console.FloorSavedValueMap.GetValueOrDefault("FSV_370GridFight") == 1 &&
                player.SceneInstance?.FloorInfo?.Groups.GetValueOrDefault(372) is { LoadSide: GroupLoadSideEnum.Client } panel &&
                panel.PropList.Any(prop => prop.ID == 300001 && prop.PropID == 932));
            var dataFrames = await Send(CmdIds.GridFightGetDataCsReq, new GridFightGetDataCsReq());
            var data = GridFightGetDataScRsp.Parser.ParseFrom(
                dataFrames.Single(frame => frame.Id == CmdIds.GridFightGetDataScRsp).Body);
            var tutorials = data.SystemInfo.PermanentInfo.FBJMBJKMAJA;
            check("GridFight reports completed stage IDs per season and reconciles the older unknown gate",
                tutorials[1].MPJPLKKJNGE == 2 && tutorials[2].MPJPLKKJNGE == 2 &&
                Done(803710003) && Active(803710004) && !Done(803710005));
            await Talk(803710004);
            var finish = await Send(CmdIds.GridFightFinishTutorialCsReq, new GridFightFinishTutorialCsReq());
            var progress = finish.Where(f => f.Id == CmdIds.GridFightSyncTutorialProgressIdScNotify)
                .Select(f => GridFightSyncTutorialProgressIdScNotify.Parser.ParseFrom(f.Body)).SingleOrDefault();
            check("the advanced tutorial acknowledges the request and updates the correct season",
                Done(803710005) && Active(803710006) && progress is { LJNGPCKPJLF: 1, MPJPLKKJNGE: 2 } &&
                finish.Any(f => f.Id == CmdIds.GridFightFinishTutorialScRsp &&
                    GridFightFinishTutorialScRsp.Parser.ParseFrom(f.Body).Retcode == 0));
            var repeated = await Send(CmdIds.GridFightFinishTutorialCsReq, new GridFightFinishTutorialCsReq());
            check("a repeated guide completion cannot close the follow-up dialogue or double its rewards",
                Active(803710006) && repeated.All(frame => frame.Id != CmdIds.MissionRewardScNotify &&
                                                        frame.Id != CmdIds.GridFightSyncTutorialProgressIdScNotify));
            await Talk(803710006);
            if (missions.GetMainMissionStatus(8047206) != MissionPhaseEnum.Accept)
                await capture(async () => await missions.AcceptMainMission(8047206));
            // The next activity guide has its own map destination (ContentPackageConfig 171002).
            await capture(async () => await player.TryEnterScene(2032203, 0, false));
            await Talk(804720601);
            check("the season 2 guide waits at the same console", Active(804720602));
            var seasonTwo = await Send(CmdIds.GridFightFinishTutorialCsReq, new GridFightFinishTutorialCsReq());
            check($"the season 2 checkpoint reaches only its own closing dialogue (floor={player.SceneInstance?.FloorId})",
                Done(804720602) && Active(804720603) &&
                seasonTwo.Any(f => f.Id == CmdIds.GridFightSyncTutorialProgressIdScNotify &&
                    GridFightSyncTutorialProgressIdScNotify.Parser.ParseFrom(f.Body).LJNGPCKPJLF == 2));
            await Talk(804720603);
            check($"finishing both guides opens the GridFight activity-page shortcut " +
                  $"({missions.GetMainMissionStatus(8037100)}, {missions.GetMainMissionStatus(8047206)}, " +
                  $"unlock exists={GameData.FuncUnlockDataData.ContainsKey(9975)})",
                missions.GetMainMissionStatus(8037100) == MissionPhaseEnum.Finish &&
                missions.GetMainMissionStatus(8047206) == MissionPhaseEnum.Finish &&
                player.QuestManager?.FuncUnlockChecker.GetUnlockStatus(9975) == true);
        }
        finally
        {
            player.Connection = null;
            old.FinishType = oldType;
            newer.FinishType = newerType;
        }
    }
}
