using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;

internal static partial class World701BranchesRegression
{
    private sealed partial class Route
    {
        public async Task StartTownInteraction(bool fromGift)
        {
            if (fromGift)
            {
                Missions.Data.SetMainMissionStatus(1065009, MissionPhaseEnum.Finish);
                await During(async () => { await Missions.AcceptMainMissionByCondition(); });
                await Enter(1060101);
                await Conversations(434060201, 434060202, 434060203, 434060204);
                await Enter(2060101);
                await Talk(434060205);
                await Enter(1060101);
                var gift = new FinishCosumeItemMissionCsReq
                {
                    SubMissionId = 434060001,
                    ItemList = new ItemList { ItemList_ = { new Item { ItemId = 408208, Num = 1 } } }
                };
                var unavailable = await Request(CmdIds.FinishCosumeItemMissionCsReq, gift,
                    CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);
                Verify("an unaffordable first gift cannot start or finish an interaction",
                    unavailable.Retcode != 0 && Missions.GetMainMissionStatus(4340600) == MissionPhaseEnum.None);
                var purchase = await Request(CmdIds.BuyGoodsCsReq,
                    new BuyGoodsCsReq { ShopId = 333, GoodsId = 333001, ItemId = 408208, GoodsNum = 1 },
                    CmdIds.BuyGoodsScRsp, BuyGoodsScRsp.Parser);
                Require(purchase.Retcode == 0 && Owned(408208) == 1, "the NPC gift was not available in the shop");
                var given = await Request(CmdIds.FinishCosumeItemMissionCsReq, gift,
                    CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);
                Verify("giving a menu item can start the hidden town quest without a separate acceptance request",
                    given.Retcode == 0 && Finished(434060001) && Owned(408208) == 0 && Doing(434060017));
            }
            else
            {
                var choice = new FinishTalkMissionCsReq { TalkStr = "Mission_434060016", SubMissionId = 434060016 };
                await Enter(2060201);
                await Request(CmdIds.FinishTalkMissionCsReq, choice, CmdIds.FinishTalkMissionScRsp,
                    FinishTalkMissionScRsp.Parser);
                Verify("a town dialogue reported from the fleet cannot start the hidden quest",
                    Missions.GetMainMissionStatus(4340600) == MissionPhaseEnum.None);
                await Enter(1060101);
                Verify("the natural flower contact exists without pre-acceptance",
                    (await Map(10601001)).MazeGroupList.Any(x => x.GroupId == 336) &&
                    Missions.GetMainMissionStatus(4340600) == MissionPhaseEnum.None);
                await Request(CmdIds.FinishTalkMissionCsReq, choice, CmdIds.FinishTalkMissionScRsp,
                    FinishTalkMissionScRsp.Parser);
                Verify("the first flower menu opens the hidden objective and updates the remote train",
                    Finished(434060016) && Doing(434060015) &&
                    (await Map(10000004)).FloorSavedValueMap.GetValueOrDefault("FSV_FlowerTrain") == 1);
            }
        }

        public async Task Exploration()
        {
            // The main route is covered independently. Replay its actual translation action on the
            // town floor to check how these exploration objectives react to a changed saved value.
            Missions.Data.SetMainMissionStatus(1065000, MissionPhaseEnum.Finish);
            await During(async () => { await Missions.AcceptMainMissionByCondition(); });
            Require(Doing(434060105) && Doing(434060402) && !Doing(434060201), "opening exploration gates");
            Verify("a direct mission request cannot open chapter exploration before the last main",
                (await Accept(4340603)).Retcode != 0 && !Doing(434060301));
            var train = await Map(10000004);
            Verify("the train investigation waits for the last chapter mission",
                !train.MazeGroupList.Any(group => group.GroupId is 71 or 72 or 73));
            await Enter(1060101);
            await During(async () =>
            {
                await Missions.HandleFinishAction(GameData.MainMissionData[1065002].MissionInfo, 106500243, 1065002);
                await Missions.HandleFinishType(MissionFinishTypeEnum.FloorSavedValue);
            });
            Require(Finished(434060105) && Doing(434060106) && Scene.GetFloorSavedValue("FSV_Translate") == 1,
                "the translation action did not open the town reading");
            var town = await Map(10601001);
            Verify("the translation unlocks the reading and the mural objectives",
                HasActor(town, 397, 434060106) && HasActor(town, 427, 434060108));
            await Talk(434060106);

            var books = new[] { 192269, 192270, 192271, 192272, 192273, 192267 };
            var original = books.Select(Owned).ToArray();
            for (var i = 0; i < books.Length; i++)
            {
                await Talk(434060108 + i);
                Require(Owned(books[i]) == original[i] + 1, $"missing mural book {books[i]}");
            }
            Require(Finished(434060115), "the mural counter did not finish");
            await Conversations(434060107, 434060114);

            Missions.Data.SetMainMissionStatus(1065009, MissionPhaseEnum.Finish);
            await During(async () =>
            {
                await Missions.AcceptMainMissionByCondition();
                await Missions.HandleFinishType(MissionFinishTypeEnum.FinishMission);
            });
            Require(Finished(434060402) && Doing(434060201) && Doing(434060301) && Doing(434060501),
                "the final chapter did not enable exploration");
            await Enter(1000004);
            train = await Map(10000004);
            Verify("the train snapshot includes the completed main gate and each investigation prop",
                train.ClientGroupMissionInfo.FinishedMainMissionIdList.Contains(1065009) &&
                HasActor(train, 71, 434060101) && HasActor(train, 72, 434060103) && HasActor(train, 73, 434060102));
            await Conversations(434060101, 434060103, 434060102);
            Verify("the train and mural objectives settle together without granting duplicate books",
                Missions.GetMainMissionStatus(4340601) == MissionPhaseEnum.Finish &&
                books.Select(Owned).SequenceEqual(original.Select(value => value + 1)));

            await Enter(1060101);
            town = await Map(10601001);
            Verify("the conversation outcomes are available at the town NPC",
                HasActor(town, 156, 434060501) && HasActor(town, 156, 434060504));
            await Talk(434060502);
            Verify("the chosen conversation records just the selected outcome",
                Missions.GetMainMissionStatus(4340605) == MissionPhaseEnum.Finish &&
                !Finished(434060501) && !Finished(434060503) && !Finished(434060504));

            var currency = Owned(120007);
            Verify("the town introductory button is visible after the chapter", HasActor(town, 343, 434060201));
            await Talk(434060201);
            town = await Map(10601001);
            Verify("the town inspection groups receive their own live objectives",
                HasActor(town, 343, 434060202) && HasActor(town, 344, 434060203) && HasActor(town, 345, 434060204));
            await Conversations(434060202, 434060203, 434060204);
            var outpost = await Map(20601001);
            Verify("the outpost button sees the completed town introduction",
                HasActor(outpost, 161, 434060205) && outpost.ClientGroupMissionInfo.SubMissionStatusList.Any(row =>
                    row.Id == 434060201 && row.Status == MissionStatus.MissionFinish));
            await Enter(2060101);
            await Talk(434060205);
            Verify("the inspection counter closes and pays the configured world currency",
                Missions.GetMainMissionStatus(4340602) == MissionPhaseEnum.Finish && Owned(120007) == currency + 240);

            foreach (var (entry, group, sub) in new (uint, uint, int)[]
                     {
                         (1060101, 386, 434060301), (2060201, 273, 434060302), (2060101, 162, 434060303),
                         (2060101, 163, 434060304), (2060903, 26, 434060305), (2060901, 51, 434060306),
                         (2060905, 63, 434060307)
                     })
            {
                if (Scene.EntryId != entry) await Enter(entry);
                Verify($"exploration prop {group} sees objective {sub} on its own map",
                    HasActor(await Map((uint)Scene.FloorId), group, (uint)sub));
                await Talk(sub);
            }
            Verify("the last point of interest closes the exploration counter",
                Missions.GetMainMissionStatus(4340603) == MissionPhaseEnum.Finish);
            Require(Finished(434060403) && Finished(434060405) && Doing(434060404),
                "the visit counter credited the wrong destinations");
            await Enter(2060902);
            Require(Finished(434060404) && Doing(434060406), "the remaining visit was ignored");
            await Talk(434060406);
            Verify("the chapter travel counter closes after the last visit and dialogue",
                Missions.GetMainMissionStatus(4340604) == MissionPhaseEnum.Finish);
            await TownGifts();
        }

        private async Task TownGifts()
        {
            Missions.Data.SetMainMissionStatus(1065002, MissionPhaseEnum.Finish);
            await Enter(1060101);
            Require((await Accept(4340600)).Retcode == 0 && Doing(434060001) && Doing(434060017),
                "the hidden town interactions did not start");
            var town = await Map(10601001);
            Verify("gift menus receive their current mission and flower outcomes",
                HasActor(town, 274, 434060001) && HasActor(town, 278, 434060017) &&
                HasActor(town, 336, 434060015) && HasActor(town, 336, 434060016));

            var train = await Map(10000004);
            Verify("neither flower appears before the town conversation",
                !train.MazeGroupList.Any(x => x.GroupId is 69 or 81));
            await Enter(1000004);
            train = await Map(10000004);
            Verify("the loaded train does not replace missing flower values with activity defaults",
                train.FloorSavedValueMap.GetValueOrDefault("FSV_FlowerTrain") == 0 &&
                train.FloorSavedValueMap.GetValueOrDefault("FSV_FlowerHunters") == 0);
            await Enter(1060101);
            await Talk(434060016);
            train = await Map(10000004);
            Verify("the train displays only the first chosen flower while the player remains in town",
                train.FloorSavedValueMap.GetValueOrDefault("FSV_FlowerTrain") == 1 &&
                train.MazeGroupList.Any(x => x.GroupId == 81) && !train.MazeGroupList.Any(x => x.GroupId == 69));
            await Talk(434060015);
            train = await Map(10000004);
            Verify("both flower displays remain in the remote train snapshot after both conversations",
                train.FloorSavedValueMap.GetValueOrDefault("FSV_FlowerHunters") == 1 &&
                train.MazeGroupList.Any(x => x.GroupId == 69) && train.MazeGroupList.Any(x => x.GroupId == 81));
            await Conversations(434060009, 434060014, 434060007);
            Require(Finished(434060005), "the free dialogue branch did not settle");
            var blocked = await Request(CmdIds.FinishCosumeItemMissionCsReq, new FinishCosumeItemMissionCsReq
            {
                SubMissionId = 434060006, ItemList = new ItemList()
            }, CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);
            Verify("choosing the free response closes its paid alternative",
                blocked.Retcode == (uint)Retcode.RetMissionNotDoing && !Finished(434060006));

            async Task ReportGiftResult(int id) =>
                await Request(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
                {
                    TalkStr = $"Mission_{id}", SubMissionId = (uint)id
                }, CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
            await ReportGiftResult(434060002);
            Verify("a gift result cannot bypass giving an item", !Finished(434060002) && !Finished(434060004));

            // Pay with the normal chapter currency rewards above and purchase the gift from a real shop.
            async Task Give(uint shop, uint goods, uint item, uint sub)
            {
                var before = Owned((int)item);
                var bought = await Request(CmdIds.BuyGoodsCsReq,
                    new BuyGoodsCsReq { ShopId = shop, GoodsId = goods, ItemId = item, GoodsNum = 1 },
                    CmdIds.BuyGoodsScRsp, BuyGoodsScRsp.Parser);
                Require(bought.Retcode == 0 && Owned((int)item) == before + 1,
                    $"could not buy gift {item}, retcode {bought.Retcode}");
                var submit = new FinishCosumeItemMissionCsReq
                {
                    SubMissionId = sub, ItemList = new ItemList { ItemList_ = { new Item { ItemId = item, Num = 1 } } }
                };
                var sent = await Request(CmdIds.FinishCosumeItemMissionCsReq, submit,
                    CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);
                var duplicate = await Request(CmdIds.FinishCosumeItemMissionCsReq, submit,
                    CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);
                Require(sent.Retcode == 0 && duplicate.Retcode != 0 && Owned((int)item) == before &&
                        Finished((int)sub), $"gift delivery {sub} did not charge exactly one item");
            }

            await Give(374, 374002, 408453, 434060017);
            await ReportGiftResult(434060002);
            Require(Finished(434060004), "the first NPC did not acknowledge delivery");
            await ReportGiftResult(434060003);
            Verify("a duplicate outcome cannot replay the other gift response", !Finished(434060003));
            await Give(333, 333001, 408208, 434060001);
            Verify("both delivered gifts close the town quest while preserving the chosen answers",
                Missions.GetMainMissionStatus(4340600) == MissionPhaseEnum.Finish &&
                !Finished(434060003) && !Finished(434060006) && Finished(434060002) && Finished(434060007));
        }
    }
}
