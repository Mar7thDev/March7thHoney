using March7thHoney.Data.Custom;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.Alley;

/// <summary>The client's own path decoding and energy formula for a logistics line.</summary>
public static class AlleyRoute
{
    public static List<(int X, int Y)> Cells(JOMEGNGJKJK line)
    {
        List<(int X, int Y)> cells = [];
        var count = (int)Math.Min(line.CJHLDCAGKND, 1000u);
        if (count < 1) return cells;
        int x = (int)line.EBNNNMFGHBJ, y = (int)line.ANHEOHPNKKC;
        cells.Add((x, y));
        // Three bits per step, ten steps per word, the first step in the lowest bits.
        for (var i = 0; i < count - 1 && i / 10 < line.BPCADEMEGNP.Count; i++)
        {
            switch ((line.BPCADEMEGNP[i / 10] >> (i % 10 * 3)) & 7)
            {
                case 0: x--; break;
                case 1: x++; break;
                case 2: y++; break;
                case 3: y--; break;
            }

            cells.Add((x, y));
        }

        return cells;
    }

    /// <param name="buff">The active buff on a cell, or null.</param>
    public static int Energy(IReadOnlyList<(int X, int Y)> cells, int start, Func<int, int, AlleyBuffRule?> buff)
    {
        var energy = start;
        int counter = 0, extra = 0, every = 0;
        var mode = "";
        foreach (var (x, y) in cells.Skip(1))
        {
            counter++;
            switch (mode)
            {
                case "BatteryIncreaseAndExtraConsume":
                    energy -= extra;
                    break;
                case "BatteryDecreaseAndAccumlateConsume":
                    if (counter == every)
                    {
                        energy--;
                        counter = 0;
                    }

                    break;
                case "BatteryDecreaseAndExtraIncrease":
                    energy += extra - 1;
                    break;
                default:
                    energy--;
                    break;
            }

            if (buff(x, y) is not { } effect) continue;
            switch (effect.Type)
            {
                case "BatteryIncrease":
                    energy += (int)effect.Param1;
                    break;
                case "BatteryDecrease":
                    energy -= (int)effect.Param1;
                    break;
                case "BatteryIncreasePercent":
                    energy = (int)(energy * ((float)effect.Param1 + 1f) + 0.5f);
                    break;
                case "BatteryIncreaseAndExtraConsume":
                    (mode, extra, counter) = (effect.Type, (int)effect.Param2, 0);
                    energy += (int)effect.Param1;
                    break;
                case "BatteryDecreaseAndAccumlateConsume":
                    (mode, every, counter) = (effect.Type, (int)effect.Param2, 0);
                    energy -= (int)effect.Param1;
                    break;
                case "BatteryDecreaseAndExtraIncrease":
                    (mode, extra, counter) = (effect.Type, (int)effect.Param2, 0);
                    energy -= (int)effect.Param1;
                    break;
            }
        }

        return Math.Max(energy, 0);
    }
}
