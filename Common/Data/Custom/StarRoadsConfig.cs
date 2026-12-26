using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Cosmos in a Box (匣中银河): client namespace RPG.Client.StarRoads, activity 50171. The tables and star maps are hot
///     update assets the resource export does not name, so Config/Custom/StarRoads.json carries what the server needs from
///     them. Loaded from Config/Custom on every boot and not stored in Resource.bin.
/// </summary>
public class StarRoadsConfig
{
    /// <summary>Hot ActivityPanel 50171 and the limited and resident modules in ActivityConfig.</summary>
    [JsonProperty("unlockLevel")] public int UnlockLevel { get; set; } = 21;
    [JsonProperty("activityModules")] public List<int> ActivityModules { get; set; } = [5017101, 5017102];

    /// <summary>ConstValueClient StarRoad_RoundToStepScale: days in a week, the period of the income.</summary>
    [JsonProperty("stepsPerRound")] public int StepsPerRound { get; set; } = 7;

    /// <summary>ConstValueClient StarRoad_LinkUnitLength.</summary>
    [JsonProperty("linkUnitLength")] public int LinkUnitLength { get; set; } = 100;

    /// <summary>ConstValueClient StarRoad_LinkUnitBasicCost.</summary>
    [JsonProperty("linkUnitCost")] public int LinkUnitCost { get; set; } = 2;

    /// <summary>ConstValueClient StarRoad_SingleTradeIncome; every trade resource's RoundGenCoin has the same value.</summary>
    [JsonProperty("tradeIncome")] public int TradeIncome { get; set; } = 2;

    [JsonProperty("galaxies")] public List<StarRoadsGalaxyConfig> Galaxies { get; set; } = [];

    /// <summary>The activity's quests in QuestData that count galaxy progress; the player claims them as usual.</summary>
    [JsonProperty("activityQuests")] public List<StarRoadsQuestConfig> ActivityQuests { get; set; } = [];

    [JsonProperty("quests")] public List<StarRoadsQuestConfig> Quests { get; set; } = [];
    [JsonProperty("conditions")] public List<StarRoadsConditionConfig> Conditions { get; set; } = [];
    [JsonProperty("officers")] public List<StarRoadsOfficerConfig> Officers { get; set; } = [];
    [JsonProperty("stories")] public List<StarRoadsStoryConfig> Stories { get; set; } = [];
    [JsonProperty("guides")] public List<StarRoadsGuideConfig> Guides { get; set; } = [];
    [JsonProperty("fictions")] public List<StarRoadsFictionConfig> Fictions { get; set; } = [];
    [JsonProperty("sequences")] public List<StarRoadsSequenceConfig> Sequences { get; set; } = [];
    [JsonProperty("storyResults")] public List<StarRoadsStoryResultConfig> StoryResults { get; set; } = [];
    [JsonProperty("effects")] public List<StarRoadsEffectConfig> Effects { get; set; } = [];
    [JsonProperty("techs")] public List<StarRoadsTechConfig> Techs { get; set; } = [];
    [JsonProperty("facilities")] public List<StarRoadsFacilityConfig> Facilities { get; set; } = [];
    [JsonProperty("satellites")] public List<StarRoadsSatelliteConfig> Satellites { get; set; } = [];
    [JsonProperty("projects")] public List<StarRoadsProjectConfig> Projects { get; set; } = [];
    [JsonProperty("starTypes")] public List<StarRoadsStarTypeConfig> StarTypes { get; set; } = [];
    [JsonProperty("baseLevels")] public List<StarRoadsBaseLevelConfig> BaseLevels { get; set; } = [];

    private Dictionary<uint, StarRoadsStarTypeConfig>? _starTypes;
    private Dictionary<(uint, uint), StarRoadsBaseLevelConfig>? _baseLevels;
    private Dictionary<uint, StarRoadsEffectConfig>? _effects;

    public StarRoadsGalaxyConfig? GetGalaxy(uint id) => Galaxies.FirstOrDefault(x => x.Id == id);
    public StarRoadsConditionConfig? GetCondition(uint id) => Conditions.FirstOrDefault(x => x.Id == id);
    public StarRoadsStoryConfig? GetStory(uint id) => Stories.FirstOrDefault(x => x.Id == id);
    public StarRoadsTechConfig? GetTech(uint id) => Techs.FirstOrDefault(x => x.Id == id);
    public StarRoadsFacilityConfig? GetFacility(uint id) => Facilities.FirstOrDefault(x => x.Id == id);
    public StarRoadsSatelliteConfig? GetSatellite(uint starType) => Satellites.FirstOrDefault(x => x.StarType == starType);
    public StarRoadsProjectConfig? GetProject(uint starType) => Projects.FirstOrDefault(x => x.StarType == starType);

    public StarRoadsOfficerConfig? GetOfficer(uint id, uint index) =>
        Officers.FirstOrDefault(x => x.Id == id && x.Index == index);

    public StarRoadsEffectConfig? GetEffect(uint id) =>
        (_effects ??= Effects.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public StarRoadsStarTypeConfig? GetStarType(uint id) =>
        (_starTypes ??= StarTypes.ToDictionary(x => x.Id)).GetValueOrDefault(id);

    public StarRoadsBaseLevelConfig? GetBaseLevel(uint baseId, uint level) =>
        (_baseLevels ??= BaseLevels.ToDictionary(x => (x.BaseId, x.Level))).GetValueOrDefault((baseId, level));

    /// <summary>
    ///     The base row a body of this star type has. A body without a base uses its star type's root base; satellites have
    ///     a single row, at level 0.
    /// </summary>
    public StarRoadsBaseLevelConfig? GetBase(uint starType, uint baseId, uint level)
    {
        if (baseId == 0) baseId = GetStarType(starType)?.BaseId ?? 0;
        return GetBaseLevel(baseId, level) ?? GetBaseLevel(baseId, 0);
    }
}

public class StarRoadsGalaxyConfig
{
    [JsonProperty("id")] public uint Id { get; set; }

    /// <summary>Coins a galaxy starts with (StarRoadLevelConfig.InitialFund).</summary>
    [JsonProperty("initialFund")] public int InitialFund { get; set; }
    [JsonProperty("width")] public int Width { get; set; }
    [JsonProperty("height")] public int Height { get; set; }
    [JsonProperty("themeResources")] public Dictionary<uint, int> ThemeResources { get; set; } = [];

    [JsonProperty("theme")]
    [JsonConverter(typeof(StringEnumConverter))]
    public StarRoadsTheme Theme { get; set; }

    /// <summary>StarRoadCondition.InTheme names the Theme row id, distinct from the ThemeType enum.</summary>
    [JsonProperty("themeId")] public uint ThemeId { get; set; }

    /// <summary>StarRoadCondition ids that must all hold before the galaxy can be entered.</summary>
    [JsonProperty("unlockConditions")] public List<uint> UnlockConditions { get; set; } = [];

    [JsonProperty("initOfficers")] public List<uint> InitOfficers { get; set; } = [];

    /// <summary>StarRoadStageQuest rows in order. The galaxy is finished with its last stage.</summary>
    [JsonProperty("stages")] public List<StarRoadsStageConfig> Stages { get; set; } = [];

    [JsonProperty("sectors")] public List<StarRoadsSectorConfig> Sectors { get; set; } = [];
    [JsonProperty("instances")] public List<StarRoadsInstanceConfig> Instances { get; set; } = [];
}

public class StarRoadsStageConfig
{
    [JsonProperty("index")] public uint Index { get; set; }
    [JsonProperty("quests")] public List<uint> Quests { get; set; } = [];
}

/// <summary>An area of the star map, the union of its circles.</summary>
public class StarRoadsSectorConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("isElection")] public bool IsElection { get; set; }
    [JsonProperty("fleetPortBuildArea")] public bool FleetPortBuildArea { get; set; }
    [JsonProperty("pollution")] public bool Pollution { get; set; }

    /// <summary>The beast's star when this is a sector it holds (StarRoadDitingSectorComponentConfig).</summary>
    [JsonProperty("bossId")] public uint BossId { get; set; }

    /// <summary>[x, y, radius] of each circle.</summary>
    [JsonProperty("points")] public List<List<int>> Points { get; set; } = [];

    public bool Contains(int x, int y) => Points.Any(p =>
    {
        long dx = p[0] - x, dy = p[1] - y, radius = p[2];
        return dx * dx + dy * dy <= radius * radius;
    });
}

/// <summary>A body placed on the star map when a galaxy is entered.</summary>
public class StarRoadsInstanceConfig
{
    [JsonProperty("id")] public uint Id { get; set; }

    /// <summary>StarRoadStarType id.</summary>
    [JsonProperty("starType")] public uint StarType { get; set; }

    [JsonProperty("function")] public StarRoadsFunction Function { get; set; }
    [JsonProperty("x")] public int X { get; set; }
    [JsonProperty("y")] public int Y { get; set; }
    [JsonProperty("level")] public uint Level { get; set; }
    [JsonProperty("baseId")] public uint BaseId { get; set; }

    /// <summary>StarRoadCamp a broadcaster starts in: 1 player, 2 enemy, 0 not on air.</summary>
    [JsonProperty("camp")] public uint Camp { get; set; }

    /// <summary>Election theme: the support a planet can give and what the opponent starts with.</summary>
    [JsonProperty("likeSlots")] public uint LikeSlots { get; set; }

    [JsonProperty("enemyLikes")] public uint EnemyLikes { get; set; }

    /// <summary>Beast theme: strength of the beast on this star.</summary>
    [JsonProperty("enemyCount")] public int EnemyCount { get; set; }
}

public class StarRoadsQuestConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("galaxy")] public uint Galaxy { get; set; }

    [JsonProperty("type")]
    [JsonConverter(typeof(StringEnumConverter))]
    public StarRoadsFinishType Type { get; set; }

    [JsonProperty("param1")] public uint Param1 { get; set; }
    [JsonProperty("param2")] public uint Param2 { get; set; }
    [JsonProperty("param3")] public uint Param3 { get; set; }
    [JsonProperty("list")] public List<uint> List { get; set; } = [];
    [JsonProperty("progress")] public uint Progress { get; set; }
}

public class StarRoadsConditionConfig
{
    [JsonProperty("id")] public uint Id { get; set; }

    /// <summary>The client's StarRoadConditionType by name.</summary>
    [JsonProperty("type")] public string Type { get; set; } = "";

    [JsonProperty("param1")] public uint Param1 { get; set; }
    [JsonProperty("param2")] public uint Param2 { get; set; }
    [JsonProperty("list")] public List<uint> List { get; set; } = [];
}

/// <summary>One commission of an officer. Finishing its quest grants the effects and moves the officer to the next index.</summary>
public class StarRoadsOfficerConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("index")] public uint Index { get; set; }
    [JsonProperty("quest")] public uint Quest { get; set; }
    [JsonProperty("effects")] public List<uint> Effects { get; set; } = [];
}

/// <summary>StarRoadGuide and StarRoadNewGuide have separate ids but share the same completion request.</summary>
public sealed class StarRoadsGuideConfig
{
    public uint Id { get; set; }
    public uint Galaxy { get; set; }
    public string Trigger { get; set; } = "";
    public uint Param { get; set; }
    public List<uint> Requires { get; set; } = [];
}

public sealed class StarRoadsFictionConfig
{
    public uint Id { get; set; }
    public uint Galaxy { get; set; }
    public uint Root { get; set; }
    public List<StarRoadsFictionSequenceConfig> Sequences { get; set; } = [];
}

public sealed class StarRoadsFictionSequenceConfig
{
    public uint Id { get; set; }
    public List<uint> Next { get; set; } = [];
    public uint Ending { get; set; }
}

public class StarRoadsStoryConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("galaxy")] public uint Galaxy { get; set; }
    [JsonProperty("sequence")] public uint Sequence { get; set; }

    /// <summary>The client's StarRoadStoryTriggerType and StarRoadStoryUnlockType by name.</summary>
    [JsonProperty("trigger")] public string Trigger { get; set; } = "";

    [JsonProperty("triggerParam")] public uint TriggerParam { get; set; }
    [JsonProperty("unlock")] public string Unlock { get; set; } = "";
    [JsonProperty("unlockParam")] public uint UnlockParam { get; set; }
}

/// <summary>A dialogue sequence: what follows it, or what each of its options leads to.</summary>
public class StarRoadsSequenceConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("next")] public uint Next { get; set; }
    [JsonProperty("result")] public uint Result { get; set; }
    [JsonProperty("options")] public List<StarRoadsSequenceOptionConfig> Options { get; set; } = [];
    [JsonProperty("branches")] public List<StarRoadsSequenceBranchConfig> Branches { get; set; } = [];
}

public class StarRoadsSequenceOptionConfig
{
    [JsonProperty("index")] public uint Index { get; set; }
    [JsonProperty("next")] public uint Next { get; set; }
    [JsonProperty("result")] public uint Result { get; set; }
}

public class StarRoadsSequenceBranchConfig
{
    [JsonProperty("index")] public uint Index { get; set; }

    /// <summary>StarRoadCondition id, 0 for the default branch.</summary>
    [JsonProperty("condition")] public uint Condition { get; set; }

    [JsonProperty("next")] public uint Next { get; set; }
}

public class StarRoadsStoryResultConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("effects")] public List<uint> Effects { get; set; } = [];
}

public class StarRoadsEffectConfig
{
    [JsonProperty("id")] public uint Id { get; set; }

    [JsonProperty("type")]
    [JsonConverter(typeof(StringEnumConverter))]
    public StarRoadsEffectType Type { get; set; }

    [JsonProperty("param1")] public uint Param1 { get; set; }
    [JsonProperty("param2")] public uint Param2 { get; set; }
    [JsonProperty("list")] public List<uint> List { get; set; } = [];
}

public class StarRoadsTechConfig
{
    [JsonProperty("id")] public uint Id { get; set; }

    /// <summary>The galaxy that has to be finished first (StarRoadTechUnlockType.Galaxy).</summary>
    [JsonProperty("unlockGalaxy")] public uint UnlockGalaxy { get; set; }

    [JsonProperty("cost")] public uint Cost { get; set; }
    [JsonProperty("effects")] public List<uint> Effects { get; set; } = [];
}

public class StarRoadsFacilityConfig
{
    [JsonProperty("unlock")] public List<uint> Unlock { get; set; } = [];
    [JsonProperty("buildCondition")] public string BuildCondition { get; set; } = "";
    [JsonProperty("resources")] public List<uint> Resources { get; set; } = [];
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("cost")] public int Cost { get; set; }
    [JsonProperty("effects")] public List<uint> Effects { get; set; } = [];
}

public class StarRoadsSatelliteConfig
{
    [JsonProperty("starType")] public uint StarType { get; set; }

    [JsonProperty("type")]
    [JsonConverter(typeof(StringEnumConverter))]
    public StarRoadsSatelliteType Type { get; set; }

    [JsonProperty("param1")] public int Param1 { get; set; }
    [JsonProperty("param2")] public int Param2 { get; set; }
    [JsonProperty("buyCost")] public int BuyCost { get; set; }
    [JsonProperty("buildLimit")] public int BuildLimit { get; set; }
    [JsonProperty("unlock")] public List<uint> Unlock { get; set; } = [];
    [JsonProperty("buyConditions")] public List<uint> BuyConditions { get; set; } = [];
    [JsonProperty("defaultUnlock")] public bool DefaultUnlock { get; set; }
}

public class StarRoadsProjectConfig
{
    [JsonProperty("starType")] public uint StarType { get; set; }

    /// <summary>The project counts linked stars that produce one of these.</summary>
    [JsonProperty("resources")] public List<uint> Resources { get; set; } = [];

    [JsonProperty("progress")] public int Progress { get; set; }
}

public class StarRoadsStarTypeConfig
{
    [JsonProperty("developments")] public List<uint> Developments { get; set; } = [];
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("function")] public StarRoadsFunction Function { get; set; }
    [JsonProperty("baseId")] public uint BaseId { get; set; }
}

public class StarRoadsBaseLevelConfig
{
    [JsonProperty("slots")] public int Slots { get; set; }
    [JsonProperty("conditions")] public List<uint> Conditions { get; set; } = [];
    [JsonProperty("baseId")] public uint BaseId { get; set; }
    [JsonProperty("level")] public uint Level { get; set; }
    [JsonProperty("cost")] public int Cost { get; set; }
    [JsonProperty("upkeep")] public int Upkeep { get; set; }

    /// <summary>StarRoadResource id to amount.</summary>
    [JsonProperty("inputs")] public Dictionary<uint, uint> Inputs { get; set; } = [];

    [JsonProperty("outputs")] public Dictionary<uint, uint> Outputs { get; set; } = [];
}

/// <summary>The client's RPG.GameCore.StarRoadStarFunctionType.</summary>
public enum StarRoadsFunction
{
    Colonial = 0,
    Satellite = 1,
    Project = 2,
    BigColonial = 3
}

/// <summary>The client's RPG.GameCore.StarRoadThemeType.</summary>
public enum StarRoadsTheme
{
    None = 0,
    Election = 1,
    Purify = 2,
    FastFood = 3,
    DitingBeast = 4,
    Pollution = 5,
    TutorialStageOne = 6,
    TutorialStageTwo = 7
}

/// <summary>The client's RPG.GameCore.StarRoadSatelliteType.</summary>
public enum StarRoadsSatelliteType
{
    Repeater = 0,
    Broadcaster = 1,
    LoudSpeaker = 2,
    Portal = 3,
    LiveBase = 4,
    PollutionAbsorber = 5,
    WaterDistributor = 6,
    CommandShip = 7,
    FleetPort = 8,
    TradeAlliance = 9,
    EndPoint = 10
}

/// <summary>The client's RPG.GameCore.StarRoadEffectType.</summary>
public enum StarRoadsEffectType
{
    None = 0,
    OpenVision = 1,
    AddOfficer = 2,
    GrantResource = 3,
    OpenRegionVision = 4,
    ExtendLinkDistance = 5,
    StarTypeIncreaseOutputResource = 6,
    BaseTypeIncreaseOutputResource = 7,
    StarTypeReduceMaintenance = 8,
    BaseTypeReduceMaintenance = 9,
    SatelliteBuildCostReduce = 10,
    StarTypeIncreaseStarIncome = 11,
    BaseTypeIncreaseStarIncome = 12,
    ResourceIncomeIncrease = 13,
    StarConvertResourceType = 14,
    StarChangeStarType = 15,
    StarRemoveInputResource = 16,
    StarIncreaseOutputResource = 17,
    StarConvertIdleResourceToIncome = 18,
    StarIncreaseIncome = 19,
    StarIncreaseTradeLinkedStarsIncome = 20,
    StarIncreaseBaseLevel = 21,
    VisionIncreaseBaseRadius = 22,
    SatelliteIncreaseBuildLimit = 23,
    GrantSatelliteFreeBuildCount = 24,
    ProjectChangeStarType = 25,
    ActiveBroadcaster = 26,
    StarTypeConvertIdleResourceToIncome = 27,
    StarExtendLinkDistance = 28
}

/// <summary>The StarRoad members of the client's QuestFinishType, with its values.</summary>
public enum StarRoadsFinishType
{
    StarRoadStarTypeReachBaseLevelNums = 500000,
    StarRoadAcquireSourceTypeNums = 500001,
    StarRoadStarReachBaseLevelNums = 500002,
    StarRoadBuildSatelliteTypeNums = 500003,
    StarRoadExploreStarNums = 500004,
    StarRoadBuildBaseTypeNums = 500005,
    StarRoadTradeRouteNums = 500006,
    StarRoadTradingResourceTypeNums = 500007,
    StarRoadSpecificStarReachBaseLevel = 500008,
    StarRoadOfficerReachLevel = 500009,
    StarRoadRoundIncome = 500010,
    StarRoadOccupySectorNumsInList = 500011,
    StarRoadStarRoadThumbsUpNumsInList = 500012,
    StarRoadInputResourceNumsToStarsInList = 500013,
    StarRoadFinishGalaxyNumsInList = 500014,
    StarRoadResearchSkillNumsInList = 500015,
    StarRoadBuildFacilityTypeNums = 500016,
    StarRoadInputEitherResourceNumsToStarsInList = 500017,
    StarRoadFinishProject = 500018,
    StarRoadConvertBroadcasterNums = 500019,
    StarRoadInputResourceNumsToStarTypeInList = 500020,
    StarRoadPurchaseEnemyBroadcasterNums = 500021,
    StarRoadFeetSumNums = 500022,
    StarRoadCurCraftsmanNums = 500023,
    StarRoadDefeatDitingInList = 500024,
    StarRoadOutputResourceNumsToStarTypeInList = 500025,
    StarRoadTradeLinkStarNumsInList = 500026,
    StarRoadPurchaseSatelliteTypeNums = 500027,
    StarRoadOuterBuildSatelliteTypeNumsInList = 500028,
    StarRoadOuterBuildFacilityTypeNumsInList = 500029,
    StarRoadOuterResearchSkillNumsInGalaxyList = 500030,
    StarRoadOuterFinishFictionStoryNums = 500031,
    StarRoadOuterAcquireMoneyInGalaxyList = 500032,
    StarRoadOuterStarReachBaseLevelNumsInGalaxyList = 500033,
    StarRoadOuterTradeRouteNumsInGalaxyList = 500034,
    StarRoadOuterMaxRoundIncomeInGalaxyList = 500035,
    StarRoadJump = 500107
}
