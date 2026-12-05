namespace SIMS.Tests.Fakes.Observer;

internal sealed class ObserverTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public ObserverTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan duration) => _now += duration;
}
