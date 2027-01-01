using MemoryPack;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Util;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace March7thHoney.Data.Excel;

[ResourceEntity("MappingInfo.json")]
[MemoryPackable]
public partial class MappingInfoExcel : ExcelResource
{
    public int ID { get; set; }
    public int WorldLevel { get; set; }

    [JsonConverter(typeof(StringEnumConverter))]
    public FarmTypeEnum FarmType { get; set; } = FarmTypeEnum.None; // is enum

    public List<MappingInfoItem> DisplayItemList { get; set; } = [];

    [JsonIgnore] public List<MappingInfoItem> DropItemList { get; set; } = [];

    [JsonIgnore] public List<MappingInfoItem> DropRelicItemList { get; set; } = [];

    public override int GetId()
    {
        return ID * 10 + WorldLevel;
    }

    /// <summary>
    ///     Echo of War (历战余响) row. These share FarmTypeEnum.COCOON2 with Stagnant Shadow rows; the weekly rows are
    ///     the ones that preview a WeeklyMonsterDrop material.
    /// </summary>
    [JsonIgnore]
    public bool IsEchoOfWar => FarmType == FarmTypeEnum.COCOON2 && DisplayItemList.Any(item =>
        GameData.ItemConfigData.TryGetValue(item.ItemID, out var config) &&
        config.ItemSubType == ItemSubTypeEnum.WeeklyMonsterDrop);

    // Expected relics per Echo of War clear: rows are difficulty / world level 1..6, columns are 3★, 4★ and 5★.
    // Community drop-rate table for 历战余响 (biligame wiki): difficulties I and II drop no 5★ relic.
    private static readonly double[,] EchoRelicExpectations =
    {
        { 5.33, 2.50, 0 }, // I
        { 5.00, 3.00, 0 }, // II
        { 3.50, 3.50, 1.00 }, // III
        { 3.00, 3.50, 1.50 }, // IV
        { 2.50, 3.50, 2.00 }, // V
        { 2.00, 3.50, 2.00 } // VI
    };

    public override void Loaded()
    {
        GameData.MappingInfoData.Add(GetId(), this);
        if (DisplayItemList.Count == 0) return;

        var echoOfWar = IsEchoOfWar;
        List<int> equipDrop = [];
        Dictionary<int, List<int>> relicDrop = [];

        foreach (var item in DisplayItemList)
        {
            if (item.ItemNum > 0)
            {
                DropItemList.Add(item);
                continue;
            }

            if (item.ItemID == 2)
            {
                if (echoOfWar)
                    // Echo of War pays fixed credits per difficulty: 5000 at I up to 10000 at VI.
                    DropItemList.Add(new MappingInfoItem
                    {
                        ItemID = 2,
                        MinCount = 4000 + WorldLevel * 1000,
                        MaxCount = 4000 + WorldLevel * 1000
                    });
                else
                    DropItemList.Add(new MappingInfoItem() // random credit
                    {
                        ItemID = 2,
                        MinCount = (50 + WorldLevel * 10) * (int)FarmType,
                        MaxCount = (100 + WorldLevel * 10) * (int)FarmType
                    });

                continue;
            }

            GameData.ItemConfigData.TryGetValue(item.ItemID, out var excel);
            if (excel == null) continue;

            if (excel.ItemSubType == ItemSubTypeEnum.RelicSetShowOnly)
            {
                var baseRelicId = item.ItemID / 10 % 1000;
                var baseRarity = item.ItemID % 10;

                // Add relics from the set
                var relicStart = 20001 + baseRarity * 10000 + baseRelicId * 10;
                var relicEnd = relicStart + 3;
                for (; relicStart <= relicEnd; relicStart++)
                {
                    GameData.ItemConfigData.TryGetValue(relicStart, out var relicExcel);
                    if (relicExcel == null) break;


                    if (!relicDrop.TryGetValue(baseRarity, out _))
                    {
                        var value = new List<int>();
                        relicDrop[baseRarity] = value;
                    }

                    relicDrop[baseRarity].Add(relicStart);
                }
            }
            else if (excel.ItemMainType == ItemMainTypeEnum.Material)
            {
                // Calculate amount to drop by purpose level
                MappingInfoItem? drop;
                switch (excel.PurposeType)
                {
                    // Avatar exp. Drop rate is guessed (with data)
                    case 1:
                        // Calc amount
                        var amount = excel.Rarity switch
                        {
                            ItemRarityEnum.NotNormal => WorldLevel < 3 ? WorldLevel + 3 : 2.5,
                            ItemRarityEnum.Rare => WorldLevel < 3 ? WorldLevel + 3 : WorldLevel * 2 - 3,
                            _ => 1
                        };

                        drop = new MappingInfoItem(excel.ID, (int)amount);
                        break;
                    // Boss materials
                    case 2:
                        drop = new MappingInfoItem(excel.ID, WorldLevel);
                        break;
                    // Trace materials. Drop rate is guessed (with data)
                    case 3:
                        drop = new MappingInfoItem(excel.ID, 5);
                        break;
                    // Boss Trace materials. Echo of War expects a third more per difficulty: 4/3 at I to 3 at VI
                    // (the table shows it as 1~2, 1~2, 2, 2~3, 2~3, 3).
                    case 4:
                        if (echoOfWar)
                        {
                            var hundredths = (int)Math.Round((WorldLevel + 3) * 100 / 3.0);
                            drop = new MappingInfoItem(excel.ID, 0)
                            {
                                MinCount = hundredths / 100,
                                MaxCount = hundredths / 100,
                                ExtraChance = hundredths % 100
                            };
                        }
                        else
                        {
                            drop = new MappingInfoItem(excel.ID, (int)(WorldLevel * 0.5 + 0.5));
                        }

                        break;
                    // Lightcone exp. Drop rate is guessed (with data)
                    case 5:
                        // Calc amount
                        var count = excel.Rarity switch
                        {
                            ItemRarityEnum.NotNormal => Math.Max(5 - WorldLevel, 2.5),
                            ItemRarityEnum.Rare => WorldLevel % 3 + 1,
                            _ => 1
                        };

                        drop = new MappingInfoItem(excel.ID, (int)count);
                        break;
                    // Lucent afterglow
                    case 11:
                        drop = new MappingInfoItem(excel.ID, 4 + WorldLevel);
                        break;
                    // Unknown
                    default:
                        drop = null;
                        break;
                }

                ;

                // Add to drop list
                if (drop != null) DropItemList.Add(drop);
            }
            else if (excel.ItemMainType == ItemMainTypeEnum.Equipment)
            {
                // Add lightcones
                equipDrop.Add(excel.ID);
            }
        }

        // These two passes used to sit inside the loop above, so every DisplayItemList row that reached them
        // re-added the whole accumulated equip/relic pools: one 15-row Echo of War table rolled the same light
        // cones a dozen times and a single clear paid out ~20 of them. Build each drop list once.
        // Add equipment drops
        if (equipDrop.Count > 0)
            foreach (var dropId in equipDrop)
            {
                MappingInfoItem drop = new(dropId, 1)
                {
                    // Echo of War: each light cone is its own 1% roll per clear at every difficulty. Other tables
                    // keep the guessed world-level chance.
                    Chance = echoOfWar ? 1 : WorldLevel * 10 + 40
                };
                DropItemList.Add(drop);
            }

        // Add relic drops
        if (relicDrop.Count > 0)
            foreach (var entry in relicDrop)
                // Add items to drop param
            foreach (var value in entry.Value)
            {
                MappingInfoItem drop = new(value, 1);

                // Echo of War counts relics with its own per-rarity table (RollEchoRelicCount), so every listed
                // rarity takes part. The cavern placeholders below would drop the 4★ pool at difficulty I.
                if (echoOfWar)
                {
                    DropRelicItemList.Add(drop);
                    continue;
                }

                // Set count by rarity
                var amount = entry.Key switch
                {
                    4 =>
                        WorldLevel * 0.5 - 0.5,
                    3 =>
                        WorldLevel * 0.5 + (WorldLevel == 2 ? 1.0 : 0),
                    2 =>
                        6 - WorldLevel + 0.5 - (WorldLevel == 1 ? 3.75 : 0),
                    _ =>
                        WorldLevel == 1 ? 6 : 2
                };

                // Set amount
                if (amount > 0)
                {
                    drop.ItemNum = (int)amount;
                    DropRelicItemList.Add(drop);
                }
            }
    }

    public List<ItemData> GenerateRelicDrops()
    {
        var relicsMap = new Dictionary<int, List<MappingInfoItem>>();
        foreach (var relic in DropRelicItemList)
        {
            GameData.ItemConfigData.TryGetValue(relic.ItemID, out var itemData);
            if (itemData == null) continue;
            switch (itemData.Rarity)
            {
                case ItemRarityEnum.NotNormal:
                    AddRelicToMap(relic, 2, relicsMap);
                    break;
                case ItemRarityEnum.Rare:
                    AddRelicToMap(relic, 3, relicsMap);
                    break;
                case ItemRarityEnum.VeryRare:
                    AddRelicToMap(relic, 4, relicsMap);
                    break;
                case ItemRarityEnum.SuperRare:
                    AddRelicToMap(relic, 5, relicsMap);
                    break;
                default:
                    continue;
            }
        }

        List<ItemData> drops = [];
        var echoOfWar = IsEchoOfWar;
        // Add higher rarity relics first
        for (var rarity = 5; rarity >= 2; rarity--)
        {
            var count = echoOfWar
                ? RollEchoRelicCount(rarity)
                : GetRelicCountByWorldLevel(rarity) *
                  ConfigManager.Config.ServerOption.ValidFarmingDropRate();
            if (count <= 0) continue;
            if (!relicsMap.TryGetValue(rarity, out var value)) continue;
            if (value is null || value.Count == 0) continue;
            while (count > 0)
            {
                var relic = value.RandomElement();
                drops.Add(new ItemData
                {
                    ItemId = relic.ItemID,
                    Count = 1
                });
                count--;
            }
        }

        return drops;
    }

    /// <summary>
    ///     Rolls the Echo of War relic count for one rarity: the whole part of the expected count, plus one more with
    ///     the probability of its fraction (e.g. 3.50 pays 3 or 4 equally often).
    /// </summary>
    private int RollEchoRelicCount(int rarity)
    {
        if (rarity is < 3 or > 5 || WorldLevel is < 1 or > 6) return 0;
        var expected = EchoRelicExpectations[WorldLevel - 1, rarity - 3] *
                       ConfigManager.Config.ServerOption.ValidFarmingDropRate();
        var count = (int)Math.Floor(expected);
        return Random.Shared.NextDouble() < expected - count ? count + 1 : count;
    }

    private void AddRelicToMap(MappingInfoItem relic, int rarity, Dictionary<int, List<MappingInfoItem>> relicsMap)
    {
        if (relicsMap.TryGetValue(rarity, out var value))
            value.Add(relic);
        else
            relicsMap.Add(rarity, [relic]);
    }

    private int GetRelicCountByWorldLevel(int rarity)
    {
        return WorldLevel switch
        {
            1 => rarity switch
            {
                2 => 6,
                3 => 3,
                4 => 1,
                5 => 0,
                _ => 0
            },
            2 => rarity switch
            {
                2 => 2,
                3 => 4,
                4 => 2 + LuckyRelicDropped(),
                5 => 0,
                _ => 0
            },
            3 => rarity switch
            {
                2 => 0,
                3 => 4,
                4 => 2,
                5 => 1,
                _ => 0
            },
            4 => rarity switch
            {
                2 => 0,
                3 => 3,
                4 => 2 + LuckyRelicDropped(),
                5 => 1 + LuckyRelicDropped(),
                _ => 0
            },
            5 => rarity switch
            {
                2 => 0,
                3 => 1 + LuckyRelicDropped(),
                4 => 3,
                5 => 2,
                _ => 0
            },
            6 => rarity switch
            {
                2 => 0,
                3 => 0,
                4 => 5,
                5 => 2 + LuckyRelicDropped(),
                _ => 0
            },
            _ => 0
        };
    }

    private int LuckyRelicDropped()
    {
        return Random.Shared.Next(100) < 25 ? 1 : 0;
    }
}

[MemoryPackable]
public partial class MappingInfoItem
{
    [MemoryPackConstructor]
    public MappingInfoItem()
    {
    }

    public MappingInfoItem(int itemId, int itemNum)
    {
        ItemID = itemId;
        ItemNum = itemNum;
    }

    public int ItemID { get; set; }
    public int ItemNum { get; set; }

    public int MinCount { get; set; }
    public int MaxCount { get; set; }
    public int Chance { get; set; } = 100;

    // Appended member (MemoryPack: add at the end only). Chance in percent to roll one more than MinCount..MaxCount,
    // which lets a drop express a fractional expected amount such as 1.33 or 2.50.
    public int ExtraChance { get; set; }

    /// <summary>Rolls how many of this item a drop pays.</summary>
    public int RollAmount()
    {
        if (ItemNum > 0) return ItemNum;
        var amount = Random.Shared.Next(MinCount, MaxCount + 1);
        if (ExtraChance > 0 && Random.Shared.Next(100) < ExtraChance) amount++;
        return amount;
    }
}
