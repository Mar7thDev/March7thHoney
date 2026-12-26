using MemoryPack;

namespace March7thHoney.Database.SwordTraining;

[DbTable("PlayerSwordTraining")]
public sealed class PlayerSwordTrainingData : BaseDatabaseDataHelper
{
    public SwordTrainingRecord Record { get; set; } = new();
}

[MemoryPackable]
public partial class SwordTrainingRecord
{
    public SwordRun? Run { get; set; }
    public SwordRun? Checkpoint { get; set; }
    public Dictionary<int, SwordRun> Resumable { get; set; } = [];
    public List<int> FinishedLines { get; set; } = [];
    public List<int> FinishedStories { get; set; } = [];
    public List<int> Endings { get; set; } = [];
    public List<int> Learned { get; set; } = [];
    public int MaxDay { get; set; }
    public bool Viewed { get; set; }
}

[MemoryPackable]
public partial class SwordRun
{
    public int Line { get; set; }
    public int Day { get; set; } = 1;
    public int[] Status { get; set; } = [];
    public int Mood { get; set; } = 100;
    public int MoodLimit { get; set; } = 100;
    public int[] Levels { get; set; } = [1, 1, 1, 1];
    public List<int> Skills { get; set; } = [];
    public List<int> Stories { get; set; } = [];
    public int Trace { get; set; }
    public int[] Offered { get; set; } = [];
    public int[] Selected { get; set; } = [];
    public int[] Plan { get; set; } = [];
    public int[] DayStart { get; set; } = [];
    public int Phase { get; set; }
    public int EventId { get; set; }
    public int Story { get; set; }
    public bool ExamFinished { get; set; }
    public bool ExamWon { get; set; }
    public bool ChoosingEnding { get; set; }
    public int EndingStory { get; set; }
}
