using March7thHoney.Util;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Floors with the GroupCarrier feature move whole groups together (the ships of floor 20602001 and its
///     Forgotten Hall copy 30150003). The client shifts its own groups by the current formation but takes every
///     position of the server as a world position, so the server has to apply the same shift.
/// </summary>
public sealed class GroupCarrierConfig
{
    public Dictionary<int, FloorGroupCarriers> Floors { get; set; } = [];
}

public sealed class FloorGroupCarriers
{
    /// <summary>The floor saved value whose number selects the formation.</summary>
    public string SavedValue { get; set; } = "";

    public List<GroupCarrier> Carriers { get; set; } = [];

    /// <summary>Where the carrier of a group stands, or null for a group that no carrier moves.</summary>
    public CarrierPose? Find(int groupId, int formation) =>
        Carriers.Find(carrier => carrier.Groups.Contains(groupId))?.Formations.ElementAtOrDefault(formation);
}

public sealed class GroupCarrier
{
    public List<int> Groups { get; set; } = [];
    public List<CarrierPose> Formations { get; set; } = [];
}

public sealed class CarrierPose
{
    private const int FullTurn = 360_000;

    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double Turn { get; set; }

    public Position ToWorld(Position local)
    {
        var (sin, cos) = Math.SinCos(Turn * Math.PI / 180);
        return new Position(
            (int)Math.Round(local.X * cos + local.Z * sin + X * 1000),
            (int)Math.Round(local.Y + Y * 1000),
            (int)Math.Round(local.Z * cos - local.X * sin + Z * 1000));
    }

    public Position ToLocal(Position world)
    {
        var (sin, cos) = Math.SinCos(Turn * Math.PI / 180);
        var x = world.X - X * 1000;
        var z = world.Z - Z * 1000;
        return new Position(
            (int)Math.Round(x * cos - z * sin),
            (int)Math.Round(world.Y - Y * 1000),
            (int)Math.Round(z * cos + x * sin));
    }

    public Position TurnToWorld(Position local) => Turned(local, Turn);

    public Position TurnToLocal(Position world) => Turned(world, -Turn);

    private static Position Turned(Position rotation, double degrees)
    {
        if (degrees == 0) return new Position(rotation);
        var angle = (rotation.Y + (int)Math.Round(degrees * 1000)) % FullTurn;
        return new Position(rotation.X, angle < 0 ? angle + FullTurn : angle, rotation.Z);
    }
}
