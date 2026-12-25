using Newtonsoft.Json;

namespace March7thHoney.Data.Custom;

/// <summary>
///     The flying saucer and its vertical shooter Raiden (client namespaces RPG.Client.FlyingSaucer and
///     RPG.Client.LittleGame.Raiden, 5.0 story maps). The resource export does not name the tables it needs
///     (RaidenSkill, UFOSkin, MazePuzzleGPActionConfig), so Config/Custom/FlyingSaucer.json carries them, decoded from
///     the OSBETAWin4.8.51 DesignData; "_source" in the file says where each list comes from. Loaded from Config/Custom
///     on every boot and not stored in Resource.bin.
/// </summary>
public class FlyingSaucerConfig
{
    [JsonProperty("skills")] public List<RaidenSkillConfig> Skills { get; set; } = [];
    [JsonProperty("skins")] public List<FlyingSaucerSkinConfig> Skins { get; set; } = [];
    [JsonProperty("levels")] public List<RaidenLevelConfig> Levels { get; set; } = [];
    [JsonProperty("pickups")] public List<FlyingSaucerPickupConfig> Pickups { get; set; } = [];
    [JsonProperty("revivalCoins")] public List<RaidenRevivalCoinConfig> RevivalCoins { get; set; } = [];
    [JsonProperty("chests")] public List<RaidenChestConfig> Chests { get; set; } = [];

    public RaidenSkillConfig? GetSkill(int id) => Skills.FirstOrDefault(x => x.Id == id);

    public RaidenLevelConfig? GetLevel(int floorId, uint groupId, uint instanceId) =>
        Levels.FirstOrDefault(x => x.FloorId == floorId && x.GroupId == groupId && x.InstanceId == instanceId);
}

/// <summary>A RaidenSkill row (row type ActivityRaidenSkillRow).</summary>
public class RaidenSkillConfig
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("activeType")] public RaidenSkillActiveType ActiveType { get; set; }

    /// <summary>SkillTreePointLimit: talent points owned, spent ones included, before the skill can be bought.</summary>
    [JsonProperty("pointLimit")] public int PointLimit { get; set; }

    [JsonProperty("cost")] public int Cost { get; set; }

    /// <summary>SkillTreeUnlockCondition: talents that have to be unlocked first.</summary>
    [JsonProperty("prerequisites")] public List<int> Prerequisites { get; set; } = [];

    /// <summary>SkillTreeSkillGroup: the pickable skill this talent upgrades, 0 for none.</summary>
    [JsonProperty("relatedSkillId")] public int RelatedSkillId { get; set; }
}

/// <summary>The client's RPG.GameCore.RaidenSkillActiveType.</summary>
public enum RaidenSkillActiveType
{
    Pickable = 0,
    TalentPoint = 1,
    TopSkill = 2,
    WingmanSkill = 3
}

public class FlyingSaucerSkinConfig
{
    [JsonProperty("id")] public int Id { get; set; }

    /// <summary>The item that owns the skin; 0 for the default skin.</summary>
    [JsonProperty("itemId")] public int ItemId { get; set; }
}

/// <summary>A Raiden level the server confirms. Roller levels are confirmed by the client alone and are left out.</summary>
public class RaidenLevelConfig
{
    [JsonProperty("floorId")] public int FloorId { get; set; }
    [JsonProperty("groupId")] public int GroupId { get; set; }

    /// <summary>LittleGameList id inside the group.</summary>
    [JsonProperty("instanceId")] public int InstanceId { get; set; }

    /// <summary>Entity ids of the level's revive points, in level order.</summary>
    [JsonProperty("revivePoints")] public List<int> RevivePoints { get; set; } = [];
}

/// <summary>What the server does once a group property reaches a value (MazePuzzleGPActionConfig).</summary>
public class FlyingSaucerPickupConfig
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("floorId")] public int FloorId { get; set; }
    [JsonProperty("groupId")] public int GroupId { get; set; }
    [JsonProperty("property")] public string Property { get; set; } = "";
    [JsonProperty("value")] public int Value { get; set; }
    [JsonProperty("type")] public FlyingSaucerPickupType Type { get; set; }

    /// <summary>The skill a <see cref="FlyingSaucerPickupType.Skill" /> row unlocks. Not part of the client table.</summary>
    [JsonProperty("skillId")] public int SkillId { get; set; }
}

/// <summary>The client's RPG.GameCore.MazePuzzleGPActionType.</summary>
public enum FlyingSaucerPickupType
{
    None = 0,
    TalentPoint = 1,
    Skill = 2,
    HeartFragment = 3,
    RevivalCoin = 4
}

/// <summary>A ReviveCoin prop; its state property is 0 until it is picked up and 1 afterwards.</summary>
public class RaidenRevivalCoinConfig
{
    [JsonProperty("floorId")] public int FloorId { get; set; }
    [JsonProperty("groupId")] public int GroupId { get; set; }
    [JsonProperty("property")] public string Property { get; set; } = "";
}

/// <summary>A treasure chest inside a Raiden level (ChestGroupProperty): opened once the property has the value.</summary>
public class RaidenChestConfig
{
    [JsonProperty("chestId")] public int ChestId { get; set; }
    [JsonProperty("floorId")] public int FloorId { get; set; }
    [JsonProperty("groupId")] public int GroupId { get; set; }
    [JsonProperty("property")] public string Property { get; set; } = "";
    [JsonProperty("value")] public int Value { get; set; }
}
