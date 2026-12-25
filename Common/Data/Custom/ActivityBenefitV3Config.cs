using Newtonsoft.Json;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Scratch cards (client module ActivityBenefitV3Module). The client builds the activity from three tables (rows
///     EECFCCHOEPF, MJJLMMDEDEJ and FMMCIBIDMNB); its term and prize tables have no rows in 4.8.51, so the lists of
///     Config/Custom/ActivityBenefitV3.json are empty until a version ships them. Loaded on every boot and not stored in Resource.bin.
/// </summary>
public class ActivityBenefitV3Config
{
    /// <summary>In the order of the client's term id list: card indexes continue from one term to the next.</summary>
    [JsonProperty("Terms")] public List<ActivityBenefitV3TermRow> Terms { get; set; } = [];

    [JsonProperty("Prizes")] public List<ActivityBenefitV3PrizeRow> Prizes { get; set; } = [];

    public ActivityBenefitV3TermRow? GetTerm(int id) => Terms.FirstOrDefault(x => x.TermId == id);

    public int GetRewardId(int prizeId) => Prizes.FirstOrDefault(x => x.PrizeId == prizeId)?.RewardId ?? 0;

    /// <summary>The index of a term's first card; the client numbers the cards of all terms from 1.</summary>
    public int GetFirstCardIndex(ActivityBenefitV3TermRow term) =>
        1 + Terms.TakeWhile(x => x != term).Sum(x => x.Days);
}

public class ActivityBenefitV3TermRow
{
    [JsonProperty("TermID")] public int TermId { get; set; }

    /// <summary>The activity module whose schedule opens the term.</summary>
    [JsonProperty("OpenModuleID")] public int OpenModuleId { get; set; }

    [JsonProperty("TicketItemID")] public int TicketItemId { get; set; }

    /// <summary>Slots on one card.</summary>
    [JsonProperty("SlotNum")] public int SlotNum { get; set; }

    /// <summary>Cards of the term, one per day.</summary>
    [JsonProperty("Days")] public int Days { get; set; }

    // The rest never reaches the client's tables: it is what the official server decides.

    /// <summary>Slots that can be scratched for each day the term has been open.</summary>
    [JsonProperty("DailyScratchNum")] public int DailyScratchNum { get; set; }

    /// <summary>Prize ids a slot is drawn from; an id listed twice is twice as likely.</summary>
    [JsonProperty("PrizePool")] public List<int> PrizePool { get; set; } = [];

    /// <summary>Unix time of the draw that closes the cards and shares out the Stellar Jade; 0 = no draw.</summary>
    [JsonProperty("DrawTime")] public long DrawTime { get; set; }

    [JsonProperty("DivideHcoinSum")] public int DivideHcoinSum { get; set; }
    [JsonProperty("TotalTicketNum")] public int TotalTicketNum { get; set; }

    public int DivideHcoinPerTicket => TotalTicketNum > 0 ? DivideHcoinSum / TotalTicketNum : 0;
}

public class ActivityBenefitV3PrizeRow
{
    [JsonProperty("PrizeID")] public int PrizeId { get; set; }
    [JsonProperty("RewardID")] public int RewardId { get; set; }
}
