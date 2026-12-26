using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.TreasureDungeon;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class TreasureDungeonRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var schedule = GameData.ActivityConfig;
        var oldDungeon = GameData.TreasureDungeonConfig;
        var previousQuests = ConfigManager.Config.ServerOption.EnableQuest;
        var player = new PlayerInstance(60880);
        var reachedEnd = false;
        try
        {
            ConfigManager.Config.ServerOption.EnableQuest = true;
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
            File.Copy(Path.Combine(repository, "Config/Custom/TreasureDungeon.json"),
                Path.Combine(scratch, "Custom/TreasureDungeon.json"), overwrite: true);
            var config = ResourceManager.LoadCustomFile<TreasureDungeonConfig>("Underground Treasure Hunt", "TreasureDungeon")
                         ?? throw new InvalidDataException("Missing treasure maps");
            GameData.TreasureDungeonConfig = config;
            await player.InitializeAsync();
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions");
            missions.Data.EnableMissionOverride = true;
            player.Data.Level = 21;
            List<(ushort Id, byte[] Body)> frames = [];
            async Task<T> Send<T>(int command, IMessage request, int response, MessageParser<T> parser)
                where T : IMessage<T>
            {
                var handler = HandlerManager.GetHandler(command) ?? throw new InvalidOperationException($"Missing {command}");
                frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
                return parser.ParseFrom(frames.Single(frame => frame.Id == response).Body);
            }

            Task<GetTreasureDungeonActivityDataScRsp> Info() => Send(CmdIds.GetTreasureDungeonActivityDataCsReq,
                new GetTreasureDungeonActivityDataCsReq(), CmdIds.GetTreasureDungeonActivityDataScRsp,
                GetTreasureDungeonActivityDataScRsp.Parser);
            Task<FinishTalkMissionScRsp> Talk(uint id) => Send(CmdIds.FinishTalkMissionCsReq,
                new FinishTalkMissionCsReq { SubMissionId = id, TalkStr = $"Mission_{id}" },
                CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
            Task<GetSceneMapInfoScRsp> Map() => Send(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 20121001 } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser);
            bool Running(int id) => missions.GetSubMissionStatus(id) == MissionPhaseEnum.Accept;
            Task<EnterTreasureDungeonScRsp> Enter(uint id, params uint[] roster)
            {
                var req = new EnterTreasureDungeonCsReq { EICEKDBENKM = id };
                req.AvatarList.AddRange(roster.Select(member => new IOKGDDDHHPD
                    { AvatarId = member, AvatarType = AvatarType.AvatarTrialType }));
                return Send(CmdIds.EnterTreasureDungeonCsReq, req, CmdIds.EnterTreasureDungeonScRsp,
                    EnterTreasureDungeonScRsp.Parser);
            }
            Task<QuitTreasureDungeonScRsp> Quit(uint id, bool giveUp) => Send(CmdIds.QuitTreasureDungeonCsReq,
                new QuitTreasureDungeonCsReq { EICEKDBENKM = id, KEAAGAIAHLA = giveUp },
                CmdIds.QuitTreasureDungeonScRsp, QuitTreasureDungeonScRsp.Parser);
            Task<OpenTreasureDungeonGridScRsp> Flip(uint id, uint grid) => Send(CmdIds.OpenTreasureDungeonGridCsReq,
                new OpenTreasureDungeonGridCsReq { EICEKDBENKM = id, GDNEHLEOMOM = grid },
                CmdIds.OpenTreasureDungeonGridScRsp, OpenTreasureDungeonGridScRsp.Parser);
            Task<InteractTreasureDungeonGridScRsp> Interact(uint id, uint grid) =>
                Send(CmdIds.InteractTreasureDungeonGridCsReq,
                    new InteractTreasureDungeonGridCsReq { EICEKDBENKM = id, GDNEHLEOMOM = grid },
                    CmdIds.InteractTreasureDungeonGridScRsp, InteractTreasureDungeonGridScRsp.Parser);
            Task<UseTreasureDungeonItemScRsp> Bomb(uint id, uint grid) => Send(CmdIds.UseTreasureDungeonItemCsReq,
                new UseTreasureDungeonItemCsReq { EICEKDBENKM = id, GDNEHLEOMOM = grid, ItemId = 6 },
                CmdIds.UseTreasureDungeonItemScRsp, UseTreasureDungeonItemScRsp.Parser);
            Task<FightTreasureDungeonMonsterScRsp> Fight(uint id, uint grid) =>
                Send(CmdIds.FightTreasureDungeonMonsterCsReq,
                    new FightTreasureDungeonMonsterCsReq { EICEKDBENKM = id, GDNEHLEOMOM = grid },
                    CmdIds.FightTreasureDungeonMonsterScRsp, FightTreasureDungeonMonsterScRsp.Parser);
            Task<PVEBattleResultScRsp> Settle(SceneBattleInfo battle, uint? overrideId = null) =>
                Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                {
                    BattleId = overrideId ?? battle.BattleId, StageId = battle.StageId,
                    EndStatus = BattleEndStatus.BattleEndWin,
                    Stt = new BattleStatistics
                    {
                        RoundCnt = 1,
                        BattleAvatarList =
                        {
                            battle.BattleAvatarList.Select(member => new AvatarBattleInfo
                            {
                                Id = member.Id, AvatarType = member.AvatarType,
                                AvatarStatus = new AvatarProperty { MaxHp = 100, LeftHp = 92, MaxSp = 100, LeftSp = 60 }
                            })
                        }
                    }
                }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
            Task<TakeQuestRewardScRsp> Claim(uint id) => Send(CmdIds.TakeQuestRewardCsReq,
                new EMHALMBFHKG { ODJIJFJCHHB = { id } }, CmdIds.TakeQuestRewardScRsp, TakeQuestRewardScRsp.Parser);
            TreasureDungeonFinishScNotify? Finish() => frames.Where(f => f.Id == CmdIds.TreasureDungeonFinishScNotify)
                .Select(f => TreasureDungeonFinishScNotify.Parser.ParseFrom(f.Body)).SingleOrDefault();
            PPONNIHFJAP? Refresh() => frames.Where(f => f.Id == CmdIds.TreasureDungeonDataScNotify)
                .Select(f => TreasureDungeonDataScNotify.Parser.ParseFrom(f.Body).IMHNGDFGJJA).SingleOrDefault();

            var initial = await Info();
            check("Underground Treasure Hunt lists all surface and deep runs before the tutorial",
                initial.NFEJLHOCFMC.Count == 10 &&
                initial.NFEJLHOCFMC.All(row => !row.HasPassed && !row.IsEntered && row.NKMNCCFFBAB == 0));
            int[] commands =
            [
                CmdIds.EnterTreasureDungeonCsReq, CmdIds.OpenTreasureDungeonGridCsReq, CmdIds.InteractTreasureDungeonGridCsReq,
                CmdIds.UseTreasureDungeonItemCsReq, CmdIds.FightTreasureDungeonMonsterCsReq, CmdIds.QuitTreasureDungeonCsReq
            ];
            var registered = commands.All(command => HandlerManager.GetHandler(command) != null);
            check("Underground Treasure Hunt has exploration, interaction, battle and exit handlers", registered);
            check("the permanent resident module schedules the mining town guide and subsequent ruins",
                Enumerable.Range(8012101, 7).All(missions.IsMainMissionScheduled));
            await capture(async () =>
            {
                missions.Data.SetMainMissionStatus(1010501, MissionPhaseEnum.Finish);
                missions.Data.SetMainMissionStatus(1011503, MissionPhaseEnum.Finish);
                await player.TryEnterScene(1010201, 0, false);
                await missions.AcceptMainMission(8012101);
                await missions.AcceptMainMission(8012106);
                await missions.AcceptMainMission(8012107);
            });
            check("Aksay cannot appear before the conversation with Balaway",
                Running(801210101) && !(await Map()).SceneMapInfo.Single().MazeGroupList.Any(row => row.GroupId == 118));
            if (registered)
                check("the treasure board stays locked before Aksay even when trial IDs are valid",
                    (await Enter(10, config.Dungeons[10].Trials)).Retcode != 0);
            missions.Data.EnableMissionOverride = false;
            var free = (await Map()).SceneMapInfo.Single();
            check("the permanent mine marker remains visible without the story system",
                free.MazeGroupList.Any(row => row.GroupId == 118) && free.ClientGroupMissionInfo.SubMissionStatusList
                    .Any(step => step.Id == 801210601 && step.Status == MissionStatus.MissionDoing));
            player.Data.Level = 20;
            check("the permanent mine still respects its level gate without story missions",
                !(await Map()).SceneMapInfo.Single().MazeGroupList.Any(row => row.GroupId == 118) &&
                (await Enter(10, config.Dungeons[10].Trials)).Retcode != 0);
            player.Data.Level = 21;
            missions.Data.EnableMissionOverride = true;
            await Talk(801210101);
            var mine = (await Map()).SceneMapInfo.Single();
            check("the Great Mine exposes Aksay and the activity objective as soon as Balaway finishes",
                Running(801210102) && Running(801210601) && mine.MazeGroupList.Any(row => row.GroupId == 118) &&
                mine.ClientGroupMissionInfo.SubMissionStatusList.Any(step =>
                    step.Id == 801210601 && step.Status == MissionStatus.MissionDoing));
            await Send(CmdIds.EnterSceneCsReq, new EnterSceneCsReq { EntryId = 2012101 },
                CmdIds.EnterSceneScRsp, EnterSceneScRsp.Parser);
            await Talk(801210102);
            check("the conversation with Aksay starts the first surface challenge",
                Running(801210103) && player.SceneInstance?.FloorId == 20121001);
            if (!registered) return;
            check("a locked ruin, unsupported trial and duplicate party cannot create a treasure run",
                (await Enter(11, config.Dungeons[11].Trials)).Retcode != 0 &&
                (await Enter(10, 3021006)).Retcode != 0 && (await Enter(10, 3021005, 3021005)).Retcode != 0 &&
                !(await Info()).NFEJLHOCFMC.Any(row => row.IsEntered));
            var entrance = await Enter(10, config.Dungeons[10].Trials);
            var board = entrance.IMHNGDFGJJA;
            check($"the first playable surface map contains a party and twenty-five tiles (reply {entrance.Retcode})",
                board is { EICEKDBENKM: 10, MIAFMBHCMOG: 1, MapId: 1001, DIPLENNGJII: 25, IEDKELDFHLP.Count: 25,
                    PBNEHHOBBFC.Count: 2, FDOILGLIFIB.Count: 2 } && board.IEDKELDFHLP[3].OHCCEFIALGL == 300);
            if (board == null) return;
            check("a hidden monster cannot be challenged and a remote or out-of-range tile cannot be opened",
                (await Fight(10, 3)).Retcode != 0 && (await Flip(11, 3)).Retcode != 0 &&
                (await Flip(10, 25)).Retcode != 0 && (await Interact(10, 20)).Retcode != 0);
            var opened = (await Flip(10, 3)).IMHNGDFGJJA;
            check("turning the monster costs one stamina and locks the neighboring key without a repeat charge",
                opened is { DIPLENNGJII: 24 } && opened.IEDKELDFHLP[3].DBMFBJCHNKN &&
                opened.IEDKELDFHLP[4].IsLocked && (await Flip(10, 3)).Retcode != 0 &&
                (await Flip(10, 4)).Retcode != 0 && (await Bomb(10, 3)).Retcode != 0);
            if (opened == null) return;
            var saved = await Quit(10, false);
            var resumed = (await Enter(10)).IMHNGDFGJJA;
            check("leaving without abandonment preserves the exact map, stage draw and remaining stamina",
                saved.Retcode == 0 && resumed?.DIPLENNGJII == 24 &&
                resumed.IEDKELDFHLP.SequenceEqual(opened.IEDKELDFHLP));
            var fight = await Fight(10, 3);
            check($"the first guardian starts a real trial battle from the rolled stage (reply {fight.Retcode})",
                fight.BattleInfo is { BattleAvatarList.Count: 2, MonsterWaveList.Count: > 0 } &&
                fight.BattleInfo.StageId == opened.IEDKELDFHLP[3].EILBAOLILAM &&
                fight.BattleInfo.MonsterWaveList.First().MonsterParam.Level == 25 &&
                fight.BattleInfo.BattleAvatarList.All(m => m.AvatarType == AvatarType.AvatarTrialType));
            if (fight.BattleInfo is not { } guardian) return;
            check("a pending battle cannot be bypassed by a second exploration or premature exit",
                (await Fight(10, 3)).Retcode != 0 && (await Flip(10, 1)).Retcode != 0 &&
                (await Quit(10, true)).Retcode != 0);
            await Settle(guardian, guardian.BattleId + 1);
            check("a stale combat result keeps the real guardian active",
                Refresh() == null && player.BattleInstance?.BattleId == guardian.BattleId);
            await Settle(guardian);
            board = Refresh();
            check("victory leaves the authored item, releases the key and carries battle health back",
                board != null && board.IEDKELDFHLP[3] is { OHCCEFIALGL: 100, CanInteract: true } &&
                !board.IEDKELDFHLP[4].IsLocked && board.PBNEHHOBBFC.All(member => member.Hp == 9200));
            if (board == null) return;
            board = (await Interact(10, 3)).IMHNGDFGJJA;
            check("the dropped weapon increases attack once",
                board?.AttackAdd == 5 && (await Interact(10, 3)).Retcode != 0);
            if (board == null) return;
            var oldJade = player.Data.Hcoin;
            check("the floor-four quest cannot be claimed from floor one", (await Claim(6000291)).Retcode != 0);
            foreach (var (id, dungeon) in config.Dungeons.OrderBy(pair => pair.Key))
            {
                if (id != 10)
                {
                    var reply = await Enter(id, dungeon.Trials);
                    board = reply.IMHNGDFGJJA;
                    if (reply.Retcode != 0 || board == null)
                    {
                        check($"underground route {id} failed to open (reply {reply.Retcode})", false);
                        return;
                    }
                }
                if (!await Play(id, board)) return;
                var info = (await Info()).NFEJLHOCFMC.Single(row => row.EICEKDBENKM == id);
                check($"the treasure record for {id} reaches its actual final floor",
                    info.HasPassed && !info.IsEntered && info.NKMNCCFFBAB == dungeon.Floors.Count);
                if (id == 10)
                {
                    check("the surface clear needs the follow-up talk before opening deep exploration",
                        Running(801210104) && (await Enter(11, config.Dungeons[11].Trials)).Retcode != 0);
                    var paid = await Claim(6000291);
                    check("the floor milestone pays once through the normal quest handler",
                        paid.Retcode == 0 && (await Claim(6000291)).Retcode != 0 && player.Data.Hcoin == oldJade + 80);
                }
                if (id % 10 == 0)
                {
                    var followup = id == 10 ? 801210104u : 801210002u + id * 10;
                    check($"Aksay has a new follow-up dialogue after surface {id}", Running((int)followup));
                    await Talk(followup);
                }
            }
            var retry = await Enter(10, config.Dungeons[10].Trials);
            var abandon = await Quit(10, true);
            check("abandoning a replay keeps the earlier clear and cannot settle a second time",
                retry.Retcode == 0 && abandon.Retcode == 0 && Finish() is { IsWin: false } &&
                (await Quit(10, true)).Retcode != 0 && (await Info()).NFEJLHOCFMC.All(row => row.HasPassed));
            DatabaseHelper.Instance?.SaveDatabase();
            var completed = ReadSave();
            reachedEnd = completed is { Runs.Count: 0, Active: 0 } && completed.Floors.GetValueOrDefault(51u) == 10 &&
                         completed.Floors.Count == config.Dungeons.Count && completed.Groups[10].Attack >= 5;

            TreasureProgress ReadSave()
            {
                using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
                db.Open();
                return EntityStores.Map[typeof(PlayerTreasureDungeonData)].LoadAll(db)
                    .OfType<PlayerTreasureDungeonData>().Single(row => row.Uid == player.Uid).Progress;
            }

            async Task<bool> Play(uint id, PPONNIHFJAP level)
            {
                var bombUsed = false;
                var trialTried = false;
                for (var turn = 0; turn < 250; turn++)
                {
                    var tiles = level.IEDKELDFHLP;
                    string TypeOf(IHBMPCIIGJD grid) => config.Grids[grid.OHCCEFIALGL].Type;
                    var available = tiles.Where(tile => !tile.IsLocked && !tile.BBBINMPJCGI).ToList();
                    var chosen = available.FirstOrDefault(tile => TypeOf(tile) is "KeyDoor" or "FinalDoor")
                                 ?? available.FirstOrDefault(tile => !tile.DBMFBJCHNKN && TypeOf(tile) == "Key");
                    if (id == 10 && !trialTried && available.FirstOrDefault(tile =>
                            TypeOf(tile) == "TrialAvatarRandom" && tile.CanInteract) is { } guest)
                    {
                        trialTried = true;
                        chosen = guest;
                    }
                    if (id == 10 && level.MIAFMBHCMOG == 5 && !bombUsed)
                    {
                        var armed = level.ItemList.Any(item => item.ItemId == 6 && item.ItemCount > 0);
                        chosen = armed ? available.FirstOrDefault(tile => TypeOf(tile) == "Enemy") :
                            available.FirstOrDefault(tile => TypeOf(tile) == "Item" && tile.EILBAOLILAM == 6);
                    }
                    chosen ??= available.FirstOrDefault(tile => TypeOf(tile) == "Enemy" &&
                                    config.Grids[tile.OHCCEFIALGL].Replace == 2)
                               ?? available.FirstOrDefault(tile => TypeOf(tile) == "Enemy" && tile.CanInteract)
                               ?? available.FirstOrDefault(tile => TypeOf(tile) == "Enemy");
                    if (chosen == null)
                    {
                        check($"no valid path on treasure route {id}, floor {level.MIAFMBHCMOG}, map {level.MapId}", false);
                        return false;
                    }
                    var index = chosen.GDNEHLEOMOM;
                    var kind = TypeOf(chosen);
                    var beforeFloor = level.MIAFMBHCMOG;
                    PPONNIHFJAP? next;
                    uint code;
                    if (!chosen.DBMFBJCHNKN)
                    {
                        var reply = await Flip(id, index);
                        next = reply.IMHNGDFGJJA;
                        code = reply.Retcode;
                    }
                    else if (kind == "Enemy")
                    {
                        if (id == 10 && !bombUsed && level.ItemList.Any(i => i.ItemId == 6 && i.ItemCount > 0) &&
                            config.Enemies[config.Grids[chosen.OHCCEFIALGL].Param].Level == 1)
                        {
                            var reply = await Bomb(id, index);
                            next = reply.IMHNGDFGJJA;
                            code = reply.Retcode;
                            bombUsed = code == 0;
                            check("an Ancient Bomb removes a regular enemy and reduces its supply", bombUsed &&
                                next.ItemList.Sum(i => (int)i.ItemCount) < level.ItemList.Sum(i => (int)i.ItemCount));
                        }
                        else
                        {
                            var reply = await Fight(id, index);
                            code = reply.Retcode;
                            next = null;
                            if (reply.BattleInfo is { } battle)
                            {
                                await Settle(battle);
                                next = Refresh();
                            }
                        }
                    }
                    else
                    {
                        var reply = await Interact(id, index);
                        code = reply.Retcode;
                        next = reply.IMHNGDFGJJA;
                        if (kind == "TrialAvatarRandom")
                            check("a revealed guest joins the expedition without changing the permanent party",
                                next != null && next.PBNEHHOBBFC.Count == level.PBNEHHOBBFC.Count + 1);
                    }

                    if (Finish() is { } result)
                    {
                        var complete = code == 0 && result.IsWin && result.EICEKDBENKM == id &&
                                       result.MIAFMBHCMOG == config.Dungeons[id].Floors.Count;
                        check($"the final door of treasure route {id} settles floor {result.MIAFMBHCMOG} once", complete);
                        return complete;
                    }
                    if (code != 0 || next == null)
                    {
                        check($"underground route {id}, map {level.MapId}, tile {index}, type {kind}, " +
                              $"open {chosen.DBMFBJCHNKN}, reply {code}", false);
                        return false;
                    }
                    if (id == 10 && beforeFloor == 1 && next.MIAFMBHCMOG == 2)
                    {
                        DatabaseHelper.Instance?.SaveDatabase();
                        var save = ReadSave();
                        check("the door stores the next floor and keeps avatars, relics and map selection in SQLite",
                            save.Runs.TryGetValue(id, out var suspended) && suspended.Floor == 2 &&
                            suspended.Map == next.MapId && suspended.Tiles.Count == 25 &&
                            suspended.Members.All(m => m.Hp > 0) && save.Groups[10].Attack >= 5 &&
                            save.Floors.GetValueOrDefault(id) == 1);
                    }
                    level = next;
                }
                check($"underground route {id} exhausted its action budget", false);
                return false;
            }
        }
        finally
        {
            player.Connection = null;
            GameData.ActivityConfig = schedule;
            GameData.TreasureDungeonConfig = oldDungeon;
            ConfigManager.Config.ServerOption.EnableQuest = previousQuests;
            check("the complete mining route reaches the last deep floor and can be reloaded", reachedEnd);
        }
    }
}
