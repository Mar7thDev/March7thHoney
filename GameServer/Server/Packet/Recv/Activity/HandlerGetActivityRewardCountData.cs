using March7thHoney.Data;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Activity;

internal static class ActivityRewardCountBuilder
{
    public static EFGIHHJGCFA BuildForPanel(PlayerInstance player, uint panelId)
    {
        var result = new EFGIHHJGCFA { PanelId = panelId };
        if (!GameData.ActivityQuestRewardConfigData.TryGetValue((int)panelId, out var association))
            return result;

        var totals = new Dictionary<int, int>();
        var claimed = new Dictionary<int, int>();

        foreach (var groupId in association.QuestTabGroupList)
        {
            if (!GameData.ActivityQuestRewardTabData.TryGetValue(groupId, out var group)) continue;
            foreach (var tabId in group.QuestTabList)
            {
                if (!GameData.ActivityQuestRewardDataData.TryGetValue(tabId, out var tab)) continue;
                foreach (var questId in tab.QuestList)
                    Accumulate(player, questId, totals, claimed);
            }
        }

        if (association.FinalRewardQuest != 0)
            Accumulate(player, association.FinalRewardQuest, totals, claimed);

        foreach (var (itemId, target) in totals.OrderBy(kv => kv.Key))
        {
            result.PGMDGPEKDGB.Add(new BOMPFHOMMBH
            {
                ItemId = (uint)itemId,
                Target = (uint)target,
                Num = (uint)claimed.GetValueOrDefault(itemId)
            });
        }

        return result;
    }

    private static void Accumulate(PlayerInstance player, int questId, Dictionary<int, int> totals,
        Dictionary<int, int> claimed)
    {
        if (!GameData.QuestDataData.TryGetValue(questId, out var quest)) return;
        if (!GameData.RewardDataData.TryGetValue(quest.RewardID, out var reward)) return;

        var isClaimed = player.QuestManager?.GetQuestStatus(questId) == QuestStatus.QuestClose;

        if (reward.Hcoin > 0)
        {
            var id = (int)VirtualItemEnum.Hcoin;
            totals[id] = totals.GetValueOrDefault(id) + reward.Hcoin;
            if (isClaimed) claimed[id] = claimed.GetValueOrDefault(id) + reward.Hcoin;
        }

        foreach (var (itemId, count) in reward.GetItems())
        {
            if (itemId == 0 || count <= 0) continue;
            totals[itemId] = totals.GetValueOrDefault(itemId) + count;
            if (isClaimed) claimed[itemId] = claimed.GetValueOrDefault(itemId) + count;
        }
    }
}

[Opcode(CmdIds.GetActivityRewardCountDataCsReq)]
public sealed class HandlerGetActivityRewardCountDataCsReq : Handler<GetActivityRewardCountDataCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        GetActivityRewardCountDataCsReq req)
    {
        var rsp = new GetActivityRewardCountDataScRsp { Retcode = (uint)Retcode.RetSucc };
        foreach (var panelId in req.DDMEHPDHPLM)
            rsp.ContentPackageList.Add(ActivityRewardCountBuilder.BuildForPanel(player, panelId));

        await connection.SendPacket(BasePacket.Create(CmdIds.GetActivityRewardCountDataScRsp, rsp));
    }
}

[Opcode(CmdIds.GetAllActivityRewardCountDataCsReq)]
public sealed class HandlerGetAllActivityRewardCountDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var rsp = new GetAllActivityRewardCountDataScRsp { Retcode = (uint)Retcode.RetSucc };
        foreach (var panelId in GameData.ActivityQuestRewardConfigData.Keys.Order())
            rsp.ContentPackageList.Add(ActivityRewardCountBuilder.BuildForPanel(player, (uint)panelId));

        await connection.SendPacket(BasePacket.Create(CmdIds.GetAllActivityRewardCountDataScRsp, rsp));
    }
}
