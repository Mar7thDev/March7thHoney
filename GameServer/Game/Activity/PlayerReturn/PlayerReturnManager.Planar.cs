using March7thHoney.Database.PlayerReturn;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

public sealed partial class PlayerReturnManager
{
    // Both caverns and planar extraction draw from the same return-player quota. The activity
    // manager holds the common drop gate until the player's items and both ledgers are committed.
    internal (PlayerReturnData Data, ReturnWindow Window, int Remaining)? PlanarAllowance()
    {
        lock (Data)
        {
            if (Refresh() is not { } window || window.RelicUsed is < 0 or >= PlayerReturnRules.RelicMax) return null;
            return (Data, window, PlayerReturnRules.RelicMax - window.RelicUsed);
        }
    }
}
