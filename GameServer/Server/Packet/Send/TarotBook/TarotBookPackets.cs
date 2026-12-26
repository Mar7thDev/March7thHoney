using Google.Protobuf.Collections;
using March7thHoney.Database.TarotBook;
using March7thHoney.GameServer.Game.Activity.TarotBook;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.TarotBook;

/// <summary>4.8.51 HPONPMMKCNF replaces collections on query/unlock, but adds the maps on OpenPack.</summary>
public static class TarotBookPackets
{
    private static void Inventory(MapField<uint, uint> cards, MapField<uint, uint> clues, IEnumerable<uint> stories)
    {
        foreach (var story in stories)
        {
            var card = TarotBookManager.Card(story);
            cards[card] = cards.GetValueOrDefault(card) + 1;
            for (uint clue = 1; clue <= 3; clue++) clues[story * 100 + clue] = 1;
        }
    }

    private static LIONJNJEBBF Level(TarotBookRecord book, uint character)
    {
        var unlocked = book.Unlocked.Count(id => TarotBookManager.Character(id) == character);
        var read = book.Read.Count(id => TarotBookManager.Character(id) == character);
        return new LIONJNJEBBF { Id = character, Level = (uint)(unlocked + (read == 5 ? 1 : 0)) };
    }

    private static OHCFIOOIKND Collection(TarotBookRecord book)
    {
        var data = new OHCFIOOIKND();
        foreach (var character in book.Unlocked.Select(TarotBookManager.Character).Distinct())
            data.LNFCBCDNFDL.Add(Level(book, character));
        foreach (var id in book.Unlocked)
            data.ILKLAJBGKKI.Add(new AOMMAFEOBOA { Id = id, HasPassed = book.Read.Contains(id) });
        return data;
    }

    public static TarotBookGetDataScRsp Query(TarotBookManager manager)
    {
        var book = manager.Book;
        var available = manager.Available(book);
        var rsp = new TarotBookGetDataScRsp
        {
            BBEMIGELGJC = Collection(book),
            Interaction = new GMBGLBHEFDI(),
            EnergyInfo = (uint)available.Length,
            HBLKMBHGLNO = available.FirstOrDefault()?.Id ?? 0,
            LOCEBOCJGEC = book.Opened.LastOrDefault()
        };
        rsp.Interaction.FPPJGGJCJIH.AddRange(book.Interactions);
        rsp.Interaction.HKFDNIFACFH.AddRange(book.FinishedInteractions);
        Inventory(rsp.IJOJMJOMELA, rsp.IMNNLHCAKML, TarotBookManager.Unspent(book));
        return rsp;
    }

    public static TarotBookOpenPackScRsp Open(TarotBookManager manager, Retcode result, TarotBookRecord book, uint[] granted)
    {
        var available = manager.Available(book);
        var rsp = new TarotBookOpenPackScRsp
        {
            Retcode = (uint)result,
            EnergyInfo = (uint)available.Length,
            HBLKMBHGLNO = available.FirstOrDefault()?.Id ?? 0,
            LOCEBOCJGEC = book.Opened.LastOrDefault()
        };
        Inventory(rsp.NLAANGNGAIA, rsp.KMNLFHLINFB, granted);
        return rsp;
    }

    public static TarotBookMultiOpenPackAndUnlockStoryScRsp Bulk(TarotBookManager manager, Retcode result,
        TarotBookRecord book, uint[] unlocked)
    {
        var available = manager.Available(book);
        var rsp = new TarotBookMultiOpenPackAndUnlockStoryScRsp
        {
            Retcode = (uint)result,
            EnergyInfo = (uint)available.Length,
            HBLKMBHGLNO = available.FirstOrDefault()?.Id ?? 0,
            LOCEBOCJGEC = book.Opened.LastOrDefault(),
            BBEMIGELGJC = Collection(book)
        };
        rsp.LNOAAOAFJJE.AddRange(unlocked);
        Inventory(rsp.IJOJMJOMELA, rsp.IMNNLHCAKML, TarotBookManager.Unspent(book));
        return rsp;
    }

    public static TarotBookUnlockStoryScRsp Unlock(Retcode result, TarotBookRecord book, uint[] ids)
    {
        var rsp = new TarotBookUnlockStoryScRsp { Retcode = (uint)result };
        if (result != Retcode.RetSucc) return rsp;
        rsp.BHFHFONGHML.AddRange(ids);
        rsp.CLLIKPONHOC = Level(book, TarotBookManager.Character(ids[0]));
        Inventory(rsp.IJOJMJOMELA, rsp.IMNNLHCAKML, TarotBookManager.Unspent(book));
        return rsp;
    }

    public static TarotBookFinishStoryScRsp Read(Retcode result, TarotBookRecord book, uint id) =>
        new() { Retcode = (uint)result, LNAHJENGELA = id, BBEMIGELGJC = Collection(book) };
}
