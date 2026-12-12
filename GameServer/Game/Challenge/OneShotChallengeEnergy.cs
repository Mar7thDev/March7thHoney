namespace March7thHoney.GameServer.Game.Challenge;

/// <summary>Only a successful entry consumes the pending command. Identity distinguishes equal requests.</summary>
public sealed class OneShotChallengeEnergy
{
    public sealed record Request(int Energy);
    private static readonly Request Default = new(5000);
    private Request _pending = Default;

    public void Arm(int energy)
    {
        if (energy is not (6000 or 7500 or 10000)) throw new ArgumentOutOfRangeException(nameof(energy));
        Interlocked.Exchange(ref _pending, new Request(energy));
    }

    public Request Peek() => Volatile.Read(ref _pending);
    public void Commit(Request request) => Interlocked.CompareExchange(ref _pending, Default, request);
}
