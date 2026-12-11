namespace ProofCV.Tests.TestSupport;

public sealed class FakeClock(DateTime? start = null) : IClock
{
    public DateTime UtcNow { get; set; } = start ?? new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    public void Advance(TimeSpan by) => UtcNow += by;
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; }
    public string? Email { get; set; }
    public string? IpAddress { get; set; } = "203.0.113.7";
    public bool IsAuthenticated => UserId is not null;
    public HashSet<string> Roles { get; } = [];
    public bool IsInRole(string role) => Roles.Contains(role);
}
