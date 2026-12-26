namespace March7thHoney.Enums.Activity;

/// <summary>Persistent wait states of a Clockie script. Their protocol representation is a oneof.</summary>
public enum ClockParkPhaseEnum
{
    SelectChapter = 1,
    Story = 2,
    Dice = 3,
    Check = 4,
    Branch = 5,
    Movie = 6,
    Shooting = 7,
    Lottery = 8
}
