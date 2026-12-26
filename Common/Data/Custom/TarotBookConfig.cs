namespace March7thHoney.Data.Custom;

/// <summary>Server pack release order and interaction conditions, independent of the binary resource cache.</summary>
public sealed class TarotBookConfig
{
    public List<TarotPack> Packs { get; set; } = [];
    public Dictionary<uint, TarotInteraction> Interactions { get; set; } = [];
}

public sealed class TarotPack
{
    public uint Id { get; set; }
    public int RequireMain { get; set; }
    public int RequireSub { get; set; }
    public int RequireFinishedSub { get; set; }
    public List<uint> Stories { get; set; } = [];
}

public sealed class TarotInteraction
{
    public int RequireSub { get; set; }
    public int RequireFinishedSub { get; set; }
    public List<uint> After { get; set; } = [];
    public int MoreThan { get; set; } = -1;
    public int Until { get; set; } = -1;
}
