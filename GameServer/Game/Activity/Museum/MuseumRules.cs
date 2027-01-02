using March7thHoney.Database.Museum;

namespace March7thHoney.GameServer.Game.Activity.Museum;

/// <summary>The turn arithmetic, as the 4.8 client computes it for its own preview.</summary>
public static class MuseumRules
{
    /// <summary>A phase is finished once the next one opened; the last one has no next, so its cost decides.</summary>
    public static bool IsPhaseFinished(IReadOnlyList<MuseumPhaseRow> phases, int phase, int current, long points)
    {
        if (phase <= 0) return false;
        if (phase < current) return true;
        var last = phases.MaxBy(row => row.MuseumPhaseID);
        return last is { RenewPointCost: > 0 } && phase == current && phase == last.MuseumPhaseID &&
               points >= last.RenewPointCost;
    }

    public static int AreaLevel(PlayerMuseumData data, int area) => data.AreaLevels.GetValueOrDefault(area, 1);

    public static int StatLevel(PlayerMuseumData data, int area, int stat) =>
        data.StatLevels.GetValueOrDefault(area * 10 + stat, 1);

    public static IEnumerable<int> OpenAreas(MuseumTables tables, int phase) =>
        tables.Phases.Where(row => row.MuseumPhaseID <= phase && row.UnlockAreaID > 0).Select(row => row.UnlockAreaID);

    private static IEnumerable<MuseumSkillRow> SkillsOf(MuseumTables tables, int area, IReadOnlyCollection<int> exhibits) =>
        tables.Exhibits.Where(item => item.AreaID == area && exhibits.Contains(item.ItemID))
            .SelectMany(item => item.ItemSkillList)
            .Select(id => tables.Skills.FirstOrDefault(skill => skill.ItemSkillID == id))
            .OfType<MuseumSkillRow>();

    public static int StatValue(MuseumTables tables, PlayerMuseumData data, int area, int stat,
        IReadOnlyCollection<int> exhibits)
    {
        var staff = data.Staff.Where(pair => pair.Value / 10 == area)
            .Sum(pair => tables.Staff.FirstOrDefault(row => row.ItemID == pair.Key) is { } row
                ? Pick(stat, row.StatsA, row.StatsB, row.StatsC)
                : 0);
        var level = StatLevel(data, area, stat);
        var bought = tables.Stats.FirstOrDefault(row => row.AreaID == area && row.StatsType == stat && row.Level == level)
            ?.StatsValue ?? 0;
        var percent = SkillsOf(tables, area, exhibits).Where(skill => skill.Type == "BaseStatsIncPercent")
            .Sum(skill => skill.TypeParameter.FirstOrDefault());
        return staff + bought * (percent + 100) / 100;
    }

    public static int StatRequirement(MuseumTables tables, PlayerMuseumData data, int area, int stat,
        IReadOnlyCollection<int> exhibits)
    {
        var level = AreaLevel(data, area);
        var row = tables.Areas.FirstOrDefault(x => x.AreaID == area && x.Level == level);
        var extra = tables.PhaseUpgrades.FirstOrDefault(x => x.MuseumPhaseID == data.Phase && x.AreaID == area);
        var required = (row == null ? 0 : Pick(stat, row.RequireStatsA, row.RequireStatsB, row.RequireStatsC)) +
                       (extra == null ? 0 : Pick(stat, extra.RequireStatsA, extra.RequireStatsB, extra.RequireStatsC));

        // The requirement skills carry (stat, value) pairs.
        var skills = SkillsOf(tables, area, exhibits).ToList();
        int Total(string type) => skills.Where(skill => skill.Type == type)
            .Sum(skill => skill.TypeParameter.Chunk(2).Where(pair => pair.Length == 2 && pair[0] == stat).Sum(pair => pair[1]));

        var flat = Math.Max(0, required + Total("StatsNeedIncAbs") - Total("StatsNeedDecAbs"));
        var scale = Math.Max(0, 100 + Total("StatsNeedIncPercent") - Total("StatsNeedDecPercent"));
        return flat * scale / 100;
    }

    public static int RequirementsMet(MuseumTables tables, PlayerMuseumData data, int area,
        IReadOnlyCollection<int> exhibits) => Enumerable.Range(1, 3).Count(stat =>
        StatValue(tables, data, area, stat, exhibits) >= StatRequirement(tables, data, area, stat, exhibits));

    /// <summary>
    ///     Target mission check. The parameter layouts are read from the table: AreaLevel is (1, level, area) and
    ///     PerfectTurn is (0 for one area or 1 for all areas, turns).
    /// </summary>
    public static bool MissionMet(MuseumMissionRow mission, PlayerMuseumData data, int exhibits)
    {
        var p = mission.TypeParameter;
        return mission.Type switch
        {
            "AreaLevel" when p.Length >= 3 => AreaLevel(data, p[2]) >= p[1],
            "StuffCnt" when p.Length >= 1 => data.Staff.Count >= p[0],
            "ExhibitCnt" when p.Length >= 1 => exhibits >= p[0],
            "PerfectTurn" when p.Length >= 2 =>
                (p[0] == 0 ? data.PerfectTurns.Values.DefaultIfEmpty().Max() : data.AllPerfectTurns) >= p[1],
            _ => false
        };
    }

    public static long AreaRenewPoints(MuseumTables tables, PlayerMuseumData data, int area,
        IReadOnlyCollection<int> exhibits)
    {
        var level = AreaLevel(data, area);
        var row = tables.Areas.FirstOrDefault(x => x.AreaID == area && x.Level == level);
        if (row == null) return 0;
        var extra = tables.PhaseUpgrades.FirstOrDefault(x => x.MuseumPhaseID == data.Phase && x.AreaID == area);
        var met = RequirementsMet(tables, data, area, exhibits);
        return (long)(row.RenewPoint + (extra?.RenewPoint ?? 0)) * tables.GradePercent[met] / 100;
    }

    /// <summary>Flat funds of the exhibit skills; every GainFunds row in the tables is a single value.</summary>
    public static long SkillFunds(MuseumTables tables, int area, IReadOnlyCollection<int> exhibits) =>
        SkillsOf(tables, area, exhibits).Where(skill => skill.Type == "GainFunds")
            .Sum(skill => (long)skill.TypeParameter.FirstOrDefault());

    public static (long Funds, long RenewPoints) Turn(MuseumTables tables, PlayerMuseumData data,
        IReadOnlyCollection<int> exhibits)
    {
        long funds = 0, renew = 0;
        foreach (var area in OpenAreas(tables, data.Phase))
        {
            var points = AreaRenewPoints(tables, data, area, exhibits);
            renew += points;
            funds += points * tables.FundsPerRenewPoint + SkillFunds(tables, area, exhibits);
        }

        return (funds, renew);
    }

    private static int Pick(int stat, int a, int b, int c) => stat switch { 1 => a, 2 => b, 3 => c, _ => 0 };
}
