using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;

internal static class ActivityEntranceRegression
{
    public static async Task Run(Action<string, bool> check)
    {
        var player = new PlayerInstance(60832);
        await player.InitializeAsync();
        var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions");
        var sceneData = player.SceneData ?? throw new InvalidOperationException("Missing scene state");
        var schedule = GameData.ActivityConfig;
        int[] modules = [5001202, 5001501, 5002202, 3000801];

        SceneMapInfo Map(int floor) => GetSceneMapInfoScRsp.Parser.ParseFrom(new PacketGetSceneMapInfoScRsp(
            new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = (uint)floor } } },
            player).Data).SceneMapInfo.Single();

        static bool Shows(SceneMapInfo map, int group) => map.MazeGroupList.Any(g => g.GroupId == group);

        try
        {
            var active = new ActivityConfig();
            foreach (var module in modules)
                active.ScheduleData.Add(new March7thHoney.Data.Custom.ActivityScheduleData
                    { ActivityId = module, BeginTime = 1, EndTime = uint.MaxValue });
            GameData.ActivityConfig = active;

            // The goto target may be requested while the player is still on another planet.
            foreach (var (floor, group, key, sub) in new (int, int, string, int)[]
                     {
                         (20321001, 196, "ActivityNpcOpen", 802210101),
                         (20321001, 303, "ActivityMapinfoOpen", 802210102),
                         (10201001, 275, "FSV_SwordTrainingActivityEntry", 802410101),
                         (10306001, 358, "MusicRhythmEntrance", 1802610101),
                         (10306001, 19, "MusicRhythm_Bird", 1802611001),
                         (10001001, 159, "MusicRhythm_PeiPei", 1802611101),
                         (10101001, 254, "MusicRhythm_Junk", 1802611201),
                         (10306001, 206, "MusicRhythm_SoulGlad", 1802611301),
                         (20004001, 191, "MusicRhythm_CatCake", 1802611401),
                         (20101001, 102, "MusicRhythm", 1802611501),
                         (10306001, 208, "MusicRhythm_SchoolJunk", 1802611601),
                         (10301001, 584, "MusicRhythm_Shooting", 1802611701),
                         (10301001, 585, "MusicRhythm_Hanu", 1802611801),
                         (20004001, 168, "SpaceZooEntrance", 801620103)
                     })
            {
                var entry = GameData.MapEntranceData.Values.Where(row => row.FloorID == floor).MinBy(row => row.ID)
                            ?? throw new InvalidOperationException($"Floor {floor} has no entrance");
                var scene = new SceneInstance(player, GameData.MazePlaneData[entry.PlaneID], floor, entry.ID);
                sceneData.FloorSavedData.Remove(floor);
                missions.Data.EnableMissionOverride = true;
                missions.Data.SetSubMissionStatus(sub, MissionPhaseEnum.Accept);
                var locked = Map(floor);
                check($"story gate {sub} keeps the remote and live {key} entrance closed until completion",
                    !Shows(locked, group) && locked.FloorSavedValueMap.GetValueOrDefault(key) == 0 &&
                    scene.BuildClientFloorSavedData().GetValueOrDefault(key) == 0);

                missions.Data.SetSubMissionStatus(sub, MissionPhaseEnum.Finish);
                var opened = Map(floor);
                check($"story gate {sub} makes {key} visible on both snapshots even on an older save",
                    Shows(opened, group) && opened.FloorSavedValueMap.GetValueOrDefault(key) == 1 &&
                    scene.BuildClientFloorSavedData().GetValueOrDefault(key) == 1 &&
                    !sceneData.FloorSavedData.ContainsKey(floor));

                missions.Data.SetSubMissionStatus(sub, MissionPhaseEnum.None);
                missions.Data.EnableMissionOverride = false;
                var free = Map(floor);
                check($"story-disabled {key} is discoverable before visiting floor {floor}",
                    Shows(free, group) && free.FloorSavedValueMap.GetValueOrDefault(key) == 1 &&
                    scene.BuildClientFloorSavedData().GetValueOrDefault(key) == 1 &&
                    !sceneData.FloorSavedData.ContainsKey(floor));
                sceneData.FloorSavedData[floor] = new() { [key] = 0 };
                check($"an explicit saved zero for {key} hides the remote and live entrance",
                    !Shows(Map(floor), group) && scene.BuildClientFloorSavedData().GetValueOrDefault(key) == 0);
                sceneData.FloorSavedData.Remove(floor);
            }

            missions.Data.EnableMissionOverride = true;
            missions.Data.SetSubMissionStatus(802410103, MissionPhaseEnum.Finish);
            check("either authored sword-training opener can restore its missing entrance switch",
                Shows(Map(10201001), 275));
            missions.Data.EnableMissionOverride = false;
            active.ScheduleData.RemoveAll(row => row.ActivityId == 5001202);
            check("a closed Clockie module is hidden despite a different content package on its floor",
                !Shows(Map(20321001), 196) && !Shows(Map(20321001), 303));
            GameData.ActivityConfig = schedule;

            missions.Data.EnableMissionOverride = true;
            missions.Data.SetMainMissionStatus(1054000, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(105400017, MissionPhaseEnum.None);
            sceneData.FloorSavedData.Remove(20503001);
            check("the first news marker stays hidden on an earlier step of the same main",
                !Shows(Map(20503001), 77));
            missions.Data.SetSubMissionStatus(105400017, MissionPhaseEnum.Accept);
            var news = Map(20503001);
            check("the active news tutorial exposes the map marker and the client-owned group objective",
                Shows(news, 77) && news.ClientGroupMissionInfo.SubMissionStatusList
                    .Any(s => s.Id == 105400017 && s.Status == MissionStatus.MissionDoing) &&
                news.FloorSavedValueMap.GetValueOrDefault("FSV_OfficeOpen") == 0);
            missions.Data.EnableMissionOverride = false;
            var unlocked = Map(20503001);
            check("the news interaction remains discoverable in story-disabled mode without rewriting the save",
                Shows(unlocked, 77) && unlocked.FloorSavedValueMap.GetValueOrDefault("FSV_OfficeOpen") == 1 &&
                missions.Data.GetSubMissionStatus(105400017) == MissionPhaseEnum.Accept &&
                !sceneData.FloorSavedData.ContainsKey(20503001));
        }
        finally
        {
            GameData.ActivityConfig = schedule;
        }
    }
}
