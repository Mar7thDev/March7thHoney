using March7thHoney.Enums.Avatar;
using March7thHoney.Enums.Item;
using March7thHoney.Util;
using Newtonsoft.Json.Linq;

namespace March7thHoney.Data.Avatar;

/// <summary>
///     The Pre-Release Avatar growth guide (培养指引·前瞻) entries built from the raw 4.8 client export.
///     <para>
///         The client receives one <c>PreAvatarGrowthMaterialData</c> per pre-avatar: the pre-avatar id, the
///         material item ids, a leveling-template id and the display fields used while the character is not owned
///         (see <c>GrowthModule._GatherMaterialItemsForPreRelease</c> and <c>PreReleaseAvatarHelper</c> in the
///         client). The client itself owns <c>PreAvatarLevelingTemplate</c> quantities and looks them up with
///         (template id, player world level); the server only sends the item ids and the template id.
///     </para>
///     <para>
///         The tables are read straight from the raw export on first load so <c>Resource.bin</c> does not need new
///         columns. <c>AvatarUseMaterialData</c> and <c>AvatarConfig</c> have LD counterparts for the collaboration
///         avatars; the raw <c>PreAvatarTextmapConfig</c> is the ordered list of pre-avatars.
///     </para>
/// </summary>
public static class PreAvatarGrowthTable
{
    private static readonly object Gate = new();
    private static readonly Logger Logger = new("PreAvatarGrowthTable");
    private static IReadOnlyList<Entry> _entries = [];

    /// <summary>The entries in <c>PreAvatarTextmapConfig</c> order; empty when the raw tables are unavailable.</summary>
    public static IReadOnlyList<Entry> Entries => Volatile.Read(ref _entries);

    /// <summary>Re-reads the raw pre-avatar tables; replaces the previous entries even when a table is missing.</summary>
    public static void Load()
    {
        lock (Gate)
        {
            _entries = Read();
        }
    }

    private static List<Entry> Read()
    {
        var entries = new List<Entry>();
        try
        {
            var templateIds = ReadRows("PreAvatarLevelingTemplate.json")
                .Select(row => row.Value<int?>("TemplateID") ?? 0)
                .Where(id => id > 0)
                .Distinct()
                .Order()
                .ToList();
            if (templateIds.Count == 0) return entries;

            var materials = new Dictionary<int, MaterialRow>();
            foreach (var name in new[] { "AvatarUseMaterialData.json", "AvatarUseMaterialDataLD.json" })
                foreach (var row in ReadRows(name))
                {
                    var id = row.Value<int?>("AvatarID") ?? 0;
                    if (id > 0) materials.TryAdd(id, MaterialRow.From(row));
                }

            var avatars = new Dictionary<int, AvatarRow>();
            foreach (var name in new[] { "AvatarConfig.json", "AvatarConfigLD.json" })
                foreach (var row in ReadRows(name))
                {
                    var id = row.Value<int?>("AvatarID") ?? 0;
                    if (id > 0) avatars.TryAdd(id, AvatarRow.From(row));
                }

            var relics = new Dictionary<int, RelicRow>();
            foreach (var name in new[] { "AvatarRelicRecommend.json", "AvatarRelicRecommendLD.json" })
                foreach (var row in ReadRows(name))
                {
                    var id = row.Value<int?>("AvatarID") ?? 0;
                    if (id > 0) relics.TryAdd(id, RelicRow.From(row));
                }

            var position = 0;
            foreach (var row in ReadRows("PreAvatarTextmapConfig.json"))
            {
                var preAvatarId = row.Value<int?>("PreAvatarID") ?? 0;
                if (preAvatarId <= 0) continue;
                position++;

                // The raw export has one PreAvatarLevelingTemplate template per PreAvatarTextmapConfig row
                // (three in 4.7, four in 4.8); the client table has no pre-avatar id column, so the row position
                // selects the template.
                if (position > templateIds.Count) continue;
                var templateId = templateIds[position - 1];

                // Only avatars whose material and avatar rows exist in the client export can be described without
                // inventing values. The future 5.0 previews listed in the 4.8 textmap have neither row yet.
                if (!materials.TryGetValue(preAvatarId, out var material)) continue;
                if (!avatars.TryGetValue(preAvatarId, out var avatar)) continue;

                var relic = relics.GetValueOrDefault(preAvatarId);
                // The raw tables have no release-type column. The 4.8 entries with complete material and avatar
                // rows (the two collaboration characters) are new pre-releases, PreAvatarType.PRERELEASE = 1.
                entries.Add(new Entry(
                    PreAvatarId: preAvatarId,
                    TemplateId: templateId,
                    SortIndex: position,
                    ReleaseType: 1,
                    BaseType: (int)avatar.BaseType,
                    DamageType: avatar.DamageType,
                    Rarity: avatar.Rarity,
                    OuterSetId: relic?.OuterSetId ?? 0,
                    InnerSetId: relic?.InnerSetId ?? 0,
                    PromotionMaterial: material.PromotionMaterial,
                    BossMaterial: material.BossMaterial,
                    SkillMaterialSmall: material.SkillMaterialSmall,
                    SkillMaterialMedium: material.SkillMaterialMedium,
                    SkillMaterialLarge: material.SkillMaterialLarge,
                    WorldMaterialSmall: material.WorldMaterialSmall,
                    WorldMaterialMedium: material.WorldMaterialMedium,
                    WorldMaterialLarge: material.WorldMaterialLarge,
                    AvatarIcon: avatar.AvatarIcon,
                    MiniIcon: avatar.MiniIcon,
                    TeamIcon: avatar.TeamIcon,
                    ShopIcon: avatar.ShopIcon));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Newtonsoft.Json.JsonException)
        {
            Logger.Warn("The raw pre-avatar tables could not be read.", ex);
            return [];
        }

        return entries;
    }

    private static IEnumerable<JObject> ReadRows(string name)
    {
        var file = ResourcePaths.FindExcel(name);
        return file == null ? [] : JArray.Parse(File.ReadAllText(file.FullName)).OfType<JObject>();
    }

    private sealed record MaterialRow(
        int PromotionMaterial,
        int BossMaterial,
        int SkillMaterialSmall,
        int SkillMaterialMedium,
        int SkillMaterialLarge,
        int WorldMaterialSmall,
        int WorldMaterialMedium,
        int WorldMaterialLarge)
    {
        public static MaterialRow From(JObject row) => new(
            row.Value<int?>("PromotionMaterial") ?? 0,
            row.Value<int?>("BossMaterial") ?? 0,
            row.Value<int?>("SkillMaterialSmall") ?? 0,
            row.Value<int?>("SkillMaterialMedium") ?? 0,
            row.Value<int?>("SkillMaterialLarge") ?? 0,
            row.Value<int?>("WorldMaterialSmall") ?? 0,
            row.Value<int?>("WorldMaterialMedium") ?? 0,
            row.Value<int?>("WorldMaterialLarge") ?? 0);
    }

    private sealed record AvatarRow(
        AvatarBaseTypeEnum BaseType,
        int DamageType,
        int Rarity,
        string AvatarIcon,
        string MiniIcon,
        string TeamIcon,
        string ShopIcon)
    {
        public static AvatarRow From(JObject row)
        {
            Enum.TryParse<AvatarBaseTypeEnum>(row.Value<string>("AvatarBaseType"), true, out var baseType);
            var rarity = row.Value<string>("Rarity") switch
            {
                nameof(RarityEnum.CombatPowerAvatarRarityType4) => 4,
                nameof(RarityEnum.CombatPowerAvatarRarityType5) => 5,
                _ => 0
            };
            var damageType = row.Value<string>("DamageType") switch
            {
                nameof(DamageTypeEnum.Physical) => 1,
                nameof(DamageTypeEnum.Fire) => 2,
                nameof(DamageTypeEnum.Ice) => 4,
                nameof(DamageTypeEnum.Thunder) => 8,
                nameof(DamageTypeEnum.Wind) => 16,
                nameof(DamageTypeEnum.Quantum) => 32,
                nameof(DamageTypeEnum.Imaginary) => 64,
                _ => 0
            };
            var teamIcon = row.Value<string>("WaitingAvatarHeadIconPath") ??
                           row.Value<string>("SideAvatarHeadIconPath") ?? "";
            return new AvatarRow(
                baseType,
                damageType,
                rarity,
                row.Value<string>("DefaultAvatarHeadIconPath") ?? "",
                row.Value<string>("AvatarMiniIconPath") ?? "",
                teamIcon,
                row.Value<string>("AvatarSideIconPath") ?? "");
        }
    }

    private sealed record RelicRow(int OuterSetId, int InnerSetId)
    {
        public static RelicRow From(JObject row) => new(
            row["Set4IDList"]?.Values<int>().FirstOrDefault() ?? 0,
            row["Set2IDList"]?.Values<int>().FirstOrDefault() ?? 0);
    }

    /// <summary>
    ///     One response entry. <see cref="SortIndex" /> is the row position in <c>PreAvatarTextmapConfig</c> and
    ///     <see cref="ReleaseType" /> is <c>PreAvatarType.PRERELEASE</c>; neither value is a column of the raw tables.
    /// </summary>
    public sealed record Entry(
        int PreAvatarId,
        int TemplateId,
        int SortIndex,
        int ReleaseType,
        int BaseType,
        int DamageType,
        int Rarity,
        int OuterSetId,
        int InnerSetId,
        int PromotionMaterial,
        int BossMaterial,
        int SkillMaterialSmall,
        int SkillMaterialMedium,
        int SkillMaterialLarge,
        int WorldMaterialSmall,
        int WorldMaterialMedium,
        int WorldMaterialLarge,
        string AvatarIcon,
        string MiniIcon,
        string TeamIcon,
        string ShopIcon);
}
