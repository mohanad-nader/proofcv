using ProofCV.Application.Platform;
using Microsoft.Extensions.Logging.Abstractions;

namespace ProofCV.Tests.Platform;

public class AuditLoggerTests
{
    [Fact]
    public async Task WritesRow_WithActorFromCurrentUser()
    {
        using var db = new TestDb(); using var ctx = db.NewContext();
        var actor = Guid.NewGuid();
        var cur = new FakeCurrentUser { UserId = actor, Email = "a@x.test" };
        var logger = new AuditLogger(ctx, cur, db.Clock, NullLogger<AuditLogger>.Instance);

        await logger.LogAsync(AuditActions.PolicyUpdated, "PlatformSetting", "policy", new { a = 1 });

        var row = await ctx.AuditLogEntries.AsNoTracking().SingleAsync();
        Assert.Equal(actor, row.ActorUserId); Assert.Equal("a@x.test", row.ActorEmail);
        Assert.Equal("policy.updated", row.Action); Assert.Equal(db.Clock.UtcNow, row.OccurredAt); Assert.Equal("203.0.113.7", row.IpAddress);
    }

    [Fact]
    public async Task TruncatesMetadata_To4000Chars()
    {
        using var db = new TestDb(); using var ctx = db.NewContext();
        var logger = new AuditLogger(ctx, new FakeCurrentUser(), db.Clock, NullLogger<AuditLogger>.Instance);
        await logger.LogAsync("x.y", "T", "1", new { big = new string('z', 10_000) });
        Assert.Equal(AuditLogger.MaxMetadataChars, (await ctx.AuditLogEntries.AsNoTracking().SingleAsync()).MetadataJson!.Length);
    }

    [Fact]
    public async Task NeverThrows_WhenTheWriteFails()
    {
        using var db = new TestDb(); var ctx = db.NewContext();
        var logger = new AuditLogger(ctx, new FakeCurrentUser(), db.Clock, NullLogger<AuditLogger>.Instance);
        ctx.Dispose();                                          // saving on a disposed context throws inside the logger
        await logger.LogAsync("x.y", "T", "1");                  // must swallow
    }
}
