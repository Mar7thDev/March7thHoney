namespace March7thHoney.Data.Custom;

/// <summary>
/// Numeric part of ContentPackageConfig's EarlyAccessCondition and ReleaseCondition. A package is released
/// once the story and its parent packages are complete. Before then it can be offered at the indicated level.
/// </summary>
public sealed class ContentAccessRule
{
    public int Level { get; set; }
    public int[] ReleaseMissions { get; set; } = [];
    public int[] ParentPackages { get; set; } = [];
    public int[] Prerequisites { get; set; } = [];
}
