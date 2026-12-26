using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.ClockPark;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Activity;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;
using MemoryPack;

namespace March7thHoney.GameServer.Game.Activity.ClockPark;

/// <summary>
///     Clockie: Dreamjoy Memoir. One operation can resolve a card, reach a checkpoint and start a
///     story. Stage the next save separately so a failed validation cannot change the current hand.
/// </summary>
public sealed partial class ClockParkManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private static ClockParkConfig Config => GameData.ClockParkConfig;

    internal SemaphoreSlim Requests { get; } = new(1, 1);

    public PlayerClockParkData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerClockParkData>(player.Uid);

    private bool IsOpen => Config.Activity > 0 && Player.Data.Level >= Config.UnlockLevel &&
                           MissionManager.IsActivityModuleScheduled(Config.Activity);

    private bool IsUnlocked(ClockParkScript script) => Player.MissionManager is { } missions &&
        (script.UnlockMain == 0 || missions.GetMainMissionStatus(script.UnlockMain) == MissionPhaseEnum.Finish) &&
        (script.UnlockSub == 0 || missions.GetSubMissionStatus(script.UnlockSub) == MissionPhaseEnum.Finish);

    internal static bool CanAcceptMission(PlayerInstance player, uint missionId)
    {
        // Only StartRaid may accept an investigation main. Each special story requires the unique
        // mission prop of its movie ending. The prop is a permanent unlock, not a hand-in cost.
        if (missionId is < 8022101 or > 8022127) return true;
        if (missionId is 8022121 or 8022123 or 8022125 or 8022126 or 8022127) return false;
        if (player.GetComponentOrDefault<ClockParkManager>() is not { IsOpen: true } ||
            player.MissionManager is not { } missions) return false;
        if (missionId is >= 8022110 and <= 8022115)
            return Config.SpecialMissionItems.TryGetValue(missionId, out var id) &&
                   player.InventoryManager?.GetRemovableCount(id) > 0;

        // A panel click on an automatic guide must honor the same MultiSequence prerequisites as
        // the normal acceptance sweep. In particular the last film cannot start the premiere early.
        return GameData.MainMissionData.TryGetValue((int)missionId, out var main) &&
               main.IsEqual(missions.Data) && main.IsBeginSatisfied(missions.Data);
    }

    internal bool CanStartChallenge(int raidId, int difficulty = 0)
    {
        if (!IsOpen || !Config.RaidUnlockProgress.TryGetValue(raidId, out var required) || required == 0 ||
            Progress(Data.Progress) < required) return false;
        // The guide sets Activity_Raid1, Activity_Raid3 and Activity_Raid2 in that order. The last
        // one is only set after the closing conversation, even with a full progress bar.
        var opener = raidId switch { 44305001 => 802210201, 44305002 => 802210205, 44305003 => 802210407, _ => 0 };
        if (opener == 0 || Player.MissionManager?.GetSubMissionStatus(opener) != MissionPhaseEnum.Finish)
            return false;
        // RaidConfig.UnlockWorldLevel chains the two additional difficulties of the last raid.
        return difficulty == 0 || raidId == 44305003 && difficulty is 1 or 2 &&
               Player.RaidManager?.HasCleared(raidId, difficulty - 1) == true;
    }

    private ClockParkProgress Copy() =>
        MemoryPackSerializer.Deserialize<ClockParkProgress>(MemoryPackSerializer.Serialize(Data.Progress)) ??
        throw new InvalidOperationException("Unable to copy the Clockie save.");

    private void Commit(ClockParkProgress next)
    {
        Data.Progress = next;
        DatabaseHelper.MarkDirty(Player.Uid);
    }

    private static uint Progress(ClockParkProgress data) => (uint)data.Endings.Distinct()
        .Sum(id => (long)(Config.Chapters.GetValueOrDefault(id)?.Progress ?? 0));

    public readonly record struct Step(Retcode Code, ClockParkPlayStatus Status = ClockParkPlayStatus.ClockParkPlayNone,
        uint Lottery = 0, GIPBHLBFDAH? Settlement = null);

    private static readonly Step InvalidState = new(Retcode.RetClockParkMismatchStatus);
    private static readonly Step InvalidConfig = new(Retcode.RetClockParkConfigError);
    private static readonly Step InvalidDice = new(Retcode.RetClockParkDicePlacementError);
    private static readonly Step Continue = new(Retcode.RetSucc);

    public Retcode Start(ClockParkStartScriptCsReq req)
    {
        if (!IsOpen) return Retcode.RetClockParkNotOpen;
        if (Data.Progress.Run != null) return Retcode.RetClockParkHasOngoingScript;
        if (!Config.Scripts.TryGetValue(req.ScriptId, out var script) || script.Initial.Length != 3 || script.Max <= 0 ||
            !Config.Chapters.ContainsKey(script.Start)) return Retcode.RetClockParkConfigError;
        if (!IsUnlocked(script)) return Retcode.RetClockParkScriptUnlockConditionNotMeet;
        // None of the exported scripts has a TalentCanBeUsed entry.
        if (req.BDGMNPIJDDL.Count > 0) return Retcode.RetClockParkConfigError;

        var next = Copy();
        var run = new ClockParkRun
        {
            Script = req.ScriptId,
            Transaction = Guid.NewGuid().ToString("N"),
            Attributes = [.. script.Initial],
            Chapter = script.Start
        };
        next.Run = run;
        if (!script.Endless && next.Starts.Any(pair => pair.Value.Script == req.ScriptId && pair.Key != script.Start))
        {
            run.Phase = ClockParkPhaseEnum.SelectChapter;
            run.Path.Add(script.Start);
        }
        else if (!OpenChapter(next, run, script.Start))
        {
            return Retcode.RetClockParkConfigError;
        }

        Commit(next);
        return Retcode.RetSucc;
    }

    public async ValueTask<Step> Act(ClockParkHandleWaitOperationCsReq req)
    {
        if (!IsOpen) return new Step(Retcode.RetClockParkNotOpen);
        if (Data.Progress.Run == null) return new Step(Retcode.RetClockParkNoOngoingScript);
        if (req.ScriptId != Data.Progress.Run.Script || req.JGPHDBDHKKO != Data.Progress.Run.Round) return InvalidState;
        var next = Copy();
        if (next.Run is not { } run || !Config.Scripts.TryGetValue(run.Script, out var script) ||
            !Config.Chapters.TryGetValue(run.Chapter, out var chapter)) return InvalidConfig;

        Step result;
        switch (run.Phase)
        {
            case ClockParkPhaseEnum.SelectChapter:
                if (!next.Starts.TryGetValue(req.GIGAEFCKIAK, out var point) || point.Script != run.Script ||
                    point.Attributes.Length != 3 || !Config.Chapters.ContainsKey(req.GIGAEFCKIAK)) return InvalidState;
                run.Path = [.. point.Path];
                run.Attributes = [.. point.Attributes];
                result = OpenChapter(next, run, req.GIGAEFCKIAK) ? Continue : InvalidConfig;
                break;
            case ClockParkPhaseEnum.Story when req.IKNEKEJEGLM != null:
                result = chapter.Ending.Length > 0
                    ? new Step(Retcode.RetSucc, ClockParkPlayStatus.ClockParkPlayFinishScript)
                    : Deal(next, run, script, chapter);
                break;
            case ClockParkPhaseEnum.Dice or ClockParkPhaseEnum.Branch when req.JFAJEBGKPEH?.CENIOBBIJMF != null:
                result = PlayCards(next, run, script, chapter, req.JFAJEBGKPEH.CENIOBBIJMF);
                break;
            case ClockParkPhaseEnum.Check when req.MLHNHAFPLKD != null:
                result = run.Passed ? PrepareBranch(next, run, script, chapter)
                    : new Step(Retcode.RetSucc, ClockParkPlayStatus.ClockParkPlayNormalDeath);
                break;
            case ClockParkPhaseEnum.Movie when req.DIKEDLHGDJJ != null:
                result = CompleteGame(next, run, script, chapter, req.DIKEDLHGDJJ.IsWin, req.DIKEDLHGDJJ.IMGLLIBJAPC);
                break;
            case ClockParkPhaseEnum.Shooting when req.ACIOPOIJNEF != null:
                result = CompleteGame(next, run, script, chapter, req.ACIOPOIJNEF.IsWin, req.ACIOPOIJNEF.IMGLLIBJAPC);
                break;
            case ClockParkPhaseEnum.Lottery when req.EJLKEGLKGDN != null:
                result = PlayLottery(next, run, script, chapter, req.EJLKEGLKGDN);
                break;
            default:
                return InvalidState;
        }

        if (result.Code != Retcode.RetSucc) return result;
        if (result.Status is ClockParkPlayStatus.ClockParkPlayNormalDeath or ClockParkPlayStatus.ClockParkPlayFinishScript)
            return await Settle(next, run, result.Status);
        Commit(next);
        return result;
    }

    public async ValueTask<Step> Quit(ClockParkQuitScriptCsReq request)
    {
        if (Data.Progress.Run is not { } current) return new Step(Retcode.RetClockParkNoOngoingScript);
        if (request.CNHLAAHDPGA != current.Script) return InvalidState;
        // QuitCurGame(true) sets IsManualQuit. A leave without this flag retains the run for resume.
        if (!request.MHICFGAPPNB) return Continue;
        var next = Copy();
        return next.Run is { } run ? await Settle(next, run, ClockParkPlayStatus.ClockParkPlayNormalDeath) : InvalidState;
    }

    private static bool OpenChapter(ClockParkProgress data, ClockParkRun run, uint chapterId)
    {
        if (!Config.Chapters.TryGetValue(chapterId, out var chapter) ||
            !Config.Scripts.TryGetValue(run.Script, out var script)) return false;
        run.Chapter = chapterId;
        run.CompletedRounds = 0;
        run.Passed = false;
        run.Cards.Clear();
        run.Dice.Clear();
        run.Chain.Clear();
        run.Buffs.Clear();
        run.LotteryToken = 0;
        run.LotteryUses = 0;
        if (chapter.Ending.Length == 0)
        {
            data.Starts[chapterId] = new ClockParkStart
            {
                Script = run.Script, Path = [.. run.Path], Attributes = [.. run.Attributes]
            };
            Reach(data, run.Script, chapterId);
        }

        run.Path.Add(chapterId);
        if (chapter.ChainRoot != 0) run.Chain.Add(chapter.ChainRoot);
        if (chapter.Story == 0) return Deal(data, run, script, chapter).Code == Retcode.RetSucc;
        run.Round = chapter.Rounds.FirstOrDefault();
        run.Phase = ClockParkPhaseEnum.Story;
        return true;
    }

    private static void Reach(ClockParkProgress data, uint script, uint chapter)
    {
        if (!data.Chapters.TryGetValue(script, out var reached)) data.Chapters[script] = reached = [];
        if (!reached.Contains(chapter)) reached.Add(chapter);
    }

    private async ValueTask<Step> Settle(ClockParkProgress data, ClockParkRun run, ClockParkPlayStatus status)
    {
        var failed = status == ClockParkPlayStatus.ClockParkPlayNormalDeath;
        var reward = new ItemList();
        List<ItemData> changed = [];
        if (!Config.Chapters.TryGetValue(run.Chapter, out var chapter)) return InvalidConfig;
        if (!failed && chapter.Ending.Length > 0)
        {
            if (!data.Endings.Contains(run.Chapter))
            {
                if (chapter.Reward > 0)
                {
                    if (!GameData.RewardDataData.TryGetValue(chapter.Reward, out var row) ||
                        Player.InventoryManager is not { } inventory || row.Hcoin != 0) return InvalidConfig;
                    // Chapter 305 awards two distinct unique props. Validate the entire bundle before
                    // touching the inventory, including any props already in a returning player's bag.
                    var items = row.GetItems();
                    if (chapter.Progress > 0 && items.Count == 0) return InvalidConfig;
                    HashSet<int> unique = [];
                    foreach (var (itemId, count) in items)
                    {
                        if (!unique.Add(itemId) || count != 1 ||
                            !GameData.ItemConfigData.TryGetValue(itemId, out var item) ||
                            item.ItemMainType != Enums.Item.ItemMainTypeEnum.Mission || item.PileLimit != 1)
                            return InvalidConfig;
                        if (inventory.GetRemovableCount(itemId) == 0)
                            reward.ItemList_.Add(new Item { ItemId = (uint)itemId, Num = 1 });
                    }
                    foreach (var prop in reward.ItemList_)
                    {
                        var credited = await inventory.AddItem((int)prop.ItemId, 1, notify: false, sync: false,
                            returnRaw: true);
                        if (credited == null) return InvalidConfig;
                        changed.Add(credited);
                    }
                }
                data.Endings.Add(run.Chapter);
            }
            Reach(data, run.Script, run.Chapter);
        }

        data.HighestScore = Math.Max(data.HighestScore, run.Score);
        data.Run = null;
        Commit(data);
        if (changed.Count > 0) await Player.SendPacket(new PacketPlayerSyncScNotify(changed));
        return new Step(Retcode.RetSucc, status, Settlement: new GIPBHLBFDAH
        {
            ScriptId = run.Script, DCAHJELNJNP = run.Chapter, NGBJMEHDKHN = run.Score,
            HGPKMHFPMBJ = failed, Progress = Progress(data), Reward = reward
        });
    }
}
