using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.BenefitV3;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.DailyActive;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;
using March7thHoney.Util;
using ActivityScheduleData = March7thHoney.Data.Custom.ActivityScheduleData;

namespace March7thHoney.GameServer.Game.Activity.BenefitV3;

/// <summary>
///     Scratch cards (client module ActivityBenefitV3Module, commands 11025-11040). A term opens one card a day; its
///     slots hide prizes, some of which are tickets. At the draw the term's Stellar Jade is shared out by tickets.
///     The client only shows what it is told, so the daily number of scratches, the prize odds and the draw come from
///     the configuration.
/// </summary>
public class BenefitV3Manager(PlayerInstance player) : BasePlayerComponent(player)
{
    private const long SecondsPerDay = 24 * 60 * 60;

    public PlayerBenefitV3Data Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerBenefitV3Data>(player.Uid);

    private static ActivityBenefitV3Config Config => GameData.ActivityBenefitV3Config;

    private long Now => ServerTimeProvider.GetServerUnixSec(Player.Data);

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    #region Term state

    private static ActivityScheduleData? GetSchedule(ActivityBenefitV3TermRow term) =>
        GameData.ActivityConfig.ScheduleData.FirstOrDefault(x => x.ActivityId == term.OpenModuleId);

    /// <summary>Cards opened so far: one on the term's first day and one more at each daily reset; 0 = not open.</summary>
    private int GetOpenDays(ActivityBenefitV3TermRow term)
    {
        var now = Now;
        var schedule = GetSchedule(term);
        if (schedule == null || now < schedule.BeginTime) return 0;
        var firstDay = DailyResetClock.WindowStart(schedule.BeginTime, DailyResetClock.UtcOffsetHours,
            DailyResetClock.ResetHour);
        return (int)Math.Min((now - firstDay) / SecondsPerDay + 1, term.Days);
    }

    private bool IsDrawn(ActivityBenefitV3TermRow term) => term.DrawTime > 0 && Now >= term.DrawTime;

    private int GetRemainScratchNum(ActivityBenefitV3TermRow term) =>
        Math.Max(GetOpenDays(term) * term.DailyScratchNum - GetRecord(term).Cards.Values.Sum(x => x.Count), 0);

    private BenefitV3TermRecord GetRecord(ActivityBenefitV3TermRow term)
    {
        if (!Data.Terms.TryGetValue(term.TermId, out var record))
            Data.Terms[term.TermId] = record = new BenefitV3TermRecord { TermId = term.TermId };
        return record;
    }

    /// <summary>The tickets that take part in the draw: the ones held when the player first sees its result.</summary>
    private int GetDrawnTicketNum(ActivityBenefitV3TermRow term)
    {
        var record = GetRecord(term);
        if (record.DrawnTicketNum >= 0) return record.DrawnTicketNum;
        record.DrawnTicketNum = Player.InventoryManager!.GetItem(term.TicketItemId)?.Count ?? 0;
        MarkDirty();
        return record.DrawnTicketNum;
    }

    #endregion

    #region Protocol

    /// <summary>GetData reply: the client unlocks the terms and cards that are listed.</summary>
    public CGOOACCGLOM ToProto()
    {
        var proto = new CGOOACCGLOM();
        foreach (var term in Config.Terms)
        {
            var openDays = GetOpenDays(term);
            if (openDays == 0) continue;

            var record = GetRecord(term);
            var isDrawn = IsDrawn(term);
            var info = new IGDPMLGBHIP
            {
                JIAEAABJHBC = (uint)term.TermId,
                DFPBGMAHJEC = (uint)GetRemainScratchNum(term),
                LCHECNNOIDJ = isDrawn
            };
            if (isDrawn)
                info.MJIBJEEBJNJ = new LPHPOFIINEB
                {
                    MFNGLBBOFGH = (uint)term.DivideHcoinSum,
                    FGMGHAFBFFD = (uint)term.TotalTicketNum,
                    KMMGFJKKKKD = (uint)GetDrawnTicketNum(term),
                    IOPFPIIOCHI = (uint)term.DivideHcoinPerTicket,
                    AHDCGHABALN = record.IsDivideTaken
                };
            proto.CDLMIIEGGCB.Add(info);

            var firstCard = Config.GetFirstCardIndex(term);
            for (var cardIndex = firstCard; cardIndex < firstCard + openDays; cardIndex++)
            {
                var card = new MFCKMCPHFGO { AAIDCOJPLCI = (uint)cardIndex, JIAEAABJHBC = (uint)term.TermId };
                card.LFLFEKEAOCL.AddRange(ToSlotProto(record.Cards.GetValueOrDefault(cardIndex) ?? []));
                proto.NCOCCKBCPPO.Add(card);
            }
        }

        return proto;
    }

    public static IEnumerable<ONFAHOKAFEC> ToSlotProto(IEnumerable<int> prizeIds) =>
        prizeIds.Select((prizeId, i) => new ONFAHOKAFEC { CLFBBAPEPML = (uint)i + 1, JENKDACFCDO = (uint)prizeId });

    #endregion

    /// <summary>
    ///     Scratches a card. The request names only the card, and the client subtracts however many slots the reply adds
    ///     from its remaining number, so every slot the remaining number covers is opened at once.
    /// </summary>
    public async ValueTask<(Retcode, List<int> Slots, List<ItemData> Items)> ScratchCard(int cardIndex)
    {
        var term = Config.Terms.FirstOrDefault(x =>
            cardIndex >= Config.GetFirstCardIndex(x) && cardIndex < Config.GetFirstCardIndex(x) + GetOpenDays(x));
        if (term == null || term.PrizePool.Count == 0 || IsDrawn(term)) return (Retcode.RetFail, [], []);

        var record = GetRecord(term);
        var slots = record.Cards.GetValueOrDefault(cardIndex) ?? [];
        var count = Math.Min(GetRemainScratchNum(term), term.SlotNum - slots.Count);
        if (count <= 0) return (Retcode.RetFail, [], []);

        var prizes = Enumerable.Range(0, count).Select(_ => term.PrizePool.RandomElement()).ToList();
        slots.AddRange(prizes);
        record.Cards[cardIndex] = slots;
        MarkDirty();

        var items = new List<ItemData>();
        foreach (var prizeId in prizes)
            items.AddRange(await Player.InventoryManager!.HandleReward(Config.GetRewardId(prizeId)));
        return (Retcode.RetSucc, slots, items);
    }

    /// <summary>Pays the player's share of a drawn term, once and while the term's schedule is running.</summary>
    public async ValueTask<(Retcode, List<ItemData>)> TakeDivideReward(int termId)
    {
        var term = Config.GetTerm(termId);
        if (term == null || !IsDrawn(term) || GetOpenDays(term) == 0 || Now > GetSchedule(term)!.EndTime)
            return (Retcode.RetFail, []);

        var record = GetRecord(term);
        var amount = GetDrawnTicketNum(term) * term.DivideHcoinPerTicket;
        if (record.IsDivideTaken || amount <= 0) return (Retcode.RetFail, []);

        record.IsDivideTaken = true;
        MarkDirty();
        var item = await Player.InventoryManager!.AddItem((int)VirtualItemEnum.Hcoin, amount, false);
        var items = new List<ItemData>();
        if (item != null) items.Add(item);
        return (Retcode.RetSucc, items);
    }
}
