using System.IO.Compression;
using MemoryPack;
using March7thHoney.Data.Avatar;
using March7thHoney.Data.Challenge;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.Internationalization;
using March7thHoney.Util;

namespace March7thHoney.Data;

/// <summary>
///     Binary resource cache. The full game data is serialized to a single MemoryPack blob (Resource.bin)
///     via <see cref="GameData.CreateSnapshot" /> and restored via <see cref="GameData.ApplySnapshot" /> —
///     no reflection, no JSON. Generated offline from the raw JSON resources, read at runtime for fast startup.
/// </summary>
public static class ResourceCache
{
    public static Logger Logger { get; } = new("ResCache");
    public static string CachePath { get; } = ConfigManager.Config.Path.ConfigPath + "/Resource.bin";
    public static bool IsComplete { get; set; } = true; // cleared on partial load errors during generation

    static ResourceCache()
    {
        // Enable serializing the untyped `object` JSON values used by some resource models.
        MemoryPackFormatterProvider.Register(new JsonObjectMemoryPackFormatter());
        // BigInteger has no built-in MemoryPack formatter; without this every cached name hash (HashName.Hash)
        // round-trips to 0. Registered here so it is in place before the first cache Save/Load.
        MemoryPackFormatterProvider.Register(new BigIntegerMemoryPackFormatter());
    }

    public static Task SaveCache()
    {
        return Task.Run(() =>
        {
            // The snapshot is dominated by highly repetitive level-graph / mission trees, so the raw
            // MemoryPack blob (~120 MB) shrinks several-fold under Deflate. GZip(Optimal) keeps both
            // generation (cache-miss only) and per-boot decompression fast without an extra dependency.
            var raw = MemoryPackSerializer.Serialize(GameData.CreateSnapshot());
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
                gzip.Write(raw, 0, raw.Length);
            File.WriteAllBytes(CachePath, output.ToArray());
            Logger.Info(I18NManager.Translate("Server.ServerInfo.GeneratedItem",
                I18NManager.Translate("Word.Cache")));
        });
    }

    public static bool LoadCache(string? resourceVersion = null)
    {
        GameDataSnapshot? snapshot;
        try
        {
            var bytes = File.ReadAllBytes(CachePath);

            // Reject uncompressed or truncated caches before deserializing.
            if (bytes.Length < 2 || bytes[0] != 0x1F || bytes[1] != 0x8B) return false;

            using var input = new MemoryStream(bytes);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            snapshot = MemoryPackSerializer.Deserialize<GameDataSnapshot>(output.ToArray());
        }
        catch (Exception ex)
        {
            Logger.Error(I18NManager.Translate("Server.ServerInfo.FailedToLoadItem",
                I18NManager.Translate("Word.Cache")), ex);
            return false;
        }

        if (snapshot == null) return false;

        GameData.ApplySnapshot(snapshot);

        // Older 4.8.51 snapshots read the unknown MultiMessagePerformSectionFinish name as zero.
        // MissionInfo_1054506.partial.json confirms this exact gate. The snapshot holds independent
        // copies for the parent graph and the sub-mission lookup.
        if (GameData.SubMissionInfoData.TryGetValue(105450606, out var chat) && chat.MainMissionId == 1054506)
        {
            static void RestoreChatGate(Config.SubMissionInfo? sub)
            {
                if (sub is { ID: 105450606, FinishType: MissionFinishTypeEnum.Unknown, Progress: 3 } &&
                    sub.ParamIntList is [1506601, 1506701, 1506801])
                    sub.FinishType = MissionFinishTypeEnum.MultiMessagePerformSectionFinish;
            }

            RestoreChatGate(chat.SubMissionInfo);
            RestoreChatGate(chat.MainMissionInfo?.SubMissionList.Find(s => s.ID == 105450606));
            RestoreChatGate(GameData.MainMissionData.GetValueOrDefault(1054506)?.MissionInfo.SubMissionList
                .Find(s => s.ID == 105450606));
        }

        // Snapshots built before DiceCombatFinishPVEStage had a name read these gates as zero.
        // MissionInfo_1054003.partial.json confirms the three steps and their stages.
        if (GameData.SubMissionInfoData.TryGetValue(105400302, out var dice) && dice.MainMissionId == 1054003)
        {
            static void RestoreDiceGate(Config.SubMissionInfo? sub)
            {
                if (sub is { ID: 105400302 or 105400337 or 105400338, FinishType: MissionFinishTypeEnum.Unknown })
                    sub.FinishType = MissionFinishTypeEnum.DiceCombatFinishPVEStage;
            }

            foreach (var id in new[] { 105400302, 105400337, 105400338 })
            {
                if (GameData.SubMissionInfoData.TryGetValue(id, out var data)) RestoreDiceGate(data.SubMissionInfo);
                RestoreDiceGate(dice.MainMissionInfo?.SubMissionList.Find(s => s.ID == id));
                RestoreDiceGate(GameData.MainMissionData.GetValueOrDefault(1054003)?.MissionInfo?.SubMissionList
                    .Find(s => s.ID == id));
            }
        }

        // Snapshots built before AppendAvatarToBattle was modelled leave Aeon Aha's row unflagged
        // (AvatarGlobalBuffConfig.json has it set on this row only).
        if (GameData.AvatarGlobalBuffConfigData.TryGetValue(151104, out var aha))
            aha.AppendAvatarToBattle = true;

        RestoreMonsterWeaknesses();

        // Loaded()/AfterAllDone() post-load hooks are skipped on the cache path, and the get-only
        // `ChallengeMonsters` dictionaries they populate can't round-trip through MemoryPack — re-derive
        // them here, otherwise endgame bosses fail to spawn: ChallengePeak normal mode, and the 3rd/tierce
        // node of MOC / Pure Fiction / Apocalyptic Shadow.
        ChallengePeakOverrides.Apply();
        foreach (var tierce in GameData.ChallengeMazeTierceConfigData.Values)
            tierce.RebuildChallengeMonsters();

        Logger.Info(I18NManager.Translate("Server.ServerInfo.LoadedItem", I18NManager.Translate("Word.Cache")));

        var valid = ValidateLoadedCache();
        if (valid) ResourceManager.ApplyResourceCompatibility(resourceVersion);
        return valid;
    }

    /// <summary>
    ///     Snapshots built before MonsterConfigExcel.StanceWeakList existed carry no weaknesses; read them from the
    ///     raw tables when those are available. Without either, the daily "attack a weakness" task cannot count.
    /// </summary>
    private static void RestoreMonsterWeaknesses()
    {
        if (GameData.MonsterConfigData.Values.Any(monster => monster.StanceWeakList is { Count: > 0 })) return;
        foreach (var name in new[] { "MonsterConfig.json", "MonsterUniqueConfig.json" })
        {
            var path = Path.Combine(ConfigManager.Config.Path.ResourcePath, "ExcelOutput", name);
            if (!File.Exists(path)) continue;
            foreach (var row in Newtonsoft.Json.JsonConvert.DeserializeObject<List<MonsterConfigExcel>>(
                         File.ReadAllText(path)) ?? [])
                if (GameData.MonsterConfigData.TryGetValue(row.MonsterID, out var monster) &&
                    monster.StanceWeakList is not { Count: > 0 })
                    monster.StanceWeakList = row.StanceWeakList;
        }
    }

    public static void ClearGameData()
    {
        GameData.ApplySnapshot(new GameDataSnapshot());
    }

    /// <summary>
    ///     A check that rejects a loaded cache built before a resource model or loader change.
    /// </summary>
    /// <param name="RawTable">
    ///     The raw excel table to rebuild from. When set, the rule only applies while that table is available, so
    ///     deployments that intentionally ship a cache without the raw resources keep working.
    /// </param>
    /// <param name="IsStale">True when the loaded data shows the cache predates the change.</param>
    /// <param name="Reason">What is missing; logged through the Server.Log.CacheStale language key.</param>
    private sealed record StaleCacheRule(string? RawTable, Func<bool> IsStale, string Reason);

    // Checked in order; the first stale rule rejects the cache.
    private static readonly StaleCacheRule[] StaleCacheRules =
    [
        // The split camp table also identifies the native role-skill layout. Older caches have unscoped camps
        // and no native-skill marker.
        new("GridFightCampSeason.json",
            () => GameData.GridFightCampData.Values.Any(row => row.SeasonID == 0) ||
                  GameData.GridFightRoleBasicInfoData.Values.Any(row =>
                      row.RoleSavedValueList.Count == 0 && !row.UsesNativeSkillOverrides),
            "GridFight split season tables and native role skills require a rebuild."),

        // Caches built before the 4.5 RogueBuffGroup key mapping collapse every classic Simulated Universe group
        // onto id 0, and caches built before the buff/group unions lose the classic RogueBuff subtype, so no
        // blessing draft pool resolves.
        new("RogueBuffGroup.json",
            () => GameData.RogueBuffGroupData.ContainsKey(0) ||
                  !GameData.RogueBuffData.Values.Any(buff => buff is RogueBuffExcel) ||
                  !GameData.RogueBuffGroupData.Values.Any(group =>
                      group is RogueBuffGroupExcel && group.BuffList.Any(buff => buff is RogueBuffExcel)),
            "classic Simulated Universe blessing groups are missing."),

        // Caches built before AvatarDemoConfig.StageType/SPList were modelled deserialize with empty values,
        // which would make every Role Trial stage look like a non-trial row.
        new("AvatarDemoConfig.json",
            () => GameData.AvatarDemoConfigData.Count > 0 &&
                  GameData.AvatarDemoConfigData.Values.All(stage => string.IsNullOrEmpty(stage.StageType)),
            "AvatarDemoConfig StageType/SPList are missing."),

        // Caches built before ItemComposeConfig.FormulaType/RelicList/SpecialMaterialCost were modelled: without
        // them relic and special-material synthesis would be rejected.
        new("ItemComposeConfig.json",
            () => GameData.ItemComposeConfigData.Count > 0 &&
                  GameData.ItemComposeConfigData.Values.All(compose => string.IsNullOrEmpty(compose.FormulaType)),
            "ItemComposeConfig formula columns are missing."),

        // Caches built before the daily-training tables (DailyQuest / DailyMissionData / DailyMissionCount) and
        // the CocoonConfig type columns were loaded.
        new("DailyQuest.json",
            () => GameData.DailyQuestData.Count == 0 ||
                  (GameData.CocoonConfigData.Count > 0 &&
                   GameData.CocoonConfigData.Values.All(cocoon => cocoon.FarmType == 0)),
            "daily training tables are missing."),

        // Caches built before the Divergent Universe Persona tables / blessing-pool TournMode were loaded;
        // scripts/RogueTournCacheUpgrade adds them in place.
        new("RoguePersonaLayerRoom.json",
            () => GameData.RoguePersonaLayerRoomData.Count == 0 ||
                  !GameData.RogueBuffGroupData.Values.OfType<RogueTournBuffGroupExcel>()
                      .Any(group => group.TournMode != Enums.TournRogue.RogueTournModeEnum.Permanent),
            "Divergent Universe Persona tables are missing."),

        new(null, () => GameData.EquipmentConfigData.Count == 0, "EquipmentConfigData is missing."),

        new(null,
            () => GameData.EquipmentConfigData.Values
                .Any(config => config.Release && (config.ExpProvide <= 0 || config.CoinCost <= 0)),
            "EquipmentConfigData is missing Light Cone EXP/cost fields.")
    ];

    private static bool ValidateLoadedCache()
    {
        foreach (var rule in StaleCacheRules)
        {
            if (rule.RawTable != null && ResourcePaths.FindExcel(rule.RawTable) == null) continue;
            if (!rule.IsStale()) continue;

            Logger.Warn(I18NManager.Translate("Server.Log.CacheStale", rule.Reason.TrimEnd('.')));
            return false;
        }

        return true;
    }
}
