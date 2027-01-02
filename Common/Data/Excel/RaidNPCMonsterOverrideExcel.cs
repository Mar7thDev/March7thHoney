using MemoryPack;

namespace March7thHoney.Data.Excel;

/// <summary>
///     Per-raid monster replacement for a runtime group. A raid floor's exported group lists the exploration
///     monster/event ids (e.g. floor 41000007 group 2: 1023020 / event 900202 and 1023010 / event 900201), but the
///     client cannot resolve those event ids (StageConfig has no 9002xx): AdventureStatic.GetStageIDByEventID
///     throws while the raid scene is async-loading its MapNPC monsters and the loading screen never finishes.
///     This table is the raid entry that is actually fought: config inst id → NpcMonsterID + PlaneEventID
///     (Equilibrium Trial 41001 group 2: 200001→1023010/103201, 200002→8003010/103202).
/// </summary>
[ResourceEntity("RaidNPCMonsterOverride.json")]
[MemoryPackable]
public partial class RaidNPCMonsterOverrideExcel : ExcelResource
{
    public int RaidID { get; set; }
    public int GroupID { get; set; }
    public int HardLevel { get; set; }
    public List<int> ConfigIDList { get; set; } = [];
    public List<int> NpcMonsterIDList { get; set; } = [];
    public List<int> PlaneEventIDList { get; set; } = [];

    public override int GetId()
    {
        return RaidID * 1000 + GroupID;
    }

    public override void Loaded()
    {
        // 7001..7007 repeat one row per HardLevel with identical content; the lookup is keyed by raid + group.
        GameData.RaidNPCMonsterOverrideData.TryAdd(GetId(), this);
    }
}
