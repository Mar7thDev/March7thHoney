using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;

internal static partial class World701BranchesRegression
{
    private sealed partial class Route
    {
        private async Task Conversations(params int[] steps)
        {
            foreach (var step in steps) await Talk(step);
        }

        private async Task Section(int sub)
        {
            var section = Missions.GetSubMissionInfo(sub)?.ParamInt1 ?? 0;
            Require(Doing(sub), $"message objective {sub} unavailable");
            var config = GameData.MessageSectionConfigData.GetValueOrDefault(section)
                ?? throw new Blocked($"missing section {section}");
            var payload = new FPDBFGBJOFD { MGPGDLIJKLM = (uint)section };
            var seen = new HashSet<int>();
            var id = config.StartMessageItemIDList.FirstOrDefault();
            while (id != 0 && seen.Add(id))
            {
                var item = GameData.MessageItemConfigData.GetValueOrDefault(id)
                    ?? throw new Blocked($"missing message {id}");
                Require(item.SectionID == section, $"unexpected section for message {id}");
                payload.DPPAFBAHEFH.Add(new MessageItem { ItemId = (uint)id });
                id = item.NextItemIDList.FirstOrDefault();
            }
            Require(id == 0 && seen.Count > 0, $"invalid dialogue in {section}");
            await Request(CmdIds.FinishPerformSectionIdCsReq, new FinishPerformSectionIdCsReq { HBMLBLAJKKL = payload },
                CmdIds.FinishPerformSectionIdScRsp, FinishPerformSectionIdScRsp.Parser);
            Require(Finished(sub), $"performing section {section} did not advance {sub}");
        }

        private async Task Battle(int sub)
        {
            var eventId = Missions.GetSubMissionInfo(sub)?.ParamInt1 ?? 0;
            Require(Doing(sub) && eventId > 0, $"stage objective {sub} unavailable");
            var start = await Request(CmdIds.SceneEnterStageCsReq, new SceneEnterStageCsReq { EventId = (uint)eventId },
                CmdIds.SceneEnterStageScRsp, SceneEnterStageScRsp.Parser);
            var battle = start.BattleInfo ?? throw new Blocked($"battle unavailable for event {eventId}");
            Require(start.Retcode == 0 && battle.MonsterWaveList.Count > 0 && battle.BattleAvatarList.Count > 0 &&
                    battle.StageId == eventId * 10 + Scene.Player.Data.WorldLevel, $"bad stage for event {eventId}");
            var result = await Request(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
            {
                BattleId = battle.BattleId, StageId = battle.StageId, EndStatus = BattleEndStatus.BattleEndWin,
                Stt = new BattleStatistics()
            }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
            Require(result.Retcode == 0 && Finished(sub), $"stage {battle.StageId} did not advance {sub}");
        }

        public async Task TravelRewind(bool chooseFirst = false)
        {
            Missions.Data.SetMainMissionStatus(1065002, MissionPhaseEnum.Finish);
            await Enter(1060101);
            Require((await Accept(2065000)).Retcode == 0 && HasActor(await Map(10601001), 163, 206500001),
                "missing travel contact");
            await Conversations(206500001, 206500002);
            await Enter(2060903);
            await Conversations(206500003, 206500004, 206500005);
            await Enter(2060905);
            await Conversations(206500006, 206500007, 206500008);
            await Enter(2060901);
            await Conversations(206500009, 206500010, 206500011, 206500012, 206500013, 206500014);
            await Talk(206500015, new MissionCustomValue { Index = 0, CustomValue = 1 });
            Require(Scene.FloorId == 10601001 && Doing(206500017) && !Doing(206500020),
                "the zero-index choice did not transfer back to the first ending");
            await Conversations(206500017, 206500018, 206500019);
            Require(Doing(206500030) && (await Rewind(206500015)).JKCOAIGJMMM == 0 && Doing(206500015),
                "the travel checkpoint could not be restored");
            if (Scene.FloorId != 20609001) await Enter(2060901);
            await Talk(206500015, new MissionCustomValue { BGDFHBAANLB = "EndingChoice", CustomValue = 2 });
            Require(Doing(206500020) && !Doing(206500017), "second ending not selected");
            await Conversations(206500020, 206500022);
            await Enter(2060902);
            await Conversations(206500023, 206500024, 206500025, 206500026);
            await Section(206500027);
            await Talk(206500028);
            var ending = chooseFirst ? 206500019u : 206500028u;
            var contact = chooseFirst ? 206500033 : 206500034;
            var skipped = chooseFirst ? 206500034 : 206500033;
            Require((await Settle(ending)).JKCOAIGJMMM == 0 && Doing(contact) && !Doing(skipped),
                "the travel conclusion did not select the proper contact");
            await Talk(contact);
            var record = Missions.BuildRewindInfo(2065000);
            Verify("the travel side quest remembers both endings across floor transfers and the message branch",
                Missions.GetMainMissionStatus(2065000) == MissionPhaseEnum.Finish && record?.GLKBOFGOKCD == ending &&
                record.LFPKHHMLEAL.Contains(206500019) && record.LFPKHHMLEAL.Contains(206500028) && !Finished(skipped));
            var town = await Map(10601001);
            var selected = chooseFirst ? 1u : 2u;
            Verify($"town dialogue after ending {ending} reflects the final choice, including earlier endings",
                town.MazeGroupList.Any(x => x.GroupId == 353) == chooseFirst &&
                town.MazeGroupList.Any(x => x.GroupId == 355) != chooseFirst &&
                town.ClientGroupMissionInfo.JLMGBADJBKN.Any(main => main.MainMissionId == 2065000 &&
                    main.CustomValueList.CustomValueList.Any(value => value.BGDFHBAANLB == "EndingChoice" &&
                        value.CustomValue == selected)));
        }

        private async Task StartFuYan(bool help)
        {
            await Enter(2060201);
            Require((await Accept(2065003)).Retcode == 0 && HasActor(await Map(20602001), 176, 206500302),
                "missing fleet contact");
            await Conversations(206500301, 206500302);
            await Talk(206500303, new MissionCustomValue { Index = 1, CustomValue = help ? 1u : 2u });
            Require(Doing(help ? 206500304 : 206500327) && !Doing(help ? 206500327 : 206500304),
                "the support choice did not select one branch");
        }

        public async Task ExclusiveChoice()
        {
            await StartFuYan(true);
            var stale = await Request(CmdIds.UpdateMainMissionCustomValueCsReq, new UpdateMainMissionCustomValueCsReq
            {
                MainMissionId = 2065003, BGDFHBAANLB = "IsHelpFuYan", Value = 2
            }, CmdIds.UpdateMainMissionCustomValueScRsp, UpdateMainMissionCustomValueScRsp.Parser);
            Verify("a later standalone variable update cannot reopen the opposite support route",
                stale.Retcode != 0 && !Doing(206500327) && Doing(206500304) &&
                Missions.GetMainMissionCustomValues(2065003).Single(v => v.Key == "IsHelpFuYan").CustomValue == 1);
        }

        public async Task FuYan(bool help)
        {
            await StartFuYan(help);
            if (help)
            {
                await Section(206500304);
                await Talk(206500305);
                await Section(206500306);
                await Talk(206500307);
                await Enter(1060101);
                await Talk(206500308);
                Require(Finished(206500323), "the town visit did not trigger the fleet counter");
                await Enter(2060201);
                await Conversations(206500309, 206500310, 206500311, 206500312, 206500313, 206500314, 206500316,
                    206500317, 206500318, 206500319, 206500320, 206500321, 206500322, 206500325, 206500326, 206500324);
            }
            else
            {
                await Section(206500327);
                await Conversations(206500328, 206500329, 206500330, 206500331);
                Require(Scene.FloorId == 40604002, "the first fleet transfer failed");
                Verify("the fleet branch keeps its actor on the separate story floor",
                    HasActor(await Map(40604002), 3, 206500332));
                await ResumeRaidOnLogin();
                Verify("reconnecting in a directly entered story floor keeps the current location",
                    Scene.Player.Data.FloorId == 40604002 && Scene.Player.Data.EntryId == 40604002);
                await Conversations(206500332, 206500333, 206500334, 206500335, 206500336, 206500337, 206500338);
                await Enter(40604003);
                await Conversations(206500339, 206500340);
                await Battle(206500341);
                await Conversations(206500342, 206500343, 206500344);
            }
            Verify($"the selected support route (help={help}) finishes without marking the other finale as played",
                Missions.GetMainMissionStatus(2065003) == MissionPhaseEnum.Finish &&
                Finished(help ? 206500324 : 206500344) && !Finished(help ? 206500344 : 206500324));
        }

        public async Task Mascot(uint ending = 206500443)
        {
            await Enter(1060101);
            Require((await Accept(2065004)).Retcode == 0 && HasActor(await Map(10601001), 183, 206500401),
                "missing mascot contact");
            await Talk(206500401);
            await Section(206500402);
            await Talk(206500403);
            await Enter(1000001);
            Verify("the mascot branch remains visible when it visits the train",
                HasActor(await Map(10000000), 428, 206500404));
            await Talk(206500404);
            await Enter(1000002);
            await Talk(206500405);
            await Enter(1000001);
            await Conversations(206500406, 206500407);
            await Enter(1000003);
            await Conversations(206500408, 206500409, 206500410);
            await Enter(1060101);
            await Conversations(206500411, 206500412, 206500414, 206500415, 206500416, 206500417, 206500418);
            await Talk(206500419, new MissionCustomValue { Index = 3, CustomValue = 1 });
            await Conversations(206500420, 206500421, 206500422);
            await Section(206500423);
            await Conversations(206500424, 206500425, 206500426);
            Require((await Rewind(206500419)).JKCOAIGJMMM == 0 && Doing(206500419),
                "first mascot checkpoint not restored");
            await Talk(206500419, new MissionCustomValue { Index = 3, CustomValue = 2 });
            await Conversations(206500428, 206500429, 206500430);
            Require(Doing(206500413) && Scene.GetFloorSavedValue("FSV_BopState") == 1,
                "mascot puzzle did not start");
            Require(Scene.Groups.Contains(44), "a saved-value change did not load the mascot puzzle immediately");
            await Press(Prop(44, 300001), 111120);
            Require(Finished(206500413) && Scene.GetGroupProperty(44, "SGP_SCFinish") == 1,
                "mascot puzzle did not finish through the puzzle interaction");
            await Talk(206500445);
            Require(Scene.GetFloorSavedValue("FSV_BopState") == 2, "mascot puzzle did not advance its saved value");
            await Talk(206500431);
            await Enter(2060905);
            await Conversations(206500432, 206500433, 206500434);
            await Battle(206500435);
            await Conversations(206500436, 206500437, 206500438);
            await Talk(206500439, new MissionCustomValue { Index = 4, CustomValue = 1 });
            await Talk(206500440);
            Require((await Rewind(206500439)).JKCOAIGJMMM == 0 && Doing(206500439),
                "second mascot checkpoint not restored");
            await Talk(206500439, new MissionCustomValue { Index = 4, CustomValue = 2 });
            await Conversations(206500442, 206500443);
            var (contact, group, firstChoice, secondChoice) = ending switch
            {
                206500426 => (206500427, 431u, 1u, 0u),
                206500440 => (206500441, 49u, 2u, 1u),
                _ => (206500444, 52u, 2u, 2u)
            };
            Require((await Settle(ending)).JKCOAIGJMMM == 0 && Doing(contact),
                $"the selected mascot ending {ending} did not enable its conclusion");
            if (contact == 206500427) await Enter(1000001);
            Require(HasActor(await Map((uint)Scene.FloorId), group, (uint)contact),
                $"the selected ending did not expose contact {contact}");
            var before = Owned(120007);
            await Talk(contact);
            var record = Missions.BuildRewindInfo(2065004);
            var choices = Missions.GetMainMissionCustomValues(2065004);
            Verify($"mascot ending {ending} retains all discovered endings and restores its own choices",
                Missions.GetMainMissionStatus(2065004) == MissionPhaseEnum.Finish &&
                record?.GLKBOFGOKCD == ending && record.LFPKHHMLEAL.Contains(206500426) &&
                record.LFPKHHMLEAL.Contains(206500440) && record.LFPKHHMLEAL.Contains(206500443) &&
                choices.Any(value => value.Key == "choice_2065004" && value.CustomValue == firstChoice) &&
                choices.Any(value => value.Key == "result_2065004" && value.CustomValue == secondChoice) &&
                new[] { 206500427, 206500441, 206500444 }.All(id => Finished(id) == (id == contact)) &&
                Owned(120007) == before + 260);
        }
    }
}
