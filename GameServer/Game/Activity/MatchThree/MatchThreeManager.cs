using March7thHoney.Database;
using March7thHoney.Database.MatchThree;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.MatchThree;

/// <summary>
///     Origami Bird Clash. The client plays the matches and only reports a win, so the server keeps the won levels
///     and where the player perched each bird. Ranked play and prop upgrades are not handled.
/// </summary>
public sealed class MatchThreeManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly PlayerMatchThreeData _data =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerMatchThreeData>(player.Uid);
    public PlayerMatchThreeData Data => _data;

    public async ValueTask FinishLevel(int levelId, int mode)
    {
        var key = levelId * 10 + mode;
        if (!_data.FinishedLevels.Contains(key))
        {
            _data.FinishedLevels.Add(key);
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        await Player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.MatchThreeFinishLevel);
    }

    public bool HasFinished(int levelId) => _data.FinishedLevels.Any(key => key / 10 == levelId);

    public async ValueTask PerchBird(int birdId, int pos)
    {
        Perch(_data.Birds, birdId, pos);
        await Player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.MatchThreeBirdPos);
    }

    /// <summary>Returns the bird that lost the perch, or 0.</summary>
    public int PerchV2Bird(int birdId, int pos) => Perch(_data.V2Birds, birdId, pos);

    private int Perch(Dictionary<int, int> birds, int birdId, int pos)
    {
        var displaced = pos == 0 ? 0 : birds.FirstOrDefault(bird => bird.Value == pos && bird.Key != birdId).Key;
        if (displaced != 0) birds.Remove(displaced);
        if (pos == 0) birds.Remove(birdId);
        else birds[birdId] = pos;
        DatabaseHelper.MarkDirty(Player.Uid);
        return displaced;
    }

    public async ValueTask FinishV2Level(int levelId)
    {
        if (!_data.FinishedV2Levels.Contains(levelId))
        {
            _data.FinishedV2Levels.Add(levelId);
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        await Player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.MatchThreeV2FinishSomeSpecificLevels);
    }

    public MatchThreeGetDataDataScRsp Query()
    {
        var info = new ALNGMGOJDOA();
        info.MJNNNJPDKDI.AddRange(_data.FinishedLevels.Select(key =>
            new HPIEHAMDJAP { LevelId = (uint)(key / 10), KKHPKMAHDMK = (uint)(key % 10) }));
        info.DBINCLPHEFN.AddRange(_data.Birds.Select(bird =>
            new MLHLIMIJHDD { HBONKLEOEEI = (uint)bird.Key, Pos = (uint)bird.Value }));
        return new MatchThreeGetDataDataScRsp { GJFKKFFJDAH = info };
    }

    // The second version has no query: its progress arrives by notify. Birds are left out, the client works out
    // which ones are unlocked from the won levels.
    public async ValueTask OnLogin()
    {
        if (_data.FinishedV2Levels.Count == 0) return;
        var info = new JKEBEAKOHJJ();
        info.NKHIIMHCLCD.AddRange(_data.FinishedV2Levels.Select(id => new HDKJPKPEJFO { LevelId = (uint)id }));
        await Player.SendPacket(BasePacket.Create(CmdIds.MatchThreeV2ScNotify,
            new MatchThreeV2ScNotify { BJBJLBIOPKA = info }));
    }
}
