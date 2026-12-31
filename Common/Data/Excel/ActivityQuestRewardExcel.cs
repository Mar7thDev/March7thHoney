using MemoryPack;

namespace March7thHoney.Data.Excel;

[ResourceEntity("ActivityQuestRewardConfig.json,ActivityQuestRewardConfigLD.json", true,
    OptionalFileNames = "ActivityQuestRewardConfigLD.json")]
[MemoryPackable]
public partial class ActivityQuestRewardConfigExcel : ExcelResource
{
    public int ActivityRewardID { get; set; }
    public List<int> QuestTabGroupList { get; set; } = [];
    public int FinalRewardQuest { get; set; }
    public int ActivityModule { get; set; }

    public override int GetId() => ActivityRewardID;

    public override void Loaded() => GameData.ActivityQuestRewardConfigData[ActivityRewardID] = this;
}

[ResourceEntity("ActivityQuestRewardTab.json,ActivityQuestRewardTabLD.json", true,
    OptionalFileNames = "ActivityQuestRewardTabLD.json")]
[MemoryPackable]
public partial class ActivityQuestRewardTabExcel : ExcelResource
{
    public int QuestTabGroupID { get; set; }
    public List<int> QuestTabList { get; set; } = [];

    public override int GetId() => QuestTabGroupID;

    public override void Loaded() => GameData.ActivityQuestRewardTabData[QuestTabGroupID] = this;
}

[ResourceEntity("ActivityQuestRewardData.json,ActivityQuestRewardDataLD.json", true,
    OptionalFileNames = "ActivityQuestRewardDataLD.json")]
[MemoryPackable]
public partial class ActivityQuestRewardDataExcel : ExcelResource
{
    public int QuestTabID { get; set; }
    public List<int> QuestList { get; set; } = [];
    public int ActivityModuleID { get; set; }

    public override int GetId() => QuestTabID;

    public override void Loaded() => GameData.ActivityQuestRewardDataData[QuestTabID] = this;
}
