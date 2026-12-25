using MemoryPack;

namespace March7thHoney.Database.BenefitV3;

/// <summary>
///     Scratch card activity (ActivityBenefitV3) progress by term id.
///     New table: an existing database gets it created empty on first start.
/// </summary>
[DbTable("PlayerBenefitV3")]
public class PlayerBenefitV3Data : BaseDatabaseDataHelper
{
    public Dictionary<int, BenefitV3TermRecord> Terms { get; set; } = [];
}

[MemoryPackable]
public partial class BenefitV3TermRecord
{
    public int TermId { get; set; }

    /// <summary>Card index -> the prize id of each scratched slot, in slot order.</summary>
    public Dictionary<int, List<int>> Cards { get; set; } = [];

    /// <summary>Tickets held when the draw was first seen; -1 before that.</summary>
    public int DrawnTicketNum { get; set; } = -1;

    public bool IsDivideTaken { get; set; }
}
