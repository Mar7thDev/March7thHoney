using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Scene;

public partial class SceneInstance
{
    private const int FleetBoardGroup = 14;
    private const string FleetIntro = "SGP_SubDone_Intro01";
    private const string FleetFinal = "SGP_SubDone_Adv04";
    private const string FleetReveal = "SGP_SubChestUnlockReq";
    private const string FleetPermanent = "SGP_SubPermanentUnlocked";

    private sealed record FleetChapter(string Complete, int BonusChest, string[] Levels);

    // Group_F20602001_G14 associates each stage with the consecutive chests before its set reward.
    // Adv04 has a separate gate and its own chest. It is not part of Adv123.
    private static readonly FleetChapter[] FleetChapters =
    [
        new("SGP_SubDone_EasyAll", 300007, ["SGP_SubDone_Easy01", "SGP_SubDone_Easy02", "SGP_SubDone_Easy03"]),
        new("SGP_SubDone_HardAll", 300012,
            ["SGP_SubDone_Hard01", "SGP_SubDone_Hard02", "SGP_SubDone_Hard03", "SGP_SubDone_Hard04"]),
        new("SGP_SubDone_Adv123", 300016, ["SGP_SubDone_Adv01", "SGP_SubDone_Adv02", "SGP_SubDone_Adv03"])
    ];

    internal static bool IsFleetBoard(int floorId, int groupId) => floorId == 20602001 && groupId == FleetBoardGroup;

    private bool FleetSolved(string key) => GetGroupProperty(FleetBoardGroup, key) == 1;
    private bool FleetCompleted(FleetChapter chapter) => chapter.Levels.All(FleetSolved);
    private bool FleetStoryComplete => Player.MissionManager?.GetMainMissionStatus(4010268) == MissionPhaseEnum.Finish;
    private bool FleetFreePlay => FleetStoryComplete ||
                                  Player.MissionManager?.GetSubMissionStatus(401026806) == MissionPhaseEnum.Finish;

    // Client requests come from the board's individual stage callbacks, reveal animation and quest
    // ending. The three set totals, final unlock and full completion are server-owned graph outputs.
    internal bool CanSubmitFleetProgress(int groupId, string name, int value)
    {
        if (!IsFleetBoard(FloorId, groupId)) return true;
        if (name == FleetReveal) return value is 0 or 1 && FleetFreePlay && FleetChapters.Any(FleetCompleted);
        if (value != 1) return false;
        if (name == FleetPermanent)
            return FleetStoryComplete || Player.MissionManager?.GetSubMissionStatus(401026809) == MissionPhaseEnum.Finish;
        if (name == FleetIntro)
            return FleetFreePlay || Player.MissionManager?.GetSubMissionStatus(401026802) is
                MissionPhaseEnum.Accept or MissionPhaseEnum.Finish;
        if (!FleetFreePlay) return false;
        if (name == FleetFinal) return FleetChapters.All(FleetCompleted);
        return FleetChapters.Any(chapter => chapter.Levels.Contains(name));
    }

    private bool CanInteractWithFleetChest(EntityProp prop, PropStateEnum target)
    {
        if (!IsFleetBoard(FloorId, prop.GroupId) || prop.InstId is < 300003 or > 300017) return true;
        if (prop.State != PropStateEnum.ChestClosed || target != PropStateEnum.ChestUsed) return false;
        if (prop.InstId == 300003) return FleetSolved(FleetIntro);
        if (!FleetFreePlay) return false;
        if (prop.InstId == 300017) return FleetSolved(FleetFinal) && FleetChapters.All(FleetCompleted);
        foreach (var chapter in FleetChapters)
        {
            if (prop.InstId == chapter.BonusChest) return FleetCompleted(chapter);
            var index = prop.InstId - (chapter.BonusChest - chapter.Levels.Length);
            if (index >= 0 && index < chapter.Levels.Length) return FleetSolved(chapter.Levels[index]);
        }
        return false;
    }

    // On reload the graph repairs a completed set whose animation was interrupted. During live play
    // the camera sequence sends the unlock request after the reveal. A claimed chest stays claimed.
    internal async ValueTask ApplyFleetPuzzleProgress(bool finishReveal = false)
    {
        if (!IsFleetBoard(FloorId, FleetBoardGroup) || !Groups.Contains(FleetBoardGroup) ||
            FindProp(FleetBoardGroup, 300002)?.Excel.ID != 106075) return;

        if (FleetSolved(FleetIntro)) await Reveal(300003);
        if (!FleetFreePlay) return;

        foreach (var chapter in FleetChapters)
        {
            for (var i = 0; i < chapter.Levels.Length; i++)
                if (FleetSolved(chapter.Levels[i])) await Reveal(chapter.BonusChest - chapter.Levels.Length + i);
            if (!FleetCompleted(chapter)) continue;
            await Publish(chapter.Complete);
            await Reveal(chapter.BonusChest, IsLoaded && !finishReveal);
        }

        if (!FleetChapters.All(FleetCompleted)) return;
        await Publish("SGP_SubUnlock_Final");
        if (!FleetSolved(FleetFinal)) return;
        await Publish("SGP_SubDone_All");
        await Reveal(300017);

        async ValueTask Publish(string property)
        {
            if (!FleetSolved(property))
                await UpdateGroupProperty(FleetBoardGroup, property, 1, callEvent: false, sendPacket: IsLoaded);
        }

        async ValueTask Reveal(int instance, bool waitForCamera = false)
        {
            if (FindProp(FleetBoardGroup, instance) is not { } chest ||
                chest.State is not (PropStateEnum.Hidden or PropStateEnum.ChestLocked)) return;
            await chest.SetState(waitForCamera ? PropStateEnum.ChestLocked : PropStateEnum.ChestClosed);
        }
    }
}
