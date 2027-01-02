using March7thHoney.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace March7thHoney.GameServer.Game.Activity.Museum;

public sealed record MuseumPhaseRow(int MuseumPhaseID, long RenewPointCost, int UnlockMissionID, int UnlockAreaID, long PhaseFund);

public sealed record MuseumAreaRow(int AreaID, int Level, int PhaseLimit, long FundCost, int RenewPoint,
    int RequireStatsA, int RequireStatsB, int RequireStatsC);

public sealed record MuseumPhaseUpgradeRow(int MuseumPhaseID, int AreaID, int RenewPoint, int RequireStatsA,
    int RequireStatsB, int RequireStatsC);

public sealed record MuseumStatsRow(int AreaID, int StatsType, int Level, int PhaseLimit, long FundCost, int StatsValue);

public sealed record MuseumStaffRow(int ItemID, int StatsA, int StatsB, int StatsC, int UnlockPhase, long RecruitPrice,
    int RecruitUnlockMission, bool IsInitial, int CollectedReward);

public sealed record MuseumExhibitRow(int ItemID, int AreaID, int[] ItemSkillList, int CollectedReward);

public sealed record MuseumTargetRow(int TargetID, int[] MuseumMissionList, int Order, int TriggerTurns, int TriggerPhase,
    string RewardType, int TypeParameter);

public sealed record MuseumMissionRow(int MuseumMissionID, string Type, int[] TypeParameter);

public sealed record MuseumSkillRow(int ItemSkillID, string Type, int[] TypeParameter);

public sealed record MuseumExhibitMissionRow(int MuseumItemID, int MissionID);

/// <summary>The official museum tables, read on first use.</summary>
public sealed class MuseumTables
{
    private static readonly Lazy<MuseumTables> Loaded = new(() => new MuseumTables());

    public static MuseumTables Instance => Loaded.Value;

    public IReadOnlyList<MuseumPhaseRow> Phases { get; } = Read<MuseumPhaseRow>("MuseumPhase.json");
    public IReadOnlyList<MuseumAreaRow> Areas { get; } = Read<MuseumAreaRow>("MuseumArea.json");
    public IReadOnlyList<MuseumPhaseUpgradeRow> PhaseUpgrades { get; } = Read<MuseumPhaseUpgradeRow>("MuseumPhaseUpgrade.json");
    public IReadOnlyList<MuseumStatsRow> Stats { get; } = Read<MuseumStatsRow>("MuseumStats.json");
    public IReadOnlyList<MuseumStaffRow> Staff { get; } = Read<MuseumStaffRow>("MuseumStuff.json");
    public IReadOnlyList<MuseumExhibitRow> Exhibits { get; } = Read<MuseumExhibitRow>("MuseumItem.json");
    public IReadOnlyList<MuseumSkillRow> Skills { get; } = Read<MuseumSkillRow>("MuseumItemSkillConfig.json");
    public IReadOnlyList<MuseumExhibitMissionRow> ExhibitMissions { get; } =
        Read<MuseumExhibitMissionRow>("EventMuseumItemConfig.json");

    public IReadOnlyList<MuseumTargetRow> Targets { get; } = Read<MuseumTargetRow>("MuseumTarget.json");
    public IReadOnlyList<MuseumMissionRow> Missions { get; } = Read<MuseumMissionRow>("MuseumMission.json");
    public int TargetUnlockMission { get; }

    /// <summary>Fund_Proportion / 100: the funds each renew point of an area earns in a turn.</summary>
    public int FundsPerRenewPoint { get; }

    /// <summary>Renew point percentage by the number of area stats that meet their requirement.</summary>
    public int[] GradePercent { get; }

    private MuseumTables()
    {
        var file = ResourcePaths.FindExcel("ConstValueCommon.json");
        var constants = file == null
            ? []
            : JArray.Parse(File.ReadAllText(file.FullName))
                .Where(row => row["ConstValueName"]?.ToString().Contains("Museum", StringComparison.Ordinal) == true)
                .ToDictionary(row => row["ConstValueName"]!.ToString(), row => row["Value"]?["IntValue"]?.Value<int>() ?? 0);
        int Constant(string name) => constants.GetValueOrDefault("Activity_Museum_" + name);
        TargetUnlockMission = constants.GetValueOrDefault("MuseumActivity_TargetUnlockMission");
        FundsPerRenewPoint = Constant("Fund_Proportion") / 100;
        GradePercent = [Constant("RenewPoint_C"), Constant("RenewPoint_B"), Constant("RenewPoint_A"), Constant("RenewPoint_S")];
    }

    private static List<T> Read<T>(string name)
    {
        var file = ResourcePaths.FindExcel(name);
        return file == null ? [] : JsonConvert.DeserializeObject<List<T>>(File.ReadAllText(file.FullName)) ?? [];
    }
}
