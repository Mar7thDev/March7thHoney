namespace March7thHoney.Database.Player;

/// <summary>Per-player values that Lua mods keep with <c>player:save</c>, keyed "modId/key".</summary>
[DbTable("lua_mod_data")]
public class LuaModData : BaseDatabaseDataHelper
{
    public Dictionary<string, string> Values { get; set; } = [];
}
