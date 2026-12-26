using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.Proto;

internal static partial class World701BranchesRegression
{
    private sealed partial class Route
    {
        public async Task SoundCats(bool combat)
        {
            await Enter(1060101);
            Scene.Player.Data.Level = 20;
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            Verify("the mascot investigations observe their level gate even on direct acceptance",
                Missions.GetMainMissionStatus(4010223) == MissionPhaseEnum.None &&
                (await Accept(4010223)).Retcode != 0 && !Doing(401022303));
            Scene.Player.Data.Level = 21;
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            Require(Doing(401026701) && Doing(401026901) && Doing(401022303) && Doing(401022305),
                "level 21 did not unlock the investigation series");
            var before = Owned(120007);
            var tokens = Owned(150104);
            var count = 0;
            foreach (var (main, entry, board, followup, saved) in new (int, uint, int, int, string)[]
                     {
                         (4010223, 1060101, 158, 292, "FSV_BopMissionFinish_02"),
                         (4010224, 1060101, 162, 294, "FSV_BopMissionFinish_01"),
                         (4010225, 2060101, 148, 0, "FSV_BopMissionFinish_02"),
                         (4010226, 2060101, 115, 149, "FSV_BopMissionFinish_01"),
                         (4010227, 2060101, 120, 151, "FSV_BopMissionFinish_03"),
                         (4010229, 2060201, 167, 218, "FSV_BopMissionFinish_01"),
                         (4010266, 2060201, 168, 220, "FSV_BopMissionFinish_02"),
                         (4010269, 2060905, 59, 61, "FSV_BopMissionFinish_01")
                     })
            {
                if (Scene.EntryId != entry) await Enter(entry);
                var mascot = Prop(board, 300001);
                var singleBattle = main == 4010225;
                var singlePuzzle = main == 4010269;
                var battle = main * 100 + 3;
                var puzzle = main * 100 + (singlePuzzle ? 1 : 5);
                var talk = main * 100 + (singlePuzzle ? 2 : 4);
                Require(mascot.Excel.ID == 106016 && (singleBattle || mascot.State == PropStateEnum.ChestLocked),
                    $"the sound cat {board} was not ready ({mascot.State})");
                if (singleBattle || combat && !singlePuzzle)
                {
                    await Battle(battle);
                    Require(Scene.GetFloorSavedValue(saved) == 1, $"event {battle} did not update {saved}");
                }
                else
                {
                    // The successful puzzle graph sends Clt_TriggerOpen before the talk and
                    // Clt_TriggerUse only after the talk has set the final saved value.
                    await Press(mascot, 111120);
                    Require(Finished(puzzle) && Scene.GetGroupProperty(board, "SGP_SCFinish") == 1,
                        $"puzzle {board} did not publish its group property");
                    if (!singlePuzzle) Require(!Finished(battle), $"puzzle {board} forged a stage win");
                }

                if (!singleBattle)
                {
                    Require(Doing(talk) && Owned(120007) == before + count * 60,
                        $"the reward was paid before the encounter at {board}");
                    var floor = Scene.FloorId;
                    Require(HasActor(await Map((uint)floor), (uint)followup, (uint)talk),
                        $"follow-up {followup} is absent after board {board}");
                    mascot = Prop(board, 300001);
                    Require(mascot.State == PropStateEnum.ChestClosed, $"board {board} did not open for the dialogue");
                    await Press(mascot, 112131);
                    Require(mascot.State == PropStateEnum.ChestClosed, $"board {board} was consumed before the talk");
                    await Talk(talk);
                    Require(Scene.GetFloorSavedValue(saved) == 2, $"talk {talk} did not finalize the saved value");
                    mascot = Prop(board, 300001);
                    await Press(mascot, 112131);
                    await Press(mascot, 112131);
                    Require(mascot.State == PropStateEnum.ChestUsed, $"board {board} did not finish");
                    if (!singlePuzzle)
                        Verify($"board {board} keeps the unplayed {(combat ? "puzzle" : "battle")} outcome incomplete",
                            !Finished(combat ? puzzle : battle));

                    if (board == 158)
                    {
                        await Enter(2060201);
                        var map = await Map((uint)floor);
                        Require(map.FloorSavedValueMap.GetValueOrDefault(saved) == 2,
                            "the remote town map lost the completed mascot");
                        await Enter(entry);
                        Require(Prop(board, 300001).State == PropStateEnum.ChestUsed,
                            "the completed mascot reopened after travel");
                    }
                }

                count++;
                Require(Missions.GetMainMissionStatus(main) == MissionPhaseEnum.Finish &&
                        Owned(120007) == before + count * 60 && Owned(150104) == tokens + count,
                    $"reward or completion missing after mascot {main}");
                if (!singlePuzzle)
                    Require(Missions.GetMissionProgress(401026701) == count, $"wrong combined progress after {main}");
            }
            Verify($"the mascot encounters (combat={combat}) close the linked chapter objective",
                Missions.GetMainMissionStatus(4010267) == MissionPhaseEnum.Finish);
        }

        public async Task SoundCatAccess()
        {
            await Enter(2060905);
            Scene.Player.Data.Level = 21;
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            Require(Doing(401026901), "the standalone mascot puzzle did not start");
            Verify("directly writing a sound cat completion cannot bypass the puzzle interaction",
                (await Set(59, "SGP_SCFinish")).Retcode != 0 && Doing(401026901) &&
                Prop(59, 300001).State == PropStateEnum.ChestLocked);
            Missions.Data.SetMainMissionStatus(1065008, MissionPhaseEnum.Finish);
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            Require(HasActor(await Map(20601001), 142, 306001001), "missing outpost interaction");
            await Enter(2060101);
            await Talk(306001001);
            Verify("the outpost side interaction follows chapter 1065008",
                Missions.GetMainMissionStatus(3060010) == MissionPhaseEnum.Finish);
        }

        public async Task ChangleFollowup()
        {
            await Enter(1020201);
            Missions.Data.SetMainMissionStatus(1021501, MissionPhaseEnum.Finish);
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            Verify("the new Changle guide waits for Equilibrium 3",
                !Doing(805010101) && !(await Map(10202001)).MazeGroupList.Any(group => group.GroupId is 217 or 218));
            Missions.Data.SetMainMissionStatus(4020103, MissionPhaseEnum.Finish);
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            var guide = await Map(10202001);
            Verify("the Changle guide exposes its active objective without stacking the co-located props",
                HasActor(guide, 217, 805010101) && !guide.MazeGroupList.Any(group => group.GroupId is 170 or 218 or 219) &&
                guide.ClientGroupMissionInfo.UnfinishedMainMissionIdList.Contains(8017101));
            await Talk(805010101);
            var finished = await Map(10202001);
            Verify("the Changle guide leaves only the new permanent conversation after completion",
                Missions.GetMainMissionStatus(8050101) == MissionPhaseEnum.Finish &&
                finished.MazeGroupList.Any(group => group.GroupId == 218) &&
                !finished.MazeGroupList.Any(group => group.GroupId is 170 or 217 or 219) &&
                finished.FloorSavedValueMap.GetValueOrDefault("ChallengeStoryAfter") == 1 &&
                finished.FloorSavedValueMap.GetValueOrDefault("ChallengeStoryEntrance") == 0);
            await Enter(1060101);
            var remote = await Map(10202001);
            Verify("a remote Changle map can distinguish the earlier challenge introduction",
                remote.MazeGroupList.Any(group => group.GroupId == 218) &&
                remote.ClientGroupMissionInfo.UnfinishedMainMissionIdList.Contains(8017101));
        }
    }
}
