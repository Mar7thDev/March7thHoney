using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Challenge;
using March7thHoney.GameServer.Game.Challenge.Definitions;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.ChallengeHoriz;

/// <summary>
///     The node scene of an Our Wondrous Journey run. It lives in ChallengeManager.ChallengeInstance so that the
///     challenge entity loader and the battle hooks serve it like the other challenge modes; its state is saved with
///     the run, not in ChallengeData.
/// </summary>
public class ChallengeHorizInstance(
    PlayerInstance player,
    ChallengeHorizManager manager,
    ChallengeHorizChallengeRow config)
    : BaseChallengeInstance(player, new ChallengeStateData())
{
    /// <summary>The battle target list the other challenge modes put their star targets in.</summary>
    private const int BattleTargetListKey = 5;

    public ChallengeHorizChallengeRow Config { get; } = config;

    public override Dictionary<int, List<ChallengeConfigExcel.ChallengeMonsterInfo>> GetStageMonsters()
    {
        var monsters = new List<ChallengeConfigExcel.ChallengeMonsterInfo>();
        for (var i = 0; i < Config.ConfigList.Count; i++)
            monsters.Add(new ChallengeConfigExcel.ChallengeMonsterInfo(Config.ConfigList[i],
                Config.NpcMonsterIdList.ElementAtOrDefault(i), Config.EventIdList.ElementAtOrDefault(i)));
        return new Dictionary<int, List<ChallengeConfigExcel.ChallengeMonsterInfo>>
        {
            [Config.MazeGroupId] = monsters
        };
    }

    public override void OnBattleStart(BattleInstance battle)
    {
        base.OnBattleStart(battle);
        var helper = battle.Lineup.BaseAvatars?.Find(slot => slot.AssistUid != 0)?.AssistUid ?? 0;
        battle.ActivityResultValidator = request =>
            ReferenceEquals(Player.ChallengeManager?.ChallengeInstance, this) &&
            (request.EndStatus == BattleEndStatus.BattleEndQuit ||
             request.EndStatus is BattleEndStatus.BattleEndWin or BattleEndStatus.BattleEndLose &&
             request.Stt is { } stats && ChallengeSupport.Matches(stats, helper));

        foreach (var targetId in new[] { Config.ChallengeTargetId, Config.ChallengeColorTargetId })
            if (GameData.ChallengeHorizConfig.GetTarget(targetId) is { } target)
                battle.AddBattleTarget(BattleTargetListKey, target.Id, 0, target.TargetParam);

        foreach (var buffId in Config.DebuffIdList.Concat(Config.BuffIdList))
            battle.Buffs.Add(new MazeBuff(buffId, 1, -1) { WaveFlag = -1 });
        foreach (var (buffId, slot) in manager.GetTeamBuffs())
            battle.Buffs.Add(new MazeBuff(buffId, 1, slot) { WaveFlag = -1 });
    }

    public override async ValueTask OnBattleEnd(BattleInstance battle, PVEBattleResultCsReq req)
    {
        await manager.SettleNode(this, req);
    }
}
