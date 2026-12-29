using March7thHoney.Data;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Player;

/// <summary>
///     Aeon Aha's global passive reads her SPD, so an owned Aha that is not in the team goes in the appended
///     battle avatar list.
/// </summary>
internal static class AhaGlobalPassiveRegression
{
    private const int AhaId = 1511;
    private const int BuffId = 151104;

    public static async Task Run(Action<string, bool> check)
    {
        check("the global passive table flags Aha as appended to battle",
            GameData.AvatarGlobalBuffConfigData.GetValueOrDefault(BuffId) is { AppendAvatarToBattle: true });

        var player = new PlayerInstance(61511);
        await player.InitializeAsync();
        await player.AvatarManager!.AddAvatar(AhaId, false, false);
        var others = player.AvatarManager.Data.FormalAvatars.Select(avatar => avatar.BaseAvatarId)
            .Where(id => id != AhaId).Distinct().Take(3).ToList();

        var without = await Battle(others);
        check("an unfielded Aha is appended, not fielded",
            without.BattleAvatarList.All(avatar => avatar.Id != AhaId) &&
            without.FFMMNDGMKMO.Select(avatar => avatar.Id).SequenceEqual([(uint)AhaId]) &&
            without.BuffList.Any(buff => buff.Id == BuffId));

        var with = await Battle([.. others, AhaId]);
        check("a fielded Aha is not sent twice",
            with.BattleAvatarList.Count(avatar => avatar.Id == AhaId) == 1 && with.FFMMNDGMKMO.Count == 0);

        async Task<March7thHoney.Proto.SceneBattleInfo> Battle(List<int> team)
        {
            player.LineupManager!.SetExtraLineup(March7thHoney.Proto.ExtraLineupType.LineupChallenge, team);
            await player.LineupManager.SetExtraLineup(March7thHoney.Proto.ExtraLineupType.LineupChallenge, false);
            var stage = GameData.StageConfigData.Values.First(row => row.TrialAvatarList.Count == 0);
            return new BattleInstance(player, player.LineupManager.GetCurLineup()!, [stage]).ToProto();
        }
    }
}
