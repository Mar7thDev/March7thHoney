namespace March7thHoney.Data.Custom;

/// <summary>Gameplay gates, point thresholds, reward references and editor bounds omitted by the legacy cache.</summary>
public sealed class MusicRhythmConfig
{
    public List<RhythmLevelConfig> Levels { get; set; } = [];
    public List<RhythmUnlockConfig> Groups { get; set; } = [];
    public List<RhythmUnlockConfig> Tracks { get; set; } = [];
    public List<RhythmSongConfig> Songs { get; set; } = [];

    public RhythmLevelConfig? Level(uint id) => Levels.Find(level => level.ID == id);
    public RhythmSongConfig? Song(uint id) => Songs.Find(song => song.ID == id);
}

public sealed class RhythmLevelConfig
{
    public uint ID { get; set; }
    public int Group { get; set; }
    public int Difficulty { get; set; }
    public List<uint> StarScoreList { get; set; } = [];
    public List<int> StarRewardIDList { get; set; } = [];

    public bool Valid => StarScoreList.Count == 3 && StarRewardIDList.Count == StarScoreList.Count &&
                         StarScoreList[0] > 0 && StarScoreList[1] > StarScoreList[0] &&
                         StarScoreList[2] > StarScoreList[1] && Difficulty is >= 1 and <= 3;
}

public sealed class RhythmUnlockConfig
{
    public int ID { get; set; }
    public int UnlockSubMissionID { get; set; }
}

public sealed class RhythmSongConfig
{
    public uint ID { get; set; }
    public int UnlockType { get; set; }
    public int UnlockTypeParam { get; set; }
    public List<int> TrackIDList { get; set; } = [];
    public List<uint> PresetIDList { get; set; } = [];
    public int SoundEffectUnlockSubMission { get; set; }
    public List<uint> SoundEffectIDList { get; set; } = [];
    public int GridCount { get; set; }
}
