using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.TarotBook;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.TarotBook;

/// <summary>
/// The book belongs to the account. Opening a pack grants one card and three clues per story. Only the
/// unspent contents are projected back to the client, so reconnecting cannot refill an unlocked story.
/// </summary>
public sealed class TarotBookManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly PlayerTarotBookData _data =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerTarotBookData>(player.Uid);
    private readonly Lock _gate = new();
    private static TarotBookConfig Config => GameData.TarotBookConfig;
    public TarotBookRecord Book => _data.Book;

    // Every row of the 4.8.51 TarotBookStory table uses CCSS, card 9900+CC and clues CCSS01..03.
    public static uint Character(uint story) => story / 100;
    public static uint Card(uint story) => 9900 + Character(story);

    private bool HasSub(int id, bool finished = false) => id == 0 ||
        Player.MissionManager?.GetSubMissionStatus(id) is MissionPhaseEnum.Finish ||
        (!finished && Player.MissionManager?.GetSubMissionStatus(id) == MissionPhaseEnum.Accept);

    private bool Released(TarotPack pack) =>
        (pack.RequireMain == 0 || Player.MissionManager?.GetMainMissionStatus(pack.RequireMain)
            is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish) &&
        HasSub(pack.RequireSub) && HasSub(pack.RequireFinishedSub, true);

    public TarotPack[] Available(TarotBookRecord book) => Config.Packs
        .Where(pack => !book.Opened.Contains(pack.Id)).TakeWhile(Released).ToArray();

    private static IEnumerable<uint> Stories(IEnumerable<uint> packs) => Config.Packs
        .Where(pack => packs.Contains(pack.Id)).SelectMany(pack => pack.Stories).Distinct();

    public static IEnumerable<uint> Unspent(TarotBookRecord book) => Stories(book.Opened).Except(book.Unlocked);

    private void Save(TarotBookRecord book)
    {
        _data.Book = book;
        DatabaseHelper.MarkDirty(Player.Uid);
    }

    public (Retcode Result, TarotBookRecord Book, uint[] Granted) Open(bool bulk)
    {
        lock (_gate)
        {
            var book = Book;
            var available = Available(book);
            if (available.Length == 0)
                return (book.Opened.Length >= Config.Packs.Count ? Retcode.RetTarotBookPackNotAvailable
                    : Retcode.RetTarotBookEnergyNotEnough, book, []);

            var opened = bulk ? available : [available[0]];
            var grants = opened.SelectMany(p => p.Stories).Distinct().Except(book.Unlocked).ToArray();
            if (grants.Length == 0 || grants.Any(id => id is 0 or > 9999) ||
                opened.Any(p => p.Id == 0 || p.Stories.Count == 0))
                return (Retcode.RetTarotBookPackNotAvailable, book, []);

            var next = book with { Opened = [.. book.Opened, .. opened.Select(p => p.Id)] };
            if (bulk)
            {
                grants = Unspent(next).Order().ToArray();
                next = next with { Unlocked = [.. book.Unlocked, .. grants] };
            }
            Save(next);
            return (Retcode.RetSucc, next, grants);
        }
    }

    public (Retcode Result, TarotBookRecord Book) Unlock(uint[] ids)
    {
        lock (_gate)
        {
            var book = Book;
            if (ids.Length == 0 || ids.Distinct().Count() != ids.Length)
                return (Retcode.RetReqParaInvalid, book);
            if (ids.Any(book.Unlocked.Contains)) return (Retcode.RetTarotBookStoryAlreadyUnlock, book);
            if (ids.Any(id => Card(id) != Card(ids[0])))
                return (Retcode.RetTarotBookUnlockStoryCardNotSame, book);

            var remaining = Unspent(book).ToHashSet();
            if (remaining.Count(id => Card(id) == Card(ids[0])) < ids.Length)
                return (Retcode.RetTarotBookCardNotEnough, book);
            if (ids.Any(id => !remaining.Contains(id)))
                return (Retcode.RetTarotBookClueNotEnough, book);
            // A single request can unlock a whole chain of stories on the same card.
            if (ids.Any(id => id % 100 > 1 && !book.Unlocked.Contains(id - 1) && !ids.Contains(id - 1)))
                return (Retcode.RetTarotBookStoryNotUnlock, book);
            var next = book with { Unlocked = [.. book.Unlocked, .. ids] };
            Save(next);
            return (Retcode.RetSucc, next);
        }
    }

    public (Retcode Result, TarotBookRecord Book) Read(uint story)
    {
        lock (_gate)
        {
            var book = Book;
            if (!book.Unlocked.Contains(story)) return (Retcode.RetTarotBookStoryNotUnlock, book);
            if (book.Read.Contains(story)) return (Retcode.RetTarotBookStoryAlreadyFinish, book);
            var next = book with { Read = [.. book.Read, story] };
            Save(next);
            return (Retcode.RetSucc, next);
        }
    }

    private bool CanUnlock(TarotBookRecord book, uint id)
    {
        // The client owns UI-only conditions such as time spent on a page. Enforce story,
        // interaction and collection prerequisites from the server's copy of the book.
        return Config.Interactions.TryGetValue(id, out var rule) && HasSub(rule.RequireSub) &&
               HasSub(rule.RequireFinishedSub, true) && rule.After.All(book.FinishedInteractions.Contains) &&
               book.Unlocked.Length > rule.MoreThan && (rule.Until < 0 || book.Unlocked.Length <= rule.Until);
    }

    public (Retcode Result, uint[] Unlocked) UnlockInteractions(uint[] ids)
    {
        lock (_gate)
        {
            var book = Book;
            if (ids.Length == 0 || ids.Any(id => !Config.Interactions.ContainsKey(id)))
                return (Retcode.RetReqParaInvalid, []);
            var added = ids.Except(book.Interactions).Where(id => CanUnlock(book, id)).ToArray();
            if (added.Length > 0)
                Save(book with { Interactions = [.. book.Interactions, .. added] });
            return (Retcode.RetSucc, added);
        }
    }

    public Retcode FinishInteraction(uint id)
    {
        lock (_gate)
        {
            var book = Book;
            if (!book.Interactions.Contains(id)) return Retcode.RetReqParaInvalid;
            if (book.FinishedInteractions.Contains(id)) return Retcode.RetTarotBookInteractionAlreadyFinish;
            Save(book with { FinishedInteractions = [.. book.FinishedInteractions, id] });
            return Retcode.RetSucc;
        }
    }

    public int Progress(MissionFinishTypeEnum type, int param, List<int>? ids)
    {
        var book = Book;
        return type switch
        {
            MissionFinishTypeEnum.TarotBookOpenPackCnt => book.Opened.Length,
            MissionFinishTypeEnum.TarotBookFinishStoryCnt => book.Read.Length,
            MissionFinishTypeEnum.TarotBookUnlockGivenStoryCnt => book.Unlocked.Count(id => ids?.Contains((int)id) == true),
            MissionFinishTypeEnum.TarotBookFinishGivenStoryCnt => book.Read.Count(id => ids?.Contains((int)id) == true),
            MissionFinishTypeEnum.TarotBookUnlockGivenCharacterStoryCnt => book.Unlocked.Count(id => Character(id) == param),
            MissionFinishTypeEnum.TarotBookFinishInteraction => book.FinishedInteractions.Contains((uint)param) ? 1 : 0,
            _ => 0
        };
    }

    public async ValueTask Advance(params MissionFinishTypeEnum[] types)
    {
        if (Player.MissionManager is not { } missions) return;
        foreach (var type in types) await missions.HandleFinishType(type, pushQuest: false);
        if (Player.QuestManager is { } quests) await quests.SyncQuest();
    }

    public async ValueTask OnMissionChanged(int id, bool finished)
    {
        if (Config.Packs.Any(p => finished ? p.RequireFinishedSub == id : p.RequireSub == id))
            await Player.SendPacket(BasePacket.Create(CmdIds.TarotBookModifyEnergyScNotify,
                new TarotBookModifyEnergyScNotify { SubMissionId = (uint)id, EnergyInfo = (uint)Available(Book).Length }));
    }
}
