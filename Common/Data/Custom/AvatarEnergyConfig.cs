using March7thHoney.Proto;

namespace March7thHoney.Data.Custom;

/// <summary>Player saves store a ratio, while ordinary lineup and battle bars use thousandths of one SP.</summary>
public sealed class AvatarEnergyConfig
{
    public Dictionary<int, double> MaxEnergy { get; set; } = [];
    public HashSet<int> SpecialEnergyAvatarIds { get; set; } = [];

    private double? Maximum(int avatarId) =>
        !SpecialEnergyAvatarIds.Contains(avatarId) && MaxEnergy.TryGetValue(avatarId, out var max) &&
        max is >= 1 and <= uint.MaxValue / 1000d ? max : null;

    public SpBarInfo ToSpBar(int avatarId, int ratio, bool normalized = false)
    {
        var max = !normalized && Maximum(avatarId) is double energy ? (uint)Math.Round(energy * 1000) : 10000u;
        return new SpBarInfo
        {
            CurSp = (uint)((long)Math.Clamp(ratio, 0, 10000) * max / 10000),
            MaxSp = max
        };
    }

    public int FromBattleResult(int avatarId, double remaining, double maximum)
    {
        if (!double.IsFinite(remaining) || remaining <= 0) return 0;
        if (!double.IsFinite(maximum) || maximum <= 0) maximum = Maximum(avatarId) ?? 100;
        return (int)Math.Round(Math.Min(remaining / maximum, 1) * 10000);
    }
}
