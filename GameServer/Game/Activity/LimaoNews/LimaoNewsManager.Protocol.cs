using March7thHoney.GameServer.Server.Packet.Send.LimaoNews;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.LimaoNews;

public sealed partial class LimaoNewsManager
{
    // This is the last snapshot sent on this connection. A fresh login always rebuilds it from the save.
    private sealed record View(HashSet<uint> Conditions, HashSet<uint> Staff, List<FNIDNGOGAFF> Surveys,
        Dictionary<uint, LGGGHFDBCFN> Events, Dictionary<uint, PBLBAAMLNLH> Posts, HashSet<uint> Messages,
        uint Recommendation);

    private View? _lastView;
    private DPAJAECBCPA? _filter;

    private View CurrentView()
    {
        var conditions = Conditions();
        var staff = AvailableStaff(conditions);
        PublishAutomaticPosts(conditions);
        // A filter can hide a live tracker temporarily. Only a real completion or a lost unlock clears it.
        if (Data.TrackedSurvey != 0 && (!Config.Surveys.TryGetValue(Data.TrackedSurvey, out var tracked) ||
            SurveyState(tracked, conditions) is LimaoNewsOfficeSurveyState.Finished or LimaoNewsOfficeSurveyState.Unvisible))
        {
            Data.TrackedSurvey = 0;
            MarkDirty();
        }
        var surveys = new List<FNIDNGOGAFF>();
        foreach (var (id, row) in Config.Surveys.OrderBy(pair => pair.Key))
        {
            var state = SurveyState(row, conditions);
            if (state == LimaoNewsOfficeSurveyState.Unvisible) continue;
            if (_filter is { } filter &&
                (filter.IAEAJKJDCHO.Count > 0 && !filter.IAEAJKJDCHO.Contains(row.Type) ||
                 filter.HBEHCHBCBPG.Count > 0 && !filter.HBEHCHBCBPG.Contains(row.Location) ||
                 filter.CMNOBDCMGHE.Count > 0 && !filter.CMNOBDCMGHE.Contains(state))) continue;
            var reporter = row.Staff.FirstOrDefault(staff.Contains);
            if (reporter == 0) continue;
            surveys.Add(new FNIDNGOGAFF { KPKJALDCMIK = id, IIADKFFPKGP = reporter });
        }

        var targets = RunningOfficeEvents();
        var events = new Dictionary<uint, LGGGHFDBCFN>();
        var pending = new HashSet<uint>();
        foreach (var (id, row) in Config.Events)
        {
            var finished = Data.CompletedEvents.TryGetValue(id, out var choice);
            if (!finished && !EventAvailable(id, row, conditions, targets)) continue;
            events.Add(id, new LGGGHFDBCFN
            {
                FDGJLMMEAOF = id, KBDOBOODPAK = choice, HasPassed = finished, Progress = finished ? 1u : 0
            });
            if (!finished && row.Message != 0 && !Data.FinishedMessages.ContainsKey(row.Message))
                pending.Add(row.Message);
        }

        var posts = new Dictionary<uint, PBLBAAMLNLH>();
        for (var index = 0; index < Data.PublishedPosts.Count; index++)
        {
            var id = Data.PublishedPosts[index];
            if (PostProto(id, index) is { } post) posts[id] = post;
        }

        return new View(conditions, staff, surveys, events, posts, pending, Data.TrackedSurvey);
    }

    // LimaoNewsPostService.RefreshSubmittedPost reads the author, display state, submitted flag,
    // submission order and vote in this order. IsUnlocked alone does not add a post to the feed.
    private PBLBAAMLNLH? PostProto(uint id, int index)
    {
        if (index < 0 || !Config.Posts.TryGetValue(id, out var row) || row.Authors.Count == 0) return null;
        return new PBLBAAMLNLH
        {
            CBGODLHCLPK = id,
            BMGBBEMHLIG = row.Authors[0],
            LJHGIFGINOL = 1,
            IsUnlocked = true,
            BBMCAHOMEFN = true,
            MDJMBGPLCDD = (uint)index + 1,
            KBLBFGANMPJ = Data.UpvotedPosts.Contains(id)
        };
    }

    public ValueTask<LimaoNewsGetDataScRsp> GetData() => Serialized(() =>
    {
        _filter = null;
        var view = CurrentView();
        _lastView = view;
        var result = new LimaoNewsGetDataScRsp
        {
            HIHOBEPGLEJ = Data.EnteredMainPage,
            JDGKFGONCJI = view.Recommendation,
            OILCNNHJKLE = new OEIHBAJCCAF()
        };
        result.BEBLBBEEIGH.AddRange(view.Conditions.Order());
        result.BIGCHMJEPKE.AddRange(view.Staff.Order());
        result.LBBGCNIJMJC.AddRange(view.Surveys);
        result.JLADELFEHNO.AddRange(view.Posts.Values);
        result.JEFNJEJFPGK.AddRange(view.Events.Values);
        result.KBMHPOBLMKH.AddRange(view.Messages.Order());
        foreach (var (id, state) in Config.Sponsors)
            result.LFEGDDMBLEE.Add(new KJAMNAOLOLL { MBBGFJGCHGE = id, LJHGIFGINOL = state });
        foreach (var id in Data.PublishedIssues)
        {
            if (!Config.Issues.TryGetValue(id, out var row)) continue;
            var issue = new HDDBFAIFCGK { LFPABLEIKKE = id };
            foreach (var interview in row.Interviews)
                issue.EHFHDELPGLN.Add(new PJPMBOBAMIC
                {
                    BEOHGAADKPH = interview,
                    KBLBFGANMPJ = Data.UpvotedInterviews.Contains(interview)
                });
            result.IDMHGCAIBNK.Add(issue);
        }

        foreach (var (id, choices) in Data.FinishedMessages)
            result.KFCEKGMDPKP.Add(new BMDEEMIDNEL { CEDDGAMLKJK = id, IHOMKIICBLP = { choices } });
        return ValueTask.FromResult(result);
    });

    private async ValueTask PublishChanges(bool forceSurveys = false, uint messageId = 0)
    {
        var before = _lastView;
        var view = CurrentView();
        var changes = new LimaoNewsDataChangeScNotify();
        var list = changes.DGNGMJMPFGK;
        foreach (var condition in view.Conditions.Except(before?.Conditions ?? []).Order())
            list.Add(new OCEAHPDAPFC { OCJCOOLMCGD = condition });
        foreach (var id in view.Staff.Except(before?.Staff ?? []).Order())
            list.Add(new OCEAHPDAPFC { HOCFMNJPCLI = id });
        if (before?.Recommendation != view.Recommendation)
            list.Add(new OCEAHPDAPFC { JDGKFGONCJI = view.Recommendation });
        if (forceSurveys || before == null || !view.Surveys.SequenceEqual(before.Surveys))
            list.Add(new OCEAHPDAPFC { HDMEPMHHOLP = new JPIEAEJIDAO { LMLLNJBLPGC = { view.Surveys } } });
        foreach (var (id, row) in view.Events)
            if (!row.Equals(before?.Events.GetValueOrDefault(id)))
                list.Add(new OCEAHPDAPFC { LDBGGNHLFAM = row });
        foreach (var (id, row) in view.Posts)
            if (!row.Equals(before?.Posts.GetValueOrDefault(id)))
                list.Add(new OCEAHPDAPFC { NOGCKIHEDCE = row });
        foreach (var id in view.Messages.Except(before?.Messages ?? []))
            list.Add(new OCEAHPDAPFC { CGEFHJIEKGF = id });
        if (messageId != 0 && Data.FinishedMessages.TryGetValue(messageId, out var choices))
            list.Add(new OCEAHPDAPFC
            {
                ANLLBMHLFFC = new BMDEEMIDNEL { CEDDGAMLKJK = messageId, IHOMKIICBLP = { choices } }
            });

        _lastView = view;
        if (list.Count > 0) await Player.SendPacket(new PacketLimaoNewsDataChangeScNotify(changes));
    }
}
