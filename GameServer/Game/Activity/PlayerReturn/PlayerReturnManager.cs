using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.PlayerReturn;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.DailyActive;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;
using March7thHoney.Util;
using static March7thHoney.GameServer.Game.Activity.PlayerReturn.PlayerReturnRules;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

/// <summary>Starlit Homecoming (循星归程), period 32. Only an actual login can open a new window.</summary>
public sealed partial class PlayerReturnManager(PlayerInstance player) : BasePlayerComponent(player)
{
    // WireManagers runs before NormalizePostLoad updates LastActiveTime. That column and OnLogout
    // use the actual UTC clock, even for accounts using a different date for their in-game calendar.
    private readonly long _lastActive = player.Data.LastActiveTime;
    private bool _loginChecked;
    private bool _pendingTeamSync;
    private PlayerReturnData Data { get; } = player.InitializeDatabase<PlayerReturnData>();

    private bool Scheduled(long now) => GameData.ActivityConfig.ScheduleData.Any(row =>
        row.ActivityId == Module && row.BeginTime <= now && now <= row.EndTime);

    public ValueTask OnLogin()
    {
        lock (Data)
        {
            if (Refresh() != null || _loginChecked)
            {
                _loginChecked = true;
                return ValueTask.CompletedTask;
            }
            _loginChecked = true;
            var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
            var offline = Extensions.GetUnixSec() - _lastActive;
            if (Player.IsNewPlayer || _lastActive <= 0 || offline < InactiveDays * DaySeconds ||
                Player.Data.Level < RequiredLevel || !Scheduled(now) ||
                Player.MissionManager?.Data.GetMainMissionStatus(RequiredMission) != MissionPhaseEnum.Finish ||
                Data.Current is { } last && (last.Start > now || now - last.Start < Cooldown * DaySeconds))
                return ValueTask.CompletedTask;

            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            var today = ServerTimeProvider.GetResetDay(Player.Data);
            Data.Current = new ReturnWindow
            {
                ReturnId = Id,
                Start = now,
                End = DailyResetClock.WindowStart(now, DailyResetClock.UtcOffsetHours, DailyResetClock.ResetHour)
                    + Duration * DaySeconds,
                WorldLevel = Player.Data.WorldLevel,
                StartDay = today,
                LastLoginDay = today,
                LoginDays = 1,
                ExtraJadeEligible = offline >= ExtraJadeDays * DaySeconds
            };
            if (ConfigManager.Config.ServerOption.EnableQuest && Player.QuestManager is { } quests)
                foreach (var id in Quests.Where(MatchesQuest))
                    quests.ResetQuestState(id, QuestStatus.QuestDoing);
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        return ValueTask.CompletedTask;
    }

    // Queries after the daily reset also count a player who remained online. Never fill skipped
    // calendar days or grant another login when an administrator rolls the account clock back.
    private ReturnWindow? Refresh()
    {
        if (Data.Current is not { ReturnId: Id, Expired: false } window) return null;
        var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
        if (now >= window.End)
        {
            window.Expired = true;
            _pendingTeamSync |= RetireTeam(window) && _loginChecked;
            if (Player.QuestManager is { } quests)
                foreach (var id in Quests.Where(MatchesQuest))
                    if (quests.Data.Quests.ContainsKey(id)) quests.ResetQuestState(id, QuestStatus.QuestNone);
            DatabaseHelper.MarkDirty(Player.Uid);
            return null;
        }
        if (now < window.Start || !Scheduled(now)) return null;
        var today = ServerTimeProvider.GetResetDay(Player.Data);
        if (today < window.LastLoginDay) return null;
        if (today > window.LastLoginDay)
        {
            window.LastLoginDay = today;
            window.LoginDays = Math.Min(Duration, window.LoginDays + 1);
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        return window;
    }

    public async ValueTask RefreshIfChanged()
    {
        if (!_loginChecked || Player.BattleInstance != null) return;
        lock (Data)
        {
            Refresh();
            if (!_pendingTeamSync) return;
            _pendingTeamSync = false;
        }
        if (Player.LineupManager?.GetCurLineup() is { } restored) await SyncTeam(restored, true);
    }

    /// <summary>Read-only availability for command hints. Never counts a login or retires a team.</summary>
    public bool HasActiveWindow
    {
        get
        {
            lock (Data)
            {
                if (Data.Current is not { ReturnId: Id, Expired: false } window) return false;
                var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
                return now >= window.Start && now < window.End && Scheduled(now) &&
                    ServerTimeProvider.GetResetDay(Player.Data) >= window.LastLoginDay;
            }
        }
    }

    public bool IsOpen
    {
        get { lock (Data) return Refresh() != null; }
    }

    public PlayerReturnInfoQueryScRsp Query()
    {
        lock (Data)
        {
            var info = new IBKDHOIDKJA();
            var response = new PlayerReturnInfoQueryScRsp { NAJPHJOFGBB = info };
            var active = Refresh();
            if (Data.Current is not { ReturnId: Id } window) return response;
            // ActivityPlayerReturnModule._OnPlayerReturnInfoQueryScRsp uses #15 as the config key,
            // #8 for days actually logged in and outer #13 for elapsed calendar days.
            info.PDHOMKKMEME = Id;
            info.StartTime = window.Start;
            info.FinishTime = window.End;
            info.WorldLevel = (uint)window.WorldLevel;
            if (active == null) return response;

            info.Status = (PJIMOBKFDNP)1;
            info.IsTakenReward = window.GiftTaken;
            info.KAMECNCKNAB = (uint)window.LoginDays;
            info.KCHPDJINNLH.AddRange(window.SignedDays);
            info.ELKOPDBOMAD.AddRange(window.OptionalDays);
            // The trial provider reads the availability bit (#1306) and current group (#315)
            // separately from the general return panel.
            info.NFFOAHMFCMD = SupportAvailable();
            info.ACDPGFLDFHK = info.NFFOAHMFCMD ? window.AssistGroup : 0;
            info.OCPLGILCPPN = window.ExtraJadeEligible;
            info.HBPKGODMJNK = (uint)window.EarnedJade;
            info.CFCNIPLEKON = (uint)window.JadeClaims;
            response.HDGPODMDLBL = (uint)(window.LastLoginDay - window.StartDay + 1);
            return response;
        }
    }

    // The client uses the first Monday reset following the personal finish time for this perk.
    internal int AdjustPassExperience(int amount)
    {
        lock (Data)
        {
            if (amount <= 0 || Data.Current is not { ReturnId: Id } window) return amount;
            var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
            if (!Scheduled(now) || now < window.Start) return amount;
            var weekday = DateTimeOffset.FromUnixTimeSeconds(window.End)
                .ToOffset(TimeSpan.FromHours(DailyResetClock.UtcOffsetHours)).DayOfWeek;
            var days = 7 - ((int)weekday + 6) % 7;
            if (now >= window.End + days * DaySeconds) return amount;
            var boosted = amount * (100L + PassBonusPercent) / 100;
            return boosted <= int.MaxValue ? (int)boosted : amount;
        }
    }
}
