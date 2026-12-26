using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Offering;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.LimaoNews;

public sealed partial class LimaoNewsManager
{
    public ValueTask<Retcode> EnterMainPage() => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || Player.MissionManager is not { } missions) return Retcode.RetMissionNotDoing;
        if (!Data.EnteredMainPage)
        {
            Data.EnteredMainPage = true;
            MarkDirty();
        }

        // The story cache written before 400015 was registered stores this exact tutorial step as Unknown.
        // Use its authoritative parent and id without assigning a meaning to any other unknown objective.
        if (missions.GetSubMissionStatus(FirstEntrySub) == MissionPhaseEnum.Accept &&
            GameData.SubMissionInfoData.GetValueOrDefault(FirstEntrySub) is
                { MainMissionId: FirstEntryMain, SubMissionInfo.FinishType: MissionFinishTypeEnum.Unknown })
            await missions.FinishSubMission(FirstEntrySub);
        else
            await missions.HandleFinishType(MissionFinishTypeEnum.LimaoNewsFinishFirstEnterMainPage);
        await PublishChanges();
        return Retcode.RetSucc;
    });

    public ValueTask<Retcode> TrackSurvey(uint id) => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || !Data.EnteredMainPage) return Retcode.RetFail;
        if (id != 0)
        {
            var conditions = Conditions();
            if (!Config.Surveys.TryGetValue(id, out var survey) ||
                SurveyState(survey, conditions) is not (LimaoNewsOfficeSurveyState.Pending or
                    LimaoNewsOfficeSurveyState.Started) || !survey.Staff.Any(AvailableStaff(conditions).Contains))
                return Retcode.RetFail;
        }

        Data.TrackedSurvey = id;
        MarkDirty();
        await PublishChanges();
        return Retcode.RetSucc;
    });

    public ValueTask<Retcode> FilterSurveys(DPAJAECBCPA? filter) => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || !Data.EnteredMainPage) return Retcode.RetFail;
        if (filter != null &&
            (filter.IAEAJKJDCHO.Count > 4 || filter.IAEAJKJDCHO.Any(type => type is < 1 or > 4) ||
             filter.HBEHCHBCBPG.Count > 64 ||
             filter.HBEHCHBCBPG.Any(location => !Config.Surveys.Values.Any(row => row.Location == location)) ||
             filter.CMNOBDCMGHE.Count > 4 || filter.CMNOBDCMGHE.Any(state =>
                 state is < LimaoNewsOfficeSurveyState.Unvisible or > LimaoNewsOfficeSurveyState.Finished)))
            return Retcode.RetFail;
        _filter = filter?.Clone();
        await PublishChanges(forceSurveys: true);
        return Retcode.RetSucc;
    });

    public ValueTask<Retcode> FinishEvent(uint id, uint choice) => Serialized<Retcode>(async () =>
    {
        if (!Config.Events.TryGetValue(id, out var row)) return Retcode.RetFail;
        if (Data.CompletedEvents.TryGetValue(id, out var prior))
            return prior == choice ? Retcode.RetSucc : Retcode.RetFail;
        if (!EventAvailable(id, row, Conditions(), RunningOfficeEvents()) || choice != 0 && !row.Choices.Contains(choice))
            return Retcode.RetFail;

        Data.CompletedEvents = new Dictionary<uint, uint>(Data.CompletedEvents) { [id] = choice };
        MarkDirty();
        if (Player.MissionManager is { } missions)
        {
            await missions.HandleFinishType(MissionFinishTypeEnum.LimaoNewsFinishOfficeEvent, pushQuest: false);
            await missions.HandleFinishType(MissionFinishTypeEnum.LegacyLimaoNewsFinishOfficeEvent);
        }

        await PublishChanges();
        return Retcode.RetSucc;
    });

    public ValueTask<Retcode> FinishReply(uint postId, uint commentId) => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || !Data.EnteredMainPage || !Config.Posts.TryGetValue(postId, out var post) ||
            post.Reply == 0 || post.Reply != commentId || !Data.PublishedPosts.Contains(postId) ||
            Data.RepliedPosts.Contains(postId) || post.ReplyEnds.Any(Conditions().Contains))
            return Retcode.RetFail;
        Data.RepliedPosts = [.. Data.RepliedPosts, postId];
        MarkDirty();
        await PublishChanges();
        return Retcode.RetSucc;
    });

    public ValueTask<Retcode> FinishMessage(uint id, IReadOnlyList<uint> choices) => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || !Data.EnteredMainPage || !Config.MessageChoices.TryGetValue(id, out var allowed) ||
            choices.Count > allowed.Count || choices.Distinct().Count() != choices.Count ||
            choices.Any(choice => !allowed.Contains(choice))) return Retcode.RetFail;
        if (Data.FinishedMessages.TryGetValue(id, out var prior))
            return prior.SequenceEqual(choices) ? Retcode.RetSucc : Retcode.RetFail;
        if (!CurrentView().Messages.Contains(id)) return Retcode.RetFail;

        Data.FinishedMessages = new Dictionary<uint, List<uint>>(Data.FinishedMessages) { [id] = [.. choices] };
        MarkDirty();
        await PublishChanges(messageId: id);
        return Retcode.RetSucc;
    });

    public ValueTask<(Retcode Result, PBLBAAMLNLH? Post)> SubmitPost(uint id) =>
        Serialized<(Retcode, PBLBAAMLNLH?)>(async () =>
        {
            if (!CanEnter || !Data.EnteredMainPage || !Config.Posts.TryGetValue(id, out var post) ||
                post.Automatic || post.Authors.Count == 0 || Data.PublishedPosts.Contains(id) ||
                !Conditions().Contains(post.Submit)) return (Retcode.RetFail, null);
            if (await CreditReward(post.Reward) is not { } credit) return (Retcode.RetFail, null);

            Data.PublishedPosts = [.. Data.PublishedPosts, id];
            MarkDirty();
            await SyncCredit(credit);
            await PublishChanges();
            return (Retcode.RetSucc, PostProto(id, Data.PublishedPosts.IndexOf(id)));
        });

    public ValueTask<Retcode> SubmitIssue(uint id) => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || !Data.EnteredMainPage || !Config.Issues.TryGetValue(id, out var issue) ||
            issue.Interviews.Count == 0 || Data.PublishedIssues.Contains(id)) return Retcode.RetFail;
        var conditions = Conditions();
        if (!conditions.Contains(issue.Show) || !conditions.Contains(issue.Submit) ||
            await CreditReward(issue.Reward) is not { } credit) return Retcode.RetFail;

        Data.PublishedIssues = [.. Data.PublishedIssues, id];
        MarkDirty();
        await SyncCredit(credit);
        await PublishChanges();
        return Retcode.RetSucc;
    });

    private async ValueTask<ItemData?> CreditReward(int rewardId)
    {
        // Every 4.8.51 publication reward is one stack of the office's offering item. Do not consume
        // the publication if a partial cache is missing either row, or if the stack would overflow.
        if (Player.InventoryManager is not { } inventory ||
            !GameData.RewardDataData.TryGetValue(rewardId, out var reward) || reward.Hcoin != 0 ||
            reward.ItemID_1 != OfferingItem || reward.Count_1 <= 0 || reward.GetItems().Count != 1 ||
            !GameData.ItemConfigData.TryGetValue(OfferingItem, out var item) ||
            item.ItemMainType != ItemMainTypeEnum.Material ||
            inventory.GetRemovableCount(OfferingItem) + reward.Count_1 > item.PileLimit) return null;
        return await inventory.AddItem(OfferingItem, reward.Count_1, notify: false, sync: false, returnRaw: true);
    }

    private async ValueTask SyncCredit(ItemData credit)
    {
        await Player.SendPacket(new PacketPlayerSyncScNotify(credit));
        // Some exports include the auto-offer type but omit its level costs. In that case the full
        // balance stays in the inventory until those costs are available.
        if (Player.OfferingManager is not { } offerings ||
            GameData.OfferingTypeConfigData.GetValueOrDefault(OfferingId) is not
                { IsAutoOffer: true, ItemID: OfferingItem } ||
            GameData.OfferingLevelConfigData.GetValueOrDefault(OfferingId) is not { Count: > 0 } levels ||
            !levels.ContainsKey((offerings.Data.Offerings.GetValueOrDefault(OfferingId)?.Level ?? 0) + 1)) return;
        var (result, data) = await offerings.SubmitOfferingItem(OfferingId);
        if (result == Retcode.RetSucc && data != null) await Player.SendPacket(new PacketOfferingInfoScNotify(data));
    }

    public ValueTask<Retcode> Vote(uint id, bool upvote, bool interview) => Serialized<Retcode>(async () =>
    {
        if (!CanEnter || !Data.EnteredMainPage) return Retcode.RetFail;
        if (interview)
        {
            if (!Data.PublishedIssues.Any(issue => Config.Issues.GetValueOrDefault(issue)?.Interviews.Contains(id) == true))
                return Retcode.RetFail;
        }
        else if (!Data.PublishedPosts.Contains(id)) return Retcode.RetFail;

        var votes = interview ? Data.UpvotedInterviews : Data.UpvotedPosts;
        if (votes.Contains(id) == upvote) return Retcode.RetSucc;
        List<uint> updated = upvote ? [.. votes, id] : votes.Where(vote => vote != id).ToList();
        if (interview) Data.UpvotedInterviews = updated;
        else Data.UpvotedPosts = updated;
        MarkDirty();
        await PublishChanges();
        return Retcode.RetSucc;
    });
}
