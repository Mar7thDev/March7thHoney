using MemoryPack;

namespace March7thHoney.Data.Custom;

// Runtime-only GridFight corrections that are not represented by the bundled resource schema.
[MemoryPackable]
public partial class GridFightRuntimeConfig
{
    // Operator input only, so older cached rules retain their original member order.
    [MemoryPackIgnore] public List<uint>? BossStarsByChapter { get; set; }

    public uint BossStar(uint chapter) =>
        BossStarsByChapter is { Count: 3 } stars && chapter is >= 1 and <= 3 &&
        stars[(int)chapter - 1] is >= 1 and <= 4 ? stars[(int)chapter - 1] : 2;

    public uint RotationPortalId { get; set; }
    public Dictionary<uint, List<uint>> ShopRarityWeightOverrides { get; set; } = [];
}
