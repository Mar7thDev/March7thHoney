using System.Reflection;
using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Avatar;
using March7thHoney.Enums.GridFight;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.GridFight;

public sealed class GridFightPrayQuestState
{
    public uint QuestId { get; init; }
    public uint Progress { get; set; }
    public uint TargetProgress { get; init; }
    public uint Status { get; set; }
    public uint RewardOrbId { get; init; }
    public uint PrayType { get; init; }
}

public sealed record GridFightPrayQuestSyncEvent(
    GridFightPrayQuestState Quest,
    bool IsAccept,
    GridFightOrbState? GrantedOrb,
    GridFightRewardApplication? Application = null);

/// <summary>
///     Season-2 Pray Quests and commissions (GridFightPrayQuest + GridFightPrayQuestFinishWay).
///     Covers PetPal commissions (10800101..10800304), Bonfire commissions (10800401..10800509),
///     and FateWhite / FateBlack quests (7320001..7330044). Only quests whose completion criteria
///     are observable from server session state are accepted.
/// </summary>
public sealed partial class GridFightSession
{
    private const uint PrayQuestStatusDoing = 1;
    private const uint PrayQuestStatusFinish = 2;
    private const uint PrayQuestTypeFateWhite = 1;
    private const uint PrayQuestTypeFateBlack = 2;
    private const uint PrayQuestTypePetPal = 3;
    private const uint CommissionTierOneOrbId = 203;
    private const uint CommissionTierTwoOrbId = 204;

    private static readonly HashSet<uint> PrayQuestUniqueTraits =
    [
        300102, 300202, 300302, 300402, 300502, 300602,
    ];

    private enum PrayQuestFinishKind
    {
        Unsupported = 0,
        MergeRole,
        CurCoinNum,
        EnterNodeLevel,
        GameplayTraitCnt,
        RefreshShopCnt,
        TraitInPreBattle,
        EnterNodeEquipCnt,
        KeepWinCount,
        PutRoleToBattlePos,
        RoleLuckChance,
        FinishBinaryBattle,
        BattleSpotLightRoleCnt,
        BattleRoleCnt,
        GlobalHpGreaterEqual,
        GlobalHpUnder,
        GameplayLevel,
        BattleNotPerfectWinCnt,
        BattlePerfectWinStreak,
        TraitRoleTotalStar,
        TraitLayerAtLeast,
        DressDifferentEquipCount,
        DressEquipByCategory,
        SettleBattleCnt,
        BattleWithRoleAndStar,
        RoleTopDamage,
        FinishPrayQuest,
    }

    private sealed record PrayQuestDef(
        uint PrayType,
        PrayQuestFinishKind Kind,
        uint Param1,
        uint Param2,
        uint TargetProgress,
        bool IsBackTrack,
        uint FinishBonus,
        IReadOnlyList<uint>? ParamIds = null);

    private static readonly IReadOnlyDictionary<uint, PrayQuestDef> PrayQuestDefinitions =
        new Dictionary<uint, PrayQuestDef>
        {
            // FateWhite (7320001..7320044)
            [7320001] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.TraitRoleTotalStar, 1013, 0, 5, true, 23140),
            [7320002] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.PutRoleToBattlePos, 1508, 3, 1, true, 352601),
            [7320003] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.PutRoleToBattlePos, 1509, 3, 1, true, 352602),
            [7320004] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.PutRoleToBattlePos, 1014, 3, 1, true, 352603),
            [7320005] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RefreshShopCnt, 1508, 0, 20, false, 1015),
            [7320006] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.DressDifferentEquipCount, 1509, 2, 5, true, 21044),
            [7320007] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.DressEquipByCategory, 1508, 0, 1, true, 352601,
                ParamIds: [3, 4, 10]),
            [7320008] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.KeepWinCount, 0, 0, 4, true, 21043),
            [7320009] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 3, false, 352603),
            [7320010] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.EnterNodeLevel, 6, 0, 1, false, 21054),
            [7320011] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.EnterNodeLevel, 8, 0, 1, false, 21055),
            [7320012] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.TraitLayerAtLeast, 2011, 0, 6, false, 35030102),
            [7320013] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.TraitLayerAtLeast, 2004, 0, 7, false, 35030808),
            [7320014] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.FinishBinaryBattle, 3, 0, 1, false, 21045),
            [7320015] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 4, false, 21054),
            [7320016] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 10, false, 21042),
            [7320017] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 6, false, 21055),
            [7320018] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 12, false, 21044),
            [7320019] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 12, false, 21054),
            [7320020] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 24, false, 21042),
            [7320021] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 20, false, 21055),
            [7320022] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 40, false, 21044),
            [7320023] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.PutRoleToBattlePos, 1015, 0, 1, true, 352604),
            [7320024] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.PutRoleToBattlePos, 1509, 3, 1, true, 352602),
            [7320025] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.PutRoleToBattlePos, 1509, 3, 1, true, 352602),
            [7320026] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RoleLuckChance, 500, 0, 1, false, 352607),
            [7320027] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.RoleLuckChance, 700, 0, 1, false, 352607),
            [7320028] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.KeepWinCount, 0, 0, 7, true, 21045),
            [7320029] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 10, false, 21042),
            [7320030] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.CurCoinNum, 0, 0, 60, true, 21042),
            [7320031] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 15, false, 21044),
            [7320032] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.CurCoinNum, 0, 0, 80, true, 21045),
            [7320033] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 30, false, 21047),
            [7320034] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.CurCoinNum, 0, 0, 120, true, 21047),
            [7320035] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.FinishBinaryBattle, 4, 0, 1, false, 21045),
            [7320036] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 14, false, 21045),
            [7320037] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.Unsupported, 0, 0, 9, false, 21044),
            [7320038] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.GameplayLevel, 9, 0, 1, true, 23141),
            [7320039] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.FinishBinaryBattle, 3, 0, 1, false, 21043),
            [7320040] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.BattleWithRoleAndStar, 1508, 2, 3, false, 352601),
            [7320041] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.BattleWithRoleAndStar, 1509, 2, 3, false, 352602),
            [7320042] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.BattleWithRoleAndStar, 1014, 2, 3, false, 352603),
            [7320043] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.BattleWithRoleAndStar, 1509, 2, 3, false, 352602),
            [7320044] = new(PrayQuestTypeFateWhite, PrayQuestFinishKind.BattleWithRoleAndStar, 1509, 2, 3, false, 352602),
            // FateBlack (7330001..7330044)
            [7330001] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.SettleBattleCnt, 0, 0, 2, false, 21046),
            [7330002] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.SettleBattleCnt, 0, 0, 2, false, 21049),
            [7330003] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.BattleNotPerfectWinCnt, 0, 0, 3, false, 21056),
            [7330004] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.BattleNotPerfectWinCnt, 0, 0, 3, false, 21057),
            [7330005] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.GlobalHpUnder, 50, 0, 1, true, 21046),
            [7330006] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.GlobalHpUnder, 25, 0, 1, true, 21049),
            [7330007] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.EnterNodeLevel, 8, 0, 1, false, 0),
            [7330008] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.EnterNodeLevel, 10, 0, 1, false, 0),
            [7330009] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 16, false, 0),
            [7330010] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 20, false, 0),
            [7330011] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330012] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 352608),
            [7330013] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330014] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330015] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 23142),
            [7330016] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330017] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.RoleTopDamage, 1014, 0, 1, false, 0),
            [7330018] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330019] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330020] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330021] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 0),
            [7330022] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 23145),
            [7330023] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 23143),
            [7330024] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 23144),
            [7330025] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352701, 0, 3, false, 352801),
            [7330026] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352702, 0, 6, false, 352802),
            [7330027] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352703, 0, 20, false, 352803),
            [7330028] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352704, 0, 1, false, 352804),
            [7330029] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352701, 0, 3, false, 352801),
            [7330030] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352702, 0, 6, false, 352802),
            [7330031] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352703, 0, 20, false, 352803),
            [7330032] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352704, 0, 1, false, 352804),
            [7330033] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 352606),
            [7330034] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 0, false, 23145),
            [7330035] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 80, false, 23146),
            [7330036] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 0, 0, 120, false, 23147),
            [7330037] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.SettleBattleCnt, 1, 0, 3, false, 23148),
            [7330038] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.SettleBattleCnt, 0, 0, 3, false, 23149),
            [7330039] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 2, 5, 1, false, 23150),
            [7330040] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.FinishPrayQuest, 0, 0, 4, false, 352705,
                ParamIds: [7330041, 7330042, 7330043, 7330044]),
            [7330041] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352701, 0, 3, false, 352801),
            [7330042] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352702, 0, 6, false, 352802),
            [7330043] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352703, 0, 20, false, 352803),
            [7330044] = new(PrayQuestTypeFateBlack, PrayQuestFinishKind.Unsupported, 352704, 0, 1, false, 352804),
            // PetPal commission quests (108001/108002/108003)
            [10800101] = new(PrayQuestTypePetPal, PrayQuestFinishKind.MergeRole, 2, 2, 1, false, 21061),
            [10800102] = new(PrayQuestTypePetPal, PrayQuestFinishKind.CurCoinNum, 0, 0, 50, true, 21061),
            [10800103] = new(PrayQuestTypePetPal, PrayQuestFinishKind.EnterNodeLevel, 6, 0, 1, false, 21061),
            [10800104] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GameplayTraitCnt, 0, 0, 5, true, 21061),
            [10800105] = new(PrayQuestTypePetPal, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 10, false, 21061),
            [10800201] = new(PrayQuestTypePetPal, PrayQuestFinishKind.EnterNodeLevel, 8, 0, 1, false, 21062),
            [10800202] = new(PrayQuestTypePetPal, PrayQuestFinishKind.TraitInPreBattle, 2, 2, 1, true, 21062),
            [10800203] = new(PrayQuestTypePetPal, PrayQuestFinishKind.EnterNodeEquipCnt, 2, 0, 8, false, 21062),
            [10800204] = new(PrayQuestTypePetPal, PrayQuestFinishKind.KeepWinCount, 0, 0, 5, true, 21062),
            [10800205] = new(PrayQuestTypePetPal, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 12, false, 21062),
            [10800301] = new(PrayQuestTypePetPal, PrayQuestFinishKind.EnterNodeLevel, 9, 0, 1, false, 21068),
            [10800302] = new(PrayQuestTypePetPal, PrayQuestFinishKind.PutRoleToBattlePos, 150402, 0, 1, true, 21063),
            [10800303] = new(PrayQuestTypePetPal, PrayQuestFinishKind.RoleLuckChance, 500, 0, 1, false, 21063),
            [10800304] = new(PrayQuestTypePetPal, PrayQuestFinishKind.CurCoinNum, 0, 0, 70, true, 21063),
            // Bonfire commission quests (108004/108005)
            [10800401] = new(PrayQuestTypePetPal, PrayQuestFinishKind.FinishBinaryBattle, 3, 0, 1, false, 0),
            [10800402] = new(PrayQuestTypePetPal, PrayQuestFinishKind.BattleSpotLightRoleCnt, 3, 0, 1, true, 0),
            [10800403] = new(PrayQuestTypePetPal, PrayQuestFinishKind.CurCoinNum, 0, 0, 80, true, 0),
            [10800404] = new(PrayQuestTypePetPal, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 30, false, 0),
            [10800405] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GlobalHpGreaterEqual, 90, 0, 1, true, 0),
            [10800406] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GlobalHpUnder, 40, 0, 1, true, 0),
            [10800407] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GameplayLevel, 9, 0, 1, true, 0),
            [10800408] = new(PrayQuestTypePetPal, PrayQuestFinishKind.BattleNotPerfectWinCnt, 1, 0, 3, false, 0),
            [10800409] = new(PrayQuestTypePetPal, PrayQuestFinishKind.BattlePerfectWinStreak, 0, 0, 4, false, 0),
            [10800501] = new(PrayQuestTypePetPal, PrayQuestFinishKind.FinishBinaryBattle, 3, 0, 1, false, 0),
            [10800502] = new(PrayQuestTypePetPal, PrayQuestFinishKind.BattleRoleCnt, 3, 0, 2, true, 0),
            [10800503] = new(PrayQuestTypePetPal, PrayQuestFinishKind.CurCoinNum, 0, 0, 100, true, 0),
            [10800504] = new(PrayQuestTypePetPal, PrayQuestFinishKind.RefreshShopCnt, 0, 0, 30, false, 0),
            [10800505] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GlobalHpGreaterEqual, 90, 0, 1, true, 0),
            [10800506] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GlobalHpUnder, 40, 0, 1, true, 0),
            [10800507] = new(PrayQuestTypePetPal, PrayQuestFinishKind.GameplayLevel, 10, 0, 1, true, 0),
            [10800508] = new(PrayQuestTypePetPal, PrayQuestFinishKind.BattleNotPerfectWinCnt, 1, 0, 3, false, 0),
            [10800509] = new(PrayQuestTypePetPal, PrayQuestFinishKind.BattlePerfectWinStreak, 0, 0, 4, false, 0),
        };

    private static readonly IReadOnlyDictionary<uint, IReadOnlyList<uint>> PetPalPrayQuestIds =
        new Dictionary<uint, IReadOnlyList<uint>>
        {
            [108001] = [10800101, 10800102, 10800103, 10800104, 10800105],
            [108002] = [10800201, 10800202, 10800203, 10800204, 10800205],
            [108003] = [10800301, 10800302, 10800303, 10800304],
        };

    private readonly List<GridFightPrayQuestState> _prayQuests = [];
    private readonly List<GridFightPrayQuestSyncEvent> _pendingPrayQuestUpdates = [];

    public IReadOnlyList<GridFightPrayQuestState> PrayQuests => _prayQuests;

    public static uint ResolveBonfireCommissionQuestId(uint eventId, uint optionId) => eventId switch
    {
        10800402 when optionId is >= 1 and <= 9 => 10800400u + optionId,
        10800502 when optionId is >= 1 and <= 9 => 10800500u + optionId,
        _ => 0u,
    };

    public static uint ResolveBonfireCommissionRewardOrbId(uint eventId) =>
        eventId == 10800502 && GameData.GridFightOrbData.ContainsKey(CommissionTierTwoOrbId)
            ? CommissionTierTwoOrbId
            : CommissionTierOneOrbId;

    /// <summary>Accepts a bonfire option's commission quest, falling back to its tier orb if unavailable.</summary>
    private GridFightRewardApplication AcceptBonfireCommission(uint eventId, uint optionId)
    {
        var questId = ResolveBonfireCommissionQuestId(eventId, optionId);
        var application = new GridFightRewardApplication { Success = true };
        if (questId == 0 || !AcceptPrayQuest(questId))
        {
            if (!TryAddOrb(ResolveBonfireCommissionRewardOrbId(eventId), out var orb))
                return new GridFightRewardApplication();
            application.AddedOrbs.Add(orb);
        }
        return application;
    }

    /// <summary>Accepts a random commission listed by the given PetPal effect (108001/108002/108003).</summary>
    internal bool AcceptPetPalPrayQuest(uint petPalEffectId)
    {
        if (!IsSeasonTwoRules) return false;
        if (!PetPalPrayQuestIds.TryGetValue(petPalEffectId, out var questIds) || questIds.Count == 0) return false;
        var candidates = questIds.Where(id => _prayQuests.All(quest => quest.QuestId != id)).ToList();
        if (candidates.Count == 0) return false;
        return AcceptPrayQuest(candidates[Random.Shared.Next(0, candidates.Count)]);
    }

    /// <summary>
    ///     Accepts one quest from the table. Quests whose finish condition cannot be verified server-side
    ///     are refused so a commission never becomes stuck.
    /// </summary>
    internal bool AcceptPrayQuest(uint questId)
    {
        if (!IsSeasonTwoRules) return false;
        if (!PrayQuestDefinitions.TryGetValue(questId, out var def)) return false;
        if (def.Kind == PrayQuestFinishKind.Unsupported) return false;
        if (def.Kind == PrayQuestFinishKind.FinishPrayQuest && def.ParamIds is { Count: > 0 } requiredQuestIds &&
            requiredQuestIds.Any(id => !PrayQuestDefinitions.TryGetValue(id, out var required) ||
                                       required.Kind == PrayQuestFinishKind.Unsupported))
            return false;
        if (_prayQuests.Any(quest => quest.QuestId == questId)) return false;

        var state = new GridFightPrayQuestState
        {
            QuestId = questId,
            Progress = 0,
            TargetProgress = def.TargetProgress,
            Status = PrayQuestStatusDoing,
            RewardOrbId = ResolvePrayQuestRewardOrb(questId, def),
            PrayType = def.PrayType,
        };
        _prayQuests.Add(state);
        _pendingPrayQuestUpdates.Add(new GridFightPrayQuestSyncEvent(state, true, null));

        if (def.IsBackTrack && EvaluateStateBasedPrayQuest(def) is { } initialProgress)
            AdvanceQuestProgress(state, initialProgress);

        return true;
    }

    public void EvaluatePrayQuests()
    {
        if (!IsSeasonTwoRules || _prayQuests.Count == 0) return;
        EvaluateStateBasedPrayQuests();
    }

    internal void NotifyPrayQuestsShopRefresh()
    {
        if (!IsSeasonTwoRules || _prayQuests.Count == 0) return;
        foreach (var quest in _prayQuests)
        {
            if (quest.Status != PrayQuestStatusDoing || !TryGetPrayQuestDef(quest, out var def)) continue;
            if (def.Kind != PrayQuestFinishKind.RefreshShopCnt) continue;
            if (def.Param1 != 0 && !Roles.Any(role => role.RoleId == def.Param1 && IsActivePosition(role.Position)))
                continue;
            AdvanceQuestProgress(quest, quest.Progress + 1);
        }
        EvaluateStateBasedPrayQuests();
    }

    internal void NotifyPrayQuestsBattleResolved(
        bool defeated,
        bool isPerfectFinish,
        GridFightNodeTypeEnum nodeType,
        uint encounterQuality)
    {
        if (!IsSeasonTwoRules || _prayQuests.Count == 0) return;
        foreach (var quest in _prayQuests)
        {
            if (quest.Status != PrayQuestStatusDoing || !TryGetPrayQuestDef(quest, out var def)) continue;
            switch (def.Kind)
            {
                case PrayQuestFinishKind.FinishBinaryBattle:
                    if (!defeated && nodeType == GridFightNodeTypeEnum.EliteBranch &&
                        encounterQuality >= def.Param1)
                        AdvanceQuestProgress(quest, quest.Progress + 1);
                    break;
                case PrayQuestFinishKind.BattleNotPerfectWinCnt:
                    if (!defeated && !isPerfectFinish)
                        AdvanceQuestProgress(quest, quest.Progress + 1);
                    break;
                case PrayQuestFinishKind.BattlePerfectWinStreak:
                    if (!defeated && isPerfectFinish)
                        AdvanceQuestProgress(quest, quest.Progress + 1);
                    else
                        AdvanceQuestProgress(quest, 0);
                    break;
                case PrayQuestFinishKind.SettleBattleCnt:
                    if (def.Param1 == 1 && (!isPerfectFinish || defeated)) break;
                    AdvanceQuestProgress(quest, quest.Progress + 1);
                    break;
                case PrayQuestFinishKind.BattleWithRoleAndStar:
                    if (Roles.Any(role => role.RoleId == def.Param1 && role.Star >= def.Param2 &&
                                          IsActivePosition(role.Position)))
                        AdvanceQuestProgress(quest, quest.Progress + 1);
                    break;
                case PrayQuestFinishKind.RoleTopDamage:
                    if (nodeType != GridFightNodeTypeEnum.Boss) break;
                    var top = LastBattleStatistics.RoleDamage
                        .OrderByDescending(row => row.Damage)
                        .FirstOrDefault();
                    if (top != null && top.RoleId == def.Param1)
                        AdvanceQuestProgress(quest, quest.Progress + 1);
                    break;
            }
        }
        EvaluateStateBasedPrayQuests();
    }

    internal void NotifyPrayQuestsNodeEntered()
    {
        if (!IsSeasonTwoRules || _prayQuests.Count == 0) return;
        foreach (var quest in _prayQuests)
        {
            if (quest.Status != PrayQuestStatusDoing || !TryGetPrayQuestDef(quest, out var def)) continue;
            uint? next = def.Kind switch
            {
                PrayQuestFinishKind.EnterNodeLevel => PlayerLevel >= def.Param1 ? 1u : 0u,
                PrayQuestFinishKind.EnterNodeEquipCnt => (uint)EquippedEquipmentByCategory(def.Param1),
                PrayQuestFinishKind.TraitLayerAtLeast => ResolveTraitLayer(def.Param1),
                _ => null,
            };
            if (next.HasValue)
                AdvanceQuestProgress(quest, next.Value);
        }
        EvaluateStateBasedPrayQuests();
    }

    internal void NotifyPrayQuestsRoleMerged(IReadOnlyList<GridFightRoleMergeStep> mergeSteps)
    {
        if (!IsSeasonTwoRules || _prayQuests.Count == 0 || mergeSteps.Count == 0) return;
        foreach (var quest in _prayQuests)
        {
            if (quest.Status != PrayQuestStatusDoing || !TryGetPrayQuestDef(quest, out var def)) continue;
            if (def.Kind != PrayQuestFinishKind.MergeRole) continue;
            var matched = mergeSteps.Any(step =>
                (GameData.GridFightRoleBasicInfoData.GetValueOrDefault(step.AddedRole.RoleId)?.Rarity ?? 0) ==
                def.Param1 && step.AddedRole.Star >= def.Param2);
            if (matched) AdvanceQuestProgress(quest, quest.Progress + 1);
        }
        EvaluateStateBasedPrayQuests();
    }

    private void EvaluateStateBasedPrayQuests()
    {
        foreach (var quest in _prayQuests)
        {
            if (quest.Status != PrayQuestStatusDoing || !TryGetPrayQuestDef(quest, out var def)) continue;
            if (EvaluateStateBasedPrayQuest(def) is { } nextProgress)
                AdvanceQuestProgress(quest, nextProgress);
        }
    }

    private uint? EvaluateStateBasedPrayQuest(PrayQuestDef def)
    {
        switch (def.Kind)
        {
            case PrayQuestFinishKind.CurCoinNum:
                return Gold;
            case PrayQuestFinishKind.GameplayTraitCnt:
                return (uint)ResolveTraitLayers().Values.Count(layer =>
                    layer.Layer > 0 && !PrayQuestUniqueTraits.Contains(layer.TraitId));
            case PrayQuestFinishKind.TraitInPreBattle:
                return (uint)ResolveTraitLayers().Values.Count(layer =>
                    layer.Layer > 0 && IsGoldTraitLayer(layer.TraitId, layer.Layer) &&
                    !PrayQuestUniqueTraits.Contains(layer.TraitId));
            case PrayQuestFinishKind.TraitRoleTotalStar:
                return (uint)Roles
                    .Where(role => IsActivePosition(role.Position) &&
                                   ResolveRoleTraitIds(role).Contains(def.Param1))
                    .Sum(role => (long)role.Star);
            case PrayQuestFinishKind.MergeRole:
                if (!def.IsBackTrack) return null;
                return Roles.Any(role =>
                    (GameData.GridFightRoleBasicInfoData.GetValueOrDefault(role.RoleId)?.Rarity ?? 0) == def.Param1 &&
                    role.Star >= def.Param2)
                    ? 1u
                    : 0u;
            case PrayQuestFinishKind.KeepWinCount:
                return KeepWinCount;
            case PrayQuestFinishKind.GameplayLevel:
                return PlayerLevel >= def.Param1 ? 1u : 0u;
            case PrayQuestFinishKind.GlobalHpGreaterEqual:
                return LineupHp >= def.Param1 ? 1u : 0u;
            case PrayQuestFinishKind.GlobalHpUnder:
                return LineupHp < def.Param1 ? 1u : 0u;
            case PrayQuestFinishKind.PutRoleToBattlePos:
                return Roles.Any(role => role.RoleId == def.Param1 && IsActivePosition(role.Position) &&
                                         (def.Param2 == 0 || role.Star >= def.Param2))
                    ? 1u
                    : 0u;
            case PrayQuestFinishKind.BattleSpotLightRoleCnt:
                return (uint)Roles.Count(role =>
                    IsActivePosition(role.Position) && role.Star >= def.Param1 &&
                    _spotLights.Any(spot => !spot.IsLoss && spot.RoleUniqueId == role.UniqueId));
            case PrayQuestFinishKind.BattleRoleCnt:
                return (uint)Roles.Count(role => IsActivePosition(role.Position) && role.Star >= def.Param1);
            case PrayQuestFinishKind.RoleLuckChance:
                return Roles.Any(role => IsActivePosition(role.Position) &&
                                         ResolveRoleLuckChance(role) >= def.Param1)
                    ? 1u
                    : 0u;
            case PrayQuestFinishKind.DressDifferentEquipCount:
                if (!Roles.Any(role => role.RoleId == def.Param1 && IsActivePosition(role.Position))) return 0u;
                return (uint)Roles
                    .Where(role => IsActivePosition(role.Position))
                    .SelectMany(role => GetEquippedEquipment(role))
                    .Select(equipment => equipment.EquipmentId)
                    .Where(equipmentId => GameData.GridFightEquipmentData.GetValueOrDefault(equipmentId)
                                              ?.EquipCategory == (GridFightEquipCategoryEnum)def.Param2)
                    .Distinct()
                    .Count();
            case PrayQuestFinishKind.DressEquipByCategory:
                if (def.ParamIds is not { Count: > 0 } categories) return 0u;
                return Roles
                    .Where(role => role.RoleId == def.Param1 && IsActivePosition(role.Position))
                    .SelectMany(role => GetEquippedEquipment(role))
                    .Any(equipment => GameData.GridFightEquipmentData.TryGetValue(equipment.EquipmentId, out var row) &&
                                      categories.Contains((uint)row.EquipCategory))
                    ? 1u
                    : 0u;
            case PrayQuestFinishKind.FinishPrayQuest:
                if (def.ParamIds is not { Count: > 0 } questIds) return 0u;
                return (uint)questIds.Count(id => _prayQuests.Any(quest =>
                    quest.QuestId == id && quest.Status == PrayQuestStatusFinish));
            default:
                return null;
        }
    }

    private static bool TryGetPrayQuestDef(GridFightPrayQuestState quest, out PrayQuestDef def)
    {
        if (PrayQuestDefinitions.TryGetValue(quest.QuestId, out var found))
        {
            def = found;
            return true;
        }
        def = null!;
        return false;
    }

    // Gold/Multicolor minimum layer thresholds from GridFightTraitLayer.
    private static readonly IReadOnlyDictionary<uint, uint> GoldOrMulticolorTraitMinLayer =
        new Dictionary<uint, uint>
        {
            [1001] = 6, [1002] = 4, [1003] = 6, [1004] = 3, [1005] = 4, [1006] = 5, [1007] = 7,
            [1008] = 6, [1009] = 3, [1010] = 5, [1011] = 6, [1012] = 7, [1013] = 4, [1014] = 2,
            [2001] = 7, [2002] = 6, [2003] = 7, [2004] = 7, [2005] = 6, [2006] = 6, [2007] = 6,
            [2008] = 6, [2009] = 4, [2011] = 6, [2012] = 5,
            [2501] = 5, [2502] = 5, [2503] = 5, [2504] = 5, [2505] = 5, [2506] = 5, [2507] = 5,
            [10131] = 4, [10132] = 4,
            [100102] = 6, [100202] = 7, [100302] = 7, [100402] = 5, [100502] = 6,
            [100702] = 4, [100802] = 5, [100902] = 4, [101002] = 4, [101102] = 4, [101202] = 4,
            [200102] = 7, [200202] = 7, [200302] = 6, [200402] = 6, [200502] = 6,
            [200602] = 6, [200702] = 6, [200802] = 6, [200902] = 6, [201002] = 6,
            [400102] = 2, [400202] = 2, [400302] = 2, [400402] = 1, [400502] = 1,
            [1003021] = 7, [1003022] = 7, [1003023] = 7,
        };

    // Equipment ExtraLuckChance bonuses in permille from GridFightEquipment GeneralPropertyList.
    private static readonly IReadOnlyDictionary<uint, uint> EquipmentExtraLuckChancePermille =
        new Dictionary<uint, uint>
        {
            [350204] = 50,
            [35051010] = 100, [35052003] = 100, [35052009] = 100, [355100902] = 150, [355200302] = 100,
            [352101] = 30, [352201] = 300,
            [352507] = 990, [353601] = 990,
            [35030104] = 100, [35030204] = 300, [35030304] = 300, [35030404] = 200,
            [35030405] = 100, [35030406] = 200, [35030407] = 100, [35030408] = 100,
            [47030406] = 200, [47030408] = 100,
            [35040104] = 200, [35040204] = 600, [35040304] = 600, [35040404] = 400,
            [35040405] = 200, [35040406] = 400, [35040407] = 200, [35040408] = 200,
            [47040406] = 400, [47040408] = 200,
            [352605] = 300, [352606] = 990, [352607] = 200, [352705] = 990, [352706] = 990,
            [35130999] = 50, [353104] = 200,
        };

    private static readonly PropertyInfo? TraitLayerQualityProperty =
        typeof(GridFightTraitLayerExcel).GetProperty("Quality") ??
        typeof(GridFightTraitLayerExcel).GetProperty("LayerColor");

    private static bool IsGoldTraitLayer(uint traitId, uint layer)
    {
        if (layer == 0 || !GameData.GridFightTraitLayerData.TryGetValue(traitId, out var rows) || rows.Count == 0)
            return false;

        if (TraitLayerQualityProperty != null && rows.TryGetValue(layer, out var row))
        {
            var raw = TraitLayerQualityProperty.GetValue(row);
            if (raw != null)
            {
                var label = raw.ToString();
                if (!string.IsNullOrEmpty(label))
                    return label.Equals("Gold", StringComparison.OrdinalIgnoreCase) ||
                           label.Equals("Multicolor", StringComparison.OrdinalIgnoreCase) ||
                           label.Equals("Prismatic", StringComparison.OrdinalIgnoreCase);
            }
        }

        return GoldOrMulticolorTraitMinLayer.TryGetValue(traitId, out var minGoldLayer) && layer >= minGoldLayer;
    }

    private int EquippedEquipmentByCategory(uint category) =>
        Roles
            .Where(role => IsActivePosition(role.Position))
            .SelectMany(role => GetEquippedEquipment(role))
            .Count(equipment => GameData.GridFightEquipmentData.GetValueOrDefault(equipment.EquipmentId)?.EquipCategory ==
                                (GridFightEquipCategoryEnum)category);

    /// <summary>Computes a role's ExtraLuckChance in permille from active scales and worn equipment.</summary>
    private uint ResolveRoleLuckChance(GridFightRoleState role)
    {
        var properties = new Dictionary<uint, uint>();
        GridFightManager.PopulateRolePropertyScales(properties, HasCyreneCombatEnhancement);
        ApplyInvestmentPropertyScales(properties);
        ApplyFateDivinerPropertyScales(properties, role.RoleId);
        ApplySpotLightPropertyScales(properties, role.UniqueId);
        ApplyPermanentRolePropertyScales(properties, role);
        ApplyTrailblazeProperties(properties);

        var luckChance = properties.GetValueOrDefault((uint)AvatarPropertyTypeEnum.ExtraLuckChance);
        foreach (var equipment in GetEquippedEquipment(role))
            luckChance += EquipmentExtraLuckChancePermille.GetValueOrDefault(equipment.EquipmentId);
        return luckChance;
    }

    private static bool TryResolvePrayBonusOrbId(uint bonusId, out uint orbId)
    {
        orbId = 0;
        if (bonusId == 0 || bonusId > uint.MaxValue - 100000) return false;
        var directId = bonusId + 100000;
        if (GameData.GridFightOrbData.TryGetValue(directId, out var direct) && direct.BonusID == bonusId)
        {
            orbId = directId;
            return true;
        }
        var match = GameData.GridFightOrbData.Values.FirstOrDefault(row => row.BonusID == bonusId);
        if (match == null) return false;
        orbId = match.OrbID;
        return true;
    }

    private static uint ResolvePrayQuestRewardOrb(uint questId, PrayQuestDef def)
    {
        if (def.FinishBonus != 0)
        {
            if (GameData.GridFightOrbData.ContainsKey(def.FinishBonus)) return def.FinishBonus;
            if (TryResolvePrayBonusOrbId(def.FinishBonus, out var orbId)) return orbId;
            if (GridFightSpecialFeatures.TryResolveBonus(def.FinishBonus, out var rewards))
                return rewards.FirstOrDefault(reward => reward.Type == GridFightBonusTypeEnum.Orb)?.ItemId ?? 0;
        }
        return questId is (>= 10800201 and <= 10800399) or (>= 10800501 and <= 10800599)
            ? CommissionTierTwoOrbId
            : CommissionTierOneOrbId;
    }

    private GridFightRewardApplication? GrantPrayQuestFinishReward(GridFightPrayQuestState quest)
    {
        if (TryGetPrayQuestDef(quest, out var def) && def.FinishBonus != 0 &&
            GridFightSpecialFeatures.TryResolveBonus(def.FinishBonus, out var rewards) && rewards.Count > 0)
        {
            var application = ApplySeasonTwoRewards(rewards);
            return application.Success ? application : null;
        }
        var orbId = quest.RewardOrbId != 0 ? quest.RewardOrbId : CommissionTierOneOrbId;
        if (!TryAddOrb(orbId, out var orb)) return null;
        var fallback = new GridFightRewardApplication { Success = true };
        fallback.AddedOrbs.Add(orb);
        return fallback;
    }

    private void AdvanceQuestProgress(GridFightPrayQuestState quest, uint rawProgress)
    {
        if (quest.Status != PrayQuestStatusDoing) return;
        var clamped = Math.Min(rawProgress, quest.TargetProgress);
        if (clamped == quest.Progress) return;
        if (clamped >= quest.TargetProgress)
        {
            var application = GrantPrayQuestFinishReward(quest);
            if (application == null) return;
            quest.Progress = clamped;
            quest.Status = PrayQuestStatusFinish;
            _pendingPrayQuestUpdates.Add(new GridFightPrayQuestSyncEvent(
                quest, false, application.AddedOrbs.FirstOrDefault(), application));
        }
        else
        {
            quest.Progress = clamped;
            _pendingPrayQuestUpdates.Add(new GridFightPrayQuestSyncEvent(quest, false, null));
        }
    }

    public IReadOnlyList<GridFightPrayQuestSyncEvent> TakePendingPrayQuestUpdates()
    {
        if (_pendingPrayQuestUpdates.Count == 0) return [];
        var copy = _pendingPrayQuestUpdates.ToList();
        _pendingPrayQuestUpdates.Clear();
        return copy;
    }
}

public sealed partial class GridFightManager
{
    private static AFCBKJEFKPG BuildPrayQuestProto(GridFightPrayQuestState quest)
    {
        var proto = new AFCBKJEFKPG
        {
            Id = quest.QuestId,
            Progress = quest.Progress,
            Status = (IBBDHFAEFNH)quest.Status,
            CCDGGDMHMLF = (BGMLEJCOFPK)quest.PrayType,
            MHBFIGLMLFG = quest.Status == 2,
        };
        if (quest.RewardOrbId != 0)
        {
            proto.CLHLMNAPLNC = new GridFightDropInfo();
            proto.CLHLMNAPLNC.DropList.Add(new GridFightDropEntry
            {
                DropType = GridFightDropType.Orb,
                ItemId = quest.RewardOrbId,
                Num = 1,
            });
        }
        return proto;
    }

    /// <summary>
    ///     Orders pray quests so the newest finished quest comes first; if none are finished,
    ///     the newest accepted quest comes first.
    /// </summary>
    internal static IEnumerable<AFCBKJEFKPG> BuildOrderedSettlePrayQuests(GridFightSession session)
    {
        return session.PrayQuests
            .Select((quest, acceptIndex) => (Quest: quest, AcceptIndex: acceptIndex))
            .OrderBy(entry => entry.Quest.Status == 2 ? 0 : 1)
            .ThenByDescending(entry => entry.AcceptIndex)
            .Select(entry => BuildPrayQuestProto(entry.Quest));
    }

    private void AppendPrayQuestUpdates(GridFightSyncUpdateResultScNotify notify, GridFightSession session)
    {
        session.EvaluatePrayQuests();
        var updates = session.TakePendingPrayQuestUpdates();
        if (updates.Count == 0) return;

        foreach (var entry in updates)
        {
            var proto = BuildPrayQuestProto(entry.Quest);
            var source = entry.IsAccept
                ? GridFightUpdateSrcType.KgridFightSrcPrayQuestAccept
                : entry.Quest.Status == 2
                    ? GridFightUpdateSrcType.KgridFightSrcPrayQuestFinish
                    : GridFightUpdateSrcType.KgridFightSrcNone;

            var result = new GridFightSyncResultData { UpdateSource = source };
            result.UpdateDynamicList.Add(new GridFightSyncData
            {
                CKNDFNACIPO = entry.IsAccept
                    ? new HJCAJKHNCDH { JNIOBAPDKLN = proto }
                    : new HJCAJKHNCDH { AIGPJLHBNEH = proto },
            });
            if (entry.Application != null)
            {
                AppendRewardApplication(result, entry.Application);
                AppendLeadingAcquiredRoles(result, entry.Application.RoleAcquisitions);
            }
            else if (entry.GrantedOrb != null)
                result.UpdateDynamicList.Add(new GridFightSyncData
                {
                    OrbInfo = new GridFightOrbSyncInfo
                    {
                        UniqueId = entry.GrantedOrb.UniqueId,
                        OrbItemId = entry.GrantedOrb.OrbItemId,
                    },
                });
            notify.ResultList.Add(result);
            if (entry.Application is { RoleAcquisitions.Count: > 0 })
            {
                AppendRoleAcquisitionMerges(notify, source, [], entry.Application.RoleAcquisitions, unlockEffects: true);
                AppendRoleDerivedStateResult(notify, source);
            }
        }
    }
}
