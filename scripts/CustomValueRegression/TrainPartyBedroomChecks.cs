using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Quests;
using March7thHoney.Database.TrainParty;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Quest;
using March7thHoney.GameServer.Game.Raid;
using March7thHoney.GameServer.Game.TrainParty;
using March7thHoney.Proto;
using ConfigMissionInfo = March7thHoney.Data.Config.MissionInfo;

// Resource-free bedroom mission regression: synthetic TrainParty tables and the real 8027113/802711302 gate.
static class TrainPartyBedroomChecks
{
    private const int BedroomMain = 8027113;
    private const int BedroomArea = 12;
    private const int BathroomArea = 11;
    private const int BuildStepSub = 802711108;
    private const int BedroomAreaSub = 802711302;
    private const int FinishTalkSub = 802711303;
    private const int PlacePropSub = 802711114;
    private const int FirstBedroomStep = 201010;
    private const int SecondBedroomStep = 201011;
    private const int FirstBathroomStep = 101010;
    private const int PropId = 292001;
    private const int SlotId = BedroomArea * 100000 + 101;

    public static async Task Run(Action<string, bool> check)
    {
        var savedAreas = new Dictionary<int, TrainPartyAreaConfigExcel>(GameData.TrainPartyAreaConfigData);
        var savedGoals = new Dictionary<int, TrainPartyAreaGoalConfigExcel>(GameData.TrainPartyAreaGoalConfigData);
        var savedSteps = new Dictionary<int, TrainPartyStepConfigExcel>(GameData.TrainPartyStepConfigData);
        var savedDynamic = new Dictionary<int, TrainPartyDynamicConfigExcel>(GameData.TrainPartyDynamicConfigData);
        var savedSubs = new Dictionary<int, SubMissionData>(GameData.SubMissionInfoData);
        var savedMain8027113 = GameData.MainMissionData.GetValueOrDefault(BedroomMain);
        var savedMain8027111 = GameData.MainMissionData.GetValueOrDefault(8027111);
        try
        {
            PopulateTables();

            check("TrainParty finish types are source-generated",
                new[]
                {
                    MissionFinishTypeEnum.TrainPartyBuildStepFinish,
                    MissionFinishTypeEnum.TrainPartyBuildAreaFinish,
                    MissionFinishTypeEnum.TrainPartyPlaceDynamicProp
                }.All(MissionManager.FinishTypeHandlers.ContainsKey));

            var (player, train, missions) = NewPlayer(71011, missionsEnabled: true);
            missions.Data.SetMainMissionStatus(BedroomMain, MissionPhaseEnum.Accept);
            missions.Data.SetMainMissionStatus(8027111, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(BedroomAreaSub, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(BuildStepSub, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(PlacePropSub, MissionPhaseEnum.Accept);
            train.EnsureDefaults();
            train.Data.Fund = 100;

            var info = train.ToPartyInfo();
            check("missions enabled keeps the bedroom area locked to its first step instead of auto-completing",
                train.Data.AreaDataVersion == TrainPartyManager.CurrentAreaDataVersion &&
                train.Data.Areas.Keys.Order().SequenceEqual([BedroomArea]) &&
                train.Data.Areas[BedroomArea].StepList.Count == 0 &&
                !train.IsAreaFinished(BedroomArea) &&
                info.AreaList.Count == 1 &&
                info.AreaList[0].AreaId == BedroomArea &&
                info.AreaList[0].Progress == 0 &&
                info.AreaList[0].AreaStepInfo?.BKKLGCLOBCD.Any(state =>
                    state.DNLIGEOFPEL == FirstBedroomStep && (uint)state.Status == 1) == true);

            // Mirrors HandlerTrainPartyBuildStartStepCsReq: build steps, then trigger the build finish types.
            var allStepsBuilt = true;
            foreach (var stepId in new[] { FirstBedroomStep, SecondBedroomStep })
            {
                var built = train.BuildStartStep(new TrainPartyBuildStartStepCsReq
                    { AreaId = BedroomArea, DNLIGEOFPEL = (uint)stepId });
                allStepsBuilt &= built.Rsp.Retcode == 0 && built.Notify != null;
                if (built.Rsp.Retcode == 0) await train.UpdateBuildMissions();
            }

            check("building the area's steps finishes its TrainPartyBuildAreaFinish sub and opens dependent areas",
                allStepsBuilt && train.IsAreaFinished(BedroomArea) && train.Data.Areas.ContainsKey(BathroomArea) &&
                missions.Data.GetSubMissionStatus(BedroomAreaSub) == MissionPhaseEnum.Finish &&
                missions.Data.GetSubMissionStatus(FinishTalkSub) == MissionPhaseEnum.None);
            check("building a step finishes TrainPartyBuildStepFinish while an unplaced prop stays open",
                missions.Data.GetSubMissionStatus(BuildStepSub) == MissionPhaseEnum.Finish &&
                missions.Data.GetSubMissionStatus(PlacePropSub) == MissionPhaseEnum.Accept);

            var placed = train.BuildDiy(new TrainPartyBuildDiyCsReq
                { AreaId = BedroomArea, DiceSlotId = SlotId, DiyDynamicId = PropId });
            await train.UpdateBuildMissions();
            check("placing a prop finishes TrainPartyPlaceDynamicProp",
                placed.Retcode == 0 && missions.Data.GetSubMissionStatus(PlacePropSub) == MissionPhaseEnum.Finish);

            var (sandbox, sandboxTrain, _) = NewPlayer(71012, missionsEnabled: false);
            sandboxTrain.EnsureDefaults();
            check("missions disabled keeps the old all-built party car",
                sandboxTrain.Data.Areas.Keys.Order().SequenceEqual([BathroomArea, BedroomArea]) &&
                sandboxTrain.IsAreaFinished(BedroomArea) && sandboxTrain.IsAreaFinished(BathroomArea));

            var (finished, finishedTrain, finishedMissions) = NewPlayer(71013, missionsEnabled: true);
            finishedMissions.Data.SetMainMissionStatus(BedroomMain, MissionPhaseEnum.Finish);
            finishedTrain.EnsureDefaults();
            check("a save whose bedroom mission is finished keeps the old all-built party car",
                finishedTrain.Data.Areas.Keys.Order().SequenceEqual([BathroomArea, BedroomArea]) &&
                finishedTrain.IsAreaFinished(BedroomArea) && finishedTrain.IsAreaFinished(BathroomArea));

            var (legacy, legacyTrain, _) = NewPlayer(71014, missionsEnabled: true);
            legacyTrain.Data.AreaDataVersion = 0;
            legacyTrain.Data.Areas[BedroomArea] = new TrainAreaInfo
            {
                AreaId = BedroomArea,
                StepList = [FirstBedroomStep]
            };
            legacyTrain.EnsureDefaults();
            check("legacy saves still convert captured step lists without auto-completing the quest",
                legacyTrain.Data.AreaDataVersion == TrainPartyManager.CurrentAreaDataVersion &&
                legacyTrain.Data.Areas[BedroomArea].StepList.SequenceEqual([FirstBedroomStep]) &&
                !legacyTrain.IsAreaFinished(BedroomArea));
        }
        finally
        {
            GameData.TrainPartyAreaConfigData.Clear();
            foreach (var (id, row) in savedAreas) GameData.TrainPartyAreaConfigData[id] = row;
            GameData.TrainPartyAreaGoalConfigData.Clear();
            foreach (var (id, row) in savedGoals) GameData.TrainPartyAreaGoalConfigData[id] = row;
            GameData.TrainPartyStepConfigData.Clear();
            foreach (var (id, row) in savedSteps) GameData.TrainPartyStepConfigData[id] = row;
            GameData.TrainPartyDynamicConfigData.Clear();
            foreach (var (id, row) in savedDynamic) GameData.TrainPartyDynamicConfigData[id] = row;
            GameData.SubMissionInfoData.Clear();
            foreach (var (id, row) in savedSubs) GameData.SubMissionInfoData[id] = row;
            if (savedMain8027113 != null) GameData.MainMissionData[BedroomMain] = savedMain8027113; else GameData.MainMissionData.Remove(BedroomMain);
            if (savedMain8027111 != null) GameData.MainMissionData[8027111] = savedMain8027111; else GameData.MainMissionData.Remove(8027111);
        }
    }

    private static (PlayerInstance Player, TrainPartyManager Train, MissionManager Missions) NewPlayer(
        int uid, bool missionsEnabled)
    {
        var player = new PlayerInstance(uid) { Uid = uid };
        var missions = new MissionManager(player);
        missions.Data.EnableMissionOverride = missionsEnabled;
        var quest = new QuestManager(player);
        var inventory = new InventoryManager(player);
        var raid = new RaidManager(player);
        var train = new TrainPartyManager(player);
        Set(player, nameof(PlayerInstance.MissionManager), missions);
        Set(player, nameof(PlayerInstance.QuestManager), quest);
        Set(player, nameof(PlayerInstance.InventoryManager), inventory);
        Set(player, nameof(PlayerInstance.RaidManager), raid);
        Set(player, nameof(PlayerInstance.TrainPartyManager), train);
        return (player, train, missions);
    }

    private static void Set(PlayerInstance player, string name, object value)
    {
        if (typeof(PlayerInstance).GetProperty(name) is not { } property)
            throw new InvalidOperationException($"PlayerInstance.{name} is missing");
        property.SetValue(player, value);
    }

    private static void PopulateTables()
    {
        GameData.TrainPartyAreaConfigData.Clear();
        GameData.TrainPartyAreaConfigData[BedroomArea] = new TrainPartyAreaConfigExcel
            { ID = BedroomArea, RequireAreaID = 0, FirstStep = FirstBedroomStep };
        GameData.TrainPartyAreaConfigData[BathroomArea] = new TrainPartyAreaConfigExcel
            { ID = BathroomArea, RequireAreaID = BedroomArea, FirstStep = FirstBathroomStep };

        GameData.TrainPartyAreaGoalConfigData.Clear();
        GameData.TrainPartyAreaGoalConfigData[1201] = new TrainPartyAreaGoalConfigExcel
            { ID = 1201, AreaID = BedroomArea, StepGroupList = [120] };
        GameData.TrainPartyAreaGoalConfigData[1101] = new TrainPartyAreaGoalConfigExcel
            { ID = 1101, AreaID = BathroomArea, StepGroupList = [110] };

        GameData.TrainPartyStepConfigData.Clear();
        GameData.TrainPartyStepConfigData[FirstBedroomStep] = new TrainPartyStepConfigExcel
            { ID = FirstBedroomStep, GroupID = 120, SortID = 1, CoinCost = 10 };
        GameData.TrainPartyStepConfigData[SecondBedroomStep] = new TrainPartyStepConfigExcel
            { ID = SecondBedroomStep, GroupID = 120, SortID = 2, CoinCost = 10 };
        GameData.TrainPartyStepConfigData[FirstBathroomStep] = new TrainPartyStepConfigExcel
            { ID = FirstBathroomStep, GroupID = 110, SortID = 1, CoinCost = 10 };

        GameData.TrainPartyDynamicConfigData.Clear();
        GameData.TrainPartyDynamicConfigData[PropId] = new TrainPartyDynamicConfigExcel { ID = PropId };

        GameData.SubMissionInfoData.Clear();
        var bedroomInfo = new ConfigMissionInfo
        {
            MainMissionID = BedroomMain,
            StartSubMissionList = [BedroomAreaSub],
            FinishSubMissionList = [FinishTalkSub],
            SubMissionList =
            [
                new SubMissionInfo
                {
                    ID = BedroomAreaSub, MainMissionID = BedroomMain, TakeType = SubMissionTakeTypeEnum.Auto,
                    FinishType = MissionFinishTypeEnum.TrainPartyBuildAreaFinish, ParamInt1 = BedroomArea
                },
                new SubMissionInfo { ID = FinishTalkSub, MainMissionID = BedroomMain }
            ]
        };
        GameData.SubMissionInfoData[BedroomAreaSub] = new SubMissionData(BedroomAreaSub)
        {
            MainMissionId = BedroomMain, MainMissionInfo = bedroomInfo,
            SubMissionInfo = bedroomInfo.SubMissionList[0]
        };
        GameData.SubMissionInfoData[FinishTalkSub] = new SubMissionData(FinishTalkSub)
        {
            MainMissionId = BedroomMain, MainMissionInfo = bedroomInfo,
            SubMissionInfo = bedroomInfo.SubMissionList[1]
        };

        // FinishSubMissionCore requires the main mission excel row and its MissionInfo.
        var bedroomMain = new MainMissionExcel { MainMissionID = BedroomMain };
        bedroomMain.SetMissionInfo(bedroomInfo);
        bedroomMain.SubMissionIds = [BedroomAreaSub, FinishTalkSub];
        GameData.MainMissionData[BedroomMain] = bedroomMain;

        var partyInfo = new ConfigMissionInfo
        {
            MainMissionID = 8027111,
            FinishSubMissionList = [BuildStepSub, PlacePropSub]
        };
        AddSub(partyInfo, BuildStepSub, 8027111, MissionFinishTypeEnum.TrainPartyBuildStepFinish, FirstBedroomStep);
        AddSub(partyInfo, PlacePropSub, 8027111, MissionFinishTypeEnum.TrainPartyPlaceDynamicProp, PropId);
        var partyMain = new MainMissionExcel { MainMissionID = 8027111 };
        partyMain.SetMissionInfo(partyInfo);
        partyMain.SubMissionIds = [BuildStepSub, PlacePropSub];
        GameData.MainMissionData[8027111] = partyMain;
    }

    private static void AddSub(ConfigMissionInfo info, int id, int mainId, MissionFinishTypeEnum type, int param)
    {
        var sub = new SubMissionInfo
            { ID = id, MainMissionID = mainId, FinishType = type, ParamInt1 = param };
        info.SubMissionList.Add(sub);
        GameData.SubMissionInfoData[id] = new SubMissionData(id)
            { MainMissionId = mainId, MainMissionInfo = info, SubMissionInfo = sub };
    }
}
