namespace March7thHoney.Data.Custom;

/// <summary>
///     What the Immersion reward machine of an Elite or Boss room gives, from Config/Custom/RogueRewardMachine.json
///     (area -> row). The sets and rarities are the area's ChestDisplayItemList; the piece counts and Credits are
///     estimates operators can edit, since no client table prices a claim. Not stored in Resource.bin.
/// </summary>
public class RogueRewardMachineConfig
{
    public int Exp { get; set; }

    /// <summary>The least and most Credits.</summary>
    public List<int> Credits { get; set; } = [];

    /// <summary>Rarity -> least, most, and the percent chance of each piece above the least.</summary>
    public Dictionary<int, List<int>> Counts { get; set; } = [];

    /// <summary>Rarity -> the Planar Ornament pieces it draws from.</summary>
    public Dictionary<int, List<int>> Relics { get; set; } = [];
}
