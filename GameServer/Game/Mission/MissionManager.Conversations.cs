using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    // A running wait in an old save has no start date. Start it once when first observed.
    internal int StartWait(int subId)
    {
        Data.WaitStartDays ??= new();
        if (Data.WaitStartDays.TryGetValue(subId, out var start)) return start;
        start = Data.WaitStartDays.GetOrAdd(subId, ServerTimeProvider.GetResetDay(Player.Data));
        MarkDirty();
        return start;
    }

    public bool HasMetPerformance(uint id) => id is > 0 and <= int.MaxValue &&
        Data.MetPerformances?.ContainsKey((int)id) == true;

    public async ValueTask<Retcode> FinishFirstTalk(uint id)
    {
        if (id is 0 or > int.MaxValue || !GameData.PerformanceEData.ContainsKey((int)id))
            return Retcode.RetReqParaInvalid;

        Data.MetPerformances ??= new();
        if (Data.MetPerformances.TryAdd((int)id, true))
        {
            MarkDirty();
            await HandleFinishType(MissionFinishTypeEnum.FinishFirstTalkPerformance);
        }
        return Retcode.RetSucc;
    }
}
