using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.MusicRhythm;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.Music;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.MusicRhythm;

public sealed partial class MusicRhythmManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private sealed record Attempt(RhythmLevelConfig Level, string Transaction);

    private readonly Lock _stateLock = new();
    private Attempt? _attempt;
    private bool _applying;

    private PlayerMusicRhythmData Data { get; } =
        (DatabaseHelper.Instance ?? throw new InvalidOperationException("Database not initialized"))
        .GetInstanceOrCreateNew<PlayerMusicRhythmData>(player.Uid);

    private static MusicRhythmConfig Config => GameData.MusicRhythmConfig;
    private static bool Open => MissionManager.IsActivityModuleScheduled(5002201) ||
                                MissionManager.IsActivityModuleScheduled(5002202);

    private bool Finished(int subId) =>
        subId == 0 || Player.MissionManager?.GetSubMissionStatus(subId) == MissionPhaseEnum.Finish;

    private uint Stars(uint levelId) => Data.Levels.GetValueOrDefault(levelId)?.Stars ?? 0;

    // The client sums difficulties one and two for the badge track. The advanced levels have no star rewards.
    private int NormalStars => Config.Levels.Where(row => row.Difficulty <= 2).Sum(row => (int)Stars(row.ID));
    private bool AdvancedUnlocked => AllLevelsAtLeast(2, 3);

    public bool AllLevelsAtLeast(int difficulty, int stars)
    {
        lock (_stateLock)
        {
            if (difficulty is < 1 or > 3 || stars is < 1 or > 3 || Config.Groups.Count == 0) return false;
            var levels = Config.Levels.Where(row => row.Difficulty <= difficulty).ToList();
            return levels.Count == Config.Groups.Count * difficulty &&
                   levels.All(row => row.Valid && Stars(row.ID) >= stars);
        }
    }

    public MusicRhythmDataScRsp GetData()
    {
        lock (_stateLock)
        {
            // The 4.8.51 data handler uses #1 as the advanced difficulty gate, #2 as unlocked songs, and
            // #4 as songs whose effects are available. The historical schema names do not convey those uses.
            var result = new MusicRhythmDataScRsp
            {
                ShowHint = AdvancedUnlocked,
                CurLevelId = Player.Data.CurMusicLevel > 0 && Config.Level((uint)Player.Data.CurMusicLevel) != null
                    ? (uint)Player.Data.CurMusicLevel : 0
            };
            foreach (var track in Config.Tracks.Where(row => Finished(row.UnlockSubMissionID)))
                result.UnlockTrackList.Add((uint)track.ID);
            foreach (var song in Config.Songs)
            {
                if (Finished(song.SoundEffectUnlockSubMission)) result.UnlockSongList.Add(song.ID);
                if (!SongUnlocked(song)) continue;
                result.UnlockPhaseList.Add(song.ID);
                if (Data.SelectedSongId == song.ID) result.CurSongId = song.ID;
                if (Data.Settings.TryGetValue(song.ID, out var settings))
                    result.MusicGroup.Add(ToProto(song.ID, settings));
            }

            // Updating stars also marks a level as attempted on the client, including zero-star attempts.
            foreach (var (levelId, record) in Data.Levels.OrderBy(pair => pair.Key))
                if (Config.Level(levelId) != null)
                    result.LevelDataList.Add(new MusicRhythmLevel
                    {
                        LevelId = levelId, UnlockLevel = record.Stars, FullCombo = record.FullCombo
                    });
            return result;
        }
    }

    public MusicRhythmStartLevelScRsp Start(uint levelId)
    {
        lock (_stateLock)
        {
            MusicRhythmStartLevelScRsp Reject(Retcode code) => new() { LevelId = levelId, Retcode = (uint)code };
            if (!Open) return Reject(Retcode.RetCommonActivityNotOpen);
            if (_applying) return Reject(Retcode.RetFail);
            if (Config.Level(levelId) is not { Valid: true } level ||
                !GameData.MusicRhythmLevelData.ContainsKey((int)levelId)) return Reject(Retcode.RetReqParaInvalid);
            var group = Config.Groups.Find(row => row.ID == level.Group);
            if (group == null || !Finished(group.UnlockSubMissionID) || level.Difficulty == 3 && !AdvancedUnlocked)
                return Reject(Retcode.RetMusicRhythmLevelNotUnlock);
            if (level.Difficulty > 1 && !Config.Levels.Any(row =>
                    row.Group == level.Group && row.Difficulty == level.Difficulty - 1 && Stars(row.ID) > 0))
                return Reject(Retcode.RetMusicRhythmPreDifficultyNotPass);

            // There is no quit command for this activity. A valid new selection supersedes an abandoned run.
            if (_attempt?.Level.ID != levelId)
            {
                _attempt = new Attempt(level, Guid.NewGuid().ToString("N"));
                Player.Data.CurMusicLevel = (int)levelId;
                DatabaseHelper.MarkDirty(Player.Uid);
            }
            return new MusicRhythmStartLevelScRsp { LevelId = levelId, TransNo = _attempt.Transaction };
        }
    }

    public async ValueTask<MusicRhythmFinishLevelScRsp> Finish(MusicRhythmFinishLevelCsReq request)
    {
        if (Player.InventoryManager is not { } inventory || Player.MissionManager is not { } missions)
            return new MusicRhythmFinishLevelScRsp { Retcode = (uint)Retcode.RetFail };

        List<ItemData> rewards;
        RhythmResult result;
        bool openAdvanced;
        uint[] unlockedSongs;
        using var hold = DatabaseHelper.HoldFlush(Player.Uid);
        lock (_stateLock)
        {
            if (_attempt is not { } attempt || _applying)
                return new MusicRhythmFinishLevelScRsp { Retcode = (uint)Retcode.RetMusicRhythmNotInLevel };
            var level = attempt.Level;
            var stars = (uint)level.StarScoreList.Count(threshold => request.ScoreId >= threshold);
            if (request.RoleStar != stars || request.FullCombo && request.ScoreId == 0 ||
                !TryPrepareRewards(level, stars, out rewards))
                return new MusicRhythmFinishLevelScRsp
                    { LevelId = level.ID, Retcode = (uint)Retcode.RetReqParaInvalid };

            var advancedBefore = AdvancedUnlocked;
            var locked = Config.Songs.Where(song => song.UnlockType == 2 && !SongUnlocked(song)).ToArray();
            var record = Data.Levels.GetValueOrDefault(level.ID) ?? new RhythmLevelRecord();
            record.BestScore = Math.Max(record.BestScore, request.ScoreId);
            record.Stars = Math.Max(record.Stars, stars);
            record.FullCombo |= request.FullCombo;
            Data.Levels[level.ID] = record;
            _attempt = null;
            _applying = true;
            openAdvanced = !advancedBefore && AdvancedUnlocked;
            unlockedSongs = locked.Where(SongUnlocked).Select(song => song.ID).ToArray();
            result = new RhythmResult(level.ID, level.Difficulty, stars, NormalStars);
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        try
        {
            if (rewards.Count > 0) await inventory.AddItems(rewards);
            await missions.HandleFinishType(MissionFinishTypeEnum.MusicRhythmFinishLevel, result, false);
            await missions.HandleFinishType(MissionFinishTypeEnum.MusicRhythmFinishAnyLevel, result, false);
            await missions.HandleFinishType(MissionFinishTypeEnum.MusicRhythmFinishAllLevel, result, false);
            await missions.HandleFinishType(MissionFinishTypeEnum.MusicRhythmLevelStarCnt, result);
            if (openAdvanced)
                await Player.SendPacket(new PacketRhythmUpdate(CmdIds.MusicRhythmMaxDifficultyLevelsUnlockNotify,
                    new MusicRhythmMaxDifficultyLevelsUnlockNotify()));
            await NotifySongs(unlockedSongs);
            return new MusicRhythmFinishLevelScRsp { LevelId = result.LevelId };
        }
        finally
        {
            lock (_stateLock) _applying = false;
        }
    }

    private bool TryPrepareRewards(RhythmLevelConfig level, uint stars, out List<ItemData> rewards)
    {
        rewards = [];
        if (Player.InventoryManager is not { } inventory) return false;
        var totals = new Dictionary<int, long>();
        for (var tier = (int)Stars(level.ID); tier < stars; tier++)
        {
            var rewardId = level.StarRewardIDList[tier];
            if (rewardId == 0) continue;
            // Every paid tier in 4.8.51 grants a stackable badge. Reject missing or unsupported rows before
            // changing the high-water mark for the level.
            if (!GameData.RewardDataData.TryGetValue(rewardId, out var reward) || reward.Hcoin != 0 ||
                reward.GetItems() is not { Count: > 0 } items) return false;
            foreach (var (id, count) in items)
            {
                if (count <= 0) return false;
                totals[id] = totals.GetValueOrDefault(id) + count;
            }
        }

        foreach (var (id, count) in totals)
        {
            if (!GameData.ItemConfigData.TryGetValue(id, out var item) || item.ItemMainType != ItemMainTypeEnum.Material ||
                count > item.PileLimit - inventory.GetRemovableCount(id)) return false;
            rewards.Add(new ItemData { ItemId = id, Count = (int)count });
        }
        return true;
    }
}

public sealed record RhythmResult(uint LevelId, int Difficulty, uint Stars, int NormalStars);
