using Newtonsoft.Json;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Version reward (client namespace RPG.Client.ActivityVersionReward, activity 50148): one reward per week in which the
///     player was active often enough. The rows belong to ExcelOutput/ActivityVersionReward, which the resource
///     export does not contain, so Config/Custom/ActivityVersionReward.json carries them under the same column names,
///     decoded from the 4.8.51 client. Loaded from Config/Custom on every boot and not stored in Resource.bin.
/// </summary>
public class ActivityVersionRewardConfig
{
    /// <summary>ConstValueCommon ActivityVersionReward_WeekCondition: active days that complete a week.</summary>
    [JsonProperty("WeekCondition")] public int WeekCondition { get; set; } = 5;

    [JsonProperty("Terms")] public List<ActivityVersionRewardTerm> Terms { get; set; } = [];
}

public class ActivityVersionRewardTerm
{
    [JsonProperty("ID")] public int Id { get; set; }

    /// <summary>The activity module whose schedule opens the term.</summary>
    [JsonProperty("ModuleID")] public int ModuleId { get; set; }

    /// <summary>RewardData ids of the first weeks, in order.</summary>
    [JsonProperty("RewardIDList")] public List<int> RewardIdList { get; set; } = [];

    /// <summary>RewardData id of every completed week after them.</summary>
    [JsonProperty("RewardIDRepeat")] public int RewardIdRepeat { get; set; }

    /// <summary>The client's TryGetRewardIDByIndex; indexes start at 1.</summary>
    public int GetRewardId(int index) => index <= RewardIdList.Count ? RewardIdList[index - 1] : RewardIdRepeat;
}
