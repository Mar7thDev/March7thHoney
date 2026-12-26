using March7thHoney.Database;
using March7thHoney.Enums.Item;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using static March7thHoney.GameServer.Game.Activity.PlayerReturn.PlayerReturnRules;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

public sealed partial class PlayerReturnManager
{
    // MultipleDropModule reads the remaining attempts from the common list and updates the
    // cap and lifetime consumption separately via SyncGamePlayMultiDropInfo.
    public List<BMJHAHOLEGH> GetDrops()
    {
        lock (Data)
        {
            if (Refresh() is not { } window) return [];
            return
            [
                Row(CalyxRow, CalyxMax, window.CalyxUsed),
                Row(RelicRow, RelicMax, window.RelicUsed)
            ];
        }

        static BMJHAHOLEGH Row(uint id, int maximum, int used) => new()
        {
            PanelId = id, TotalCount = (uint)maximum, NEKCONMFFFE = (uint)maximum,
            KFBIODICKGC = (uint)Math.Clamp(used, 0, maximum)
        };
    }

    internal static NGLOBFBCGBB Remaining(BMJHAHOLEGH row) => new()
    {
        Id = row.PanelId, CLLFACKFNBO = row.TotalCount - row.KFBIODICKGC
    };

    // ActivityManager serializes both pools through its drop gate. Only consume the selected
    // quota after a successful roll, including the last run in a mixed sweep.
    internal Action? PrepareDrop(CocoonTypeEnum type)
    {
        lock (Data)
        {
            if (Refresh() is not { } window) return null;
            if (type == CocoonTypeEnum.TYPE_NORMAL && window.CalyxUsed is >= 0 and < CalyxMax)
                return () => { lock (Data) window.CalyxUsed++; };
            if (type == CocoonTypeEnum.TYPE_RELIC && window.RelicUsed is >= 0 and < RelicMax)
                return () => { lock (Data) window.RelicUsed++; };
            return null;
        }
    }

    internal async ValueTask NotifyDrops()
    {
        var update = new MultipleDropInfoNotify();
        foreach (var row in GetDrops())
        {
            update.FAFFFJGJHHC.Add(row);
            update.MOPAGKNEMOD.Add(Remaining(row));
        }
        await Player.SendPacket(BasePacket.Create(CmdIds.MultipleDropInfoNotify, update));
    }
}
