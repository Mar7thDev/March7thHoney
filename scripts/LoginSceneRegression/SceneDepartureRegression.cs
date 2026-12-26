using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

internal static class SceneDepartureRegression
{
    public static async Task Run(Action<string, bool> check)
    {
        var player = new PlayerInstance(60879);
        await player.InitializeAsync();
        var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions");
        missions.Data.EnableMissionOverride = true;
        foreach (var (main, step) in new[] { (4010135, 401010571), (2000803, 200080301), (2000203, 200020116), (2021901, 202190102) })
        {
            missions.Data.SetMainMissionStatus(main, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(step, MissionPhaseEnum.Accept);
        }
        bool Doing(int id) => missions.Data.GetSubMissionStatus(id) == MissionPhaseEnum.Accept;
        bool Done(int id) => missions.Data.GetSubMissionStatus(id) == MissionPhaseEnum.Finish;

        var spawn = await player.TryEnterScene(1000001, 0, false);
        await missions.HandleFinishType(MissionFinishTypeEnum.LeaveFloor);
        await missions.HandleFinishType(MissionFinishTypeEnum.LeavePlane);
        check("a condition sweep cannot claim a departure from a different map", Doing(202190102));
        var invalid = await player.TryEnterScene(int.MaxValue, 0, false);
        var refreshed = await player.TryEnterScene(1000001, 0, false);
        check("initial load, a failed request and rebuilding the same room do not count as leaving",
            spawn.Success && !invalid.Success && refreshed.Success && Doing(401010571) && Doing(200080301) &&
            Doing(200020116));
        var rejected = await player.TryEnterScene(44305001, 0, false);
        check("recovery after a denied raid entry does not trigger a departure",
            !rejected.Success && Doing(401010571) && Doing(200080301));
        await player.TryEnterScene(1000001, 0, false);
        var floor = await player.TryEnterScene(1000002, 0, false);
        check("travel within a plane satisfies its original LeaveFloor objective only",
            floor.Success && Done(200080301) && Doing(401010571) && Doing(200020116));
        var other = await player.TryEnterScene(1000101, 0, false);
        check("travel to another plane reports departure from the source and leaves the destination goal open",
            other.Success && Done(401010571) && Doing(200020116));
        var same = await player.TryEnterScene(1000102, 0, false);
        check("another entrance on the same floor cannot satisfy LeavePlane", same.Success && Doing(200020116));
        var back = await player.TryEnterScene(1000001, 0, false);
        check("returning to the train satisfies the previous plane's departure", back.Success && Done(200020116));
    }
}
