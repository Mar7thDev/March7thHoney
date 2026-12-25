using Newtonsoft.Json;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Ember Hunt (余烬讨伐, client namespace RPG.Client.ChallengeChief): permanent boss challenges with three star
///     targets each. The client reads them from ExcelOutput/ChallengeChiefConfig, which the resource export does not
///     contain, so Config/Custom/ChallengeChief.json carries the columns the server needs under the column names of
///     ChallengeChiefConfigRow, decoded from the 4.8.51 client. Loaded from Config/Custom on every boot and not stored in Resource.bin.
/// </summary>
public class ChallengeChiefConfig
{
    [JsonProperty("Challenges")] public List<ChallengeChiefRow> Challenges { get; set; } = [];

    /// <summary>The BattleTargetConfig rows of the challenges; the cached table does not keep the comparison.</summary>
    [JsonProperty("BattleTargets")] public List<ChallengeChiefTargetRow> BattleTargets { get; set; } = [];

    public ChallengeChiefRow? GetChallenge(int id) =>
        id == 0 ? null : Challenges.FirstOrDefault(x => x.ChallengeId == id);

    public ChallengeChiefTargetRow? GetTarget(int id) => BattleTargets.FirstOrDefault(x => x.Id == id);
}

public class ChallengeChiefRow
{
    /// <summary>The id the client names the challenge by.</summary>
    [JsonProperty("ChallengeID")] public int ChallengeId { get; set; }

    [JsonProperty("EventID")] public int EventId { get; set; }
    [JsonProperty("MonsterID")] public int MonsterId { get; set; }

    /// <summary>
    ///     TemplateGroupID of the boss's monster template: the key the client's boss book marks as discovered.
    /// </summary>
    [JsonProperty("MonsterGroupID")] public int MonsterGroupId { get; set; }

    /// <summary>BattleTargetConfig ids, one star each.</summary>
    [JsonProperty("BattleTargetList")] public List<int> BattleTargetList { get; set; } = [];

    /// <summary>RewardData ids, by the index of the target that pays them.</summary>
    [JsonProperty("TargetRewardList")] public List<int> TargetRewardList { get; set; } = [];
}

public class ChallengeChiefTargetRow
{
    [JsonProperty("ID")] public int Id { get; set; }

    /// <summary>RPG.GameCore.ParamType by name: how the reported progress is compared with TargetParam.</summary>
    [JsonProperty("ParamType")] public string ParamType { get; set; } = "GreaterEqual";

    [JsonProperty("TargetParam")] public int TargetParam { get; set; }

    public bool IsReached(uint progress)
    {
        return ParamType switch
        {
            "LessEqual" => progress <= TargetParam,
            "Less" => progress < TargetParam,
            _ => progress >= TargetParam
        };
    }
}
