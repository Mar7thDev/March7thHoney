using March7thHoney.Data.Custom;
using March7thHoney.Database.StarRoads;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

public partial class StarRoadsManager
{
    /// <summary>Only a story that has actually triggered in this galaxy can settle a result.</summary>
    public Retcode CompleteStory(uint storyId, IReadOnlyList<uint> options)
    {
        if (!EnsureGalaxy() || _record is not { } record || Config.GetStory(storyId) is not { } story ||
            story.Galaxy != record.GalaxyId || !record.Stories.TryGetValue(storyId, out var finished))
            return InvalidRequest;
        if (finished)
        {
            // Old saves only kept the finished flag. Never attempt to reconstruct an old selection or pay it again.
            return !record.StoryReports.TryGetValue(storyId, out var old) || old.Choices.SequenceEqual(options)
                ? Retcode.RetSucc : InvalidRequest;
        }

        var report = ResolveStory(story, options);
        if (report == null || Config.StoryResults.FirstOrDefault(row => row.Id == report.ResultId) is not { } result ||
            result.Effects.Any(effect => Config.GetEffect(effect) == null)) return InvalidRequest;

        record.Stories[storyId] = true;
        record.StoryReports[storyId] = report;
        foreach (var effect in result.Effects) GrantEffect(effect, storyId);
        Settle();
        return Retcode.RetSucc;
    }

    // AEINAJOGHAE.IDHIHNMIKGB serializes both automatic BranchIndex entries and explicit OptionIndex
    // entries. A branch root can live only in StarRoadSequenceBranches. The first satisfied condition
    // wins and the reported branch must agree, so a client cannot select an unavailable outcome.
    private StarRoadsStoryReport? ResolveStory(StarRoadsStoryConfig story, IReadOnlyList<uint> options)
    {
        var sequenceId = story.Sequence;
        var picked = 0;
        var visited = new HashSet<uint>();
        var report = new StarRoadsStoryReport();
        while (sequenceId != 0 && visited.Add(sequenceId))
        {
            var sequence = Config.Sequences.FirstOrDefault(row => row.Id == sequenceId);
            if (sequence == null) return null;
            report.SequenceIds.Add(sequenceId);
            if (sequence.Branches.Count > 0)
            {
                var branch = sequence.Branches.OrderBy(row => row.Index)
                    .FirstOrDefault(row => row.Condition == 0 || IsConditionMet(row.Condition));
                if (branch == null || picked >= options.Count || options[picked++] != branch.Index) return null;
                sequenceId = branch.Next;
                continue;
            }

            var resultId = sequence.Result;
            sequenceId = sequence.Next;
            if (sequence.Options.Count > 0)
            {
                if (picked >= options.Count) return null;
                var index = options[picked++];
                var option = sequence.Options.FirstOrDefault(row => row.Index == index);
                if (option == null) return null;
                resultId = option.Result;
                sequenceId = option.Next;
            }
            if (resultId == 0) continue;
            if (picked != options.Count) return null;
            report.ResultId = resultId;
            report.Choices = [.. options];
            return report;
        }
        return null;
    }

    public Retcode FinishGuide(uint guideId)
    {
        if (!EnsureGalaxy() || _record is not { } record ||
            Config.Guides.FirstOrDefault(row => row.Id == guideId && row.Galaxy == record.GalaxyId) is not { } guide)
            return InvalidRequest;
        if (record.FinishedGuides.Contains(guideId)) return Retcode.RetSucc;
        if (!guide.Requires.All(record.FinishedGuides.Contains)) return InvalidRequest;
        var triggered = guide.Trigger switch
        {
            "GalaxyInit" => true,
            "DialogOpen" => true, // The dialogue window is local to the client.
            "StoryFinish" => record.Stories.GetValueOrDefault(guide.Param),
            "QuestFinish" => record.Quests.GetValueOrDefault(guide.Param)?.IsFinished == true,
            "GuideFinish" => record.FinishedGuides.Contains(guide.Param),
            "StarExplore" => IsExplored(guide.Param),
            _ => false
        };
        if (!triggered) return InvalidRequest;
        record.FinishedGuides.Add(guideId);
        Settle();
        return Retcode.RetSucc;
    }

    /// <summary>
    ///     Fiction checkpoints use the chapter id, independent of the currently open map. The client can
    ///     skip a linear passage or revisit a choice. Walk from the chapter root with a visited set because
    ///     chapter 1002 contains two loops back to 100206.
    /// </summary>
    public Retcode SaveFictionCheckpoint(uint chapterId, uint sequenceId)
    {
        if (!IsAvailable || Config.Fictions.FirstOrDefault(row => row.Id == chapterId) is not { } chapter ||
            Config.GetGalaxy(chapter.Galaxy) is not { } galaxy ||
            (!Data.Galaxies.ContainsKey(galaxy.Id) && !IsUnlocked(galaxy))) return InvalidRequest;
        if (sequenceId == 0)
        {
            if (Data.FictionCheckpoints.Remove(chapterId)) MarkDirty();
            return Retcode.RetSucc;
        }

        var pending = new Stack<uint>();
        var visited = new HashSet<uint>();
        pending.Push(chapter.Root);
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current)) continue;
            var node = chapter.Sequences.FirstOrDefault(row => row.Id == current);
            if (node == null) continue;
            if (node.Id == sequenceId)
            {
                Data.FictionCheckpoints[chapterId] = node.Id;
                if (node.Ending != 0) Data.FictionEndings[chapterId] = node.Ending;
                MarkDirty();
                return Retcode.RetSucc;
            }

            foreach (var next in node.Next) pending.Push(next);
        }

        return InvalidRequest;
    }
}
