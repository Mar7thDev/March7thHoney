using Lua;

namespace March7thHoney.GameServer.Game.LuaMod;

/// <summary>One folder under Config/Mods: its metadata and the client scripts it sends at login.</summary>
public sealed class LuaMod(string id, string folder)
{
    public string Id { get; } = id;
    public string Folder { get; } = folder;
    public string Name { get; set; } = id;
    public string Description { get; set; } = "";
    public List<string> ClientFiles { get; } = [];
}

/// <summary>A custom form on the character enhancement page. The client mod gives the form its effect.</summary>
public sealed record LuaEnhancement(string ModId, int AvatarId, int EnhancedId, LuaTable Definition);

/// <summary>A custom Affinitive Eidolon (ExRank). The client mod gives it its effect.</summary>
public sealed record LuaExRank(string ModId, int Id, int AvatarId, LuaTable Definition);

/// <summary>A fight requested by <c>player:fight</c>; the client's stage request for <see cref="EventId" /> starts it.</summary>
public sealed class LuaFight
{
    // The client asks for the stage at once. When it does not, the player's next battle of the event is an ordinary one.
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    public DateTime RequestedAt { get; init; } = DateTime.UtcNow;
    public bool IsExpired => DateTime.UtcNow - RequestedAt > Lifetime;
    public required string ModId { get; init; }
    public required int EventId { get; init; }

    /// <summary>The mod's own name for the fight; it reads the name back from the battle as <c>battle.tag</c>.</summary>
    public string? Tag { get; init; }
    public List<List<int>> Waves { get; init; } = [];
    public List<int> AvatarIds { get; init; } = [];
    public int Level { get; init; }
    public uint Hp { get; init; }
}
