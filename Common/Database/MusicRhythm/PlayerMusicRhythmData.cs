using MemoryPack;

namespace March7thHoney.Database.MusicRhythm;

[DbTable("PlayerMusicRhythm")]
public sealed class PlayerMusicRhythmData : BaseDatabaseDataHelper
{
    public Dictionary<uint, RhythmLevelRecord> Levels { get; set; } = [];
    public Dictionary<uint, RhythmEditorSettings> Settings { get; set; } = [];
    public uint SelectedSongId { get; set; }
}

[MemoryPackable]
public sealed partial class RhythmLevelRecord
{
    public uint BestScore { get; set; }
    public uint Stars { get; set; }
    public bool FullCombo { get; set; }
}

[MemoryPackable]
public sealed partial class RhythmEditorSettings
{
    public uint PresetId { get; set; }
    public List<uint> TrackMasks { get; set; } = [];
    public List<uint> Effects { get; set; } = [];
}
