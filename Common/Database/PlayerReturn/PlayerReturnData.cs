using MemoryPack;

namespace March7thHoney.Database.PlayerReturn;

// The previous start survives expiry. Clearing the row would also clear the re-entry cooldown.
[DbTable("PlayerReturn")]
public sealed class PlayerReturnData : BaseDatabaseDataHelper
{
    public ReturnWindow? Current { get; set; }
}

[MemoryPackable]
public partial class ReturnWindow
{
    public int ReturnId { get; set; }
    public long Start { get; set; }
    public long End { get; set; }
    public int StartDay { get; set; }
    public int LastLoginDay { get; set; }
    public int LoginDays { get; set; }
    public int WorldLevel { get; set; }
    public bool GiftTaken { get; set; }
    public List<uint> SignedDays { get; set; } = [];
    public List<uint> OptionalDays { get; set; } = [];
    public int CalyxUsed { get; set; }
    public int RelicUsed { get; set; }
    public bool ExtraJadeEligible { get; set; }
    public int EarnedJade { get; set; }
    public int JadeClaims { get; set; }
    public bool Expired { get; set; }
    public uint AssistGroup { get; set; }
    public int PreviousLineup { get; set; }
}
