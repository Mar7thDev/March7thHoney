using March7thHoney.Util;
using MemoryPack;

namespace March7thHoney.Database.RogueTourn;

[MemoryPackable]
public partial class PlanarRun
{
    public int Id { get; set; }
    public int Difficulty { get; set; }
    public int Slot { get; set; }
    public int Runs { get; set; }
    public int[] Team { get; set; } = [];
    public int ReturnEntry { get; set; }
    public Position ReturnPosition { get; set; } = new();
    public Position ReturnRotation { get; set; } = new();
    public bool CanRepeat { get; set; }
    public int SupportOwner { get; set; }
    public int SupportAvatar { get; set; }
}
