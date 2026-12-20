namespace DroneAid.Barcelona.Api.IntegrationTests;

/// <summary>A clock that only moves when the test says so.</summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => now;

    public void Advance(TimeSpan time) => now += time;
}
