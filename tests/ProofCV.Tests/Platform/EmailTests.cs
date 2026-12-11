using Microsoft.Extensions.Logging.Abstractions;
using ProofCV.Infrastructure.Email;

namespace ProofCV.Tests.Platform;

public class EmailTemplateRendererTests
{
    private readonly EmailTemplateRenderer _r = new();

    [Fact]
    public void Render_FillsAndHtmlEncodes()
    {
        var m = _r.Render("a@x.test", null, "confirm-email", new Dictionary<string, string> { ["DisplayName"] = "<b>Sam</b>", ["Link"] = "https://localhost/c?a=1&b=2" });
        Assert.Contains("&lt;b&gt;Sam&lt;/b&gt;", m.Html); Assert.DoesNotContain("<b>Sam</b>", m.Html);
        Assert.Equal("Confirm your ProofCV account", m.Subject); Assert.Contains("Confirm email", m.Text);
    }

    [Fact] public void Render_ThrowsOnMissingPlaceholder() =>
        Assert.Throws<InvalidOperationException>(() => _r.Render("a@x.test", null, "confirm-email", new Dictionary<string, string> { ["DisplayName"] = "Sam" }));

    [Fact] public void Render_RejectsNonHttpLink() =>
        Assert.Throws<InvalidOperationException>(() => _r.Render("a@x.test", null, "confirm-email", new Dictionary<string, string> { ["DisplayName"] = "Sam", ["Link"] = "javascript:alert(1)" }));
}

public class EmailDispatcherTests
{
    private sealed class FailingTransport : ISmtpTransport { public int Calls; public Task SendAsync(RenderedEmail e, CancellationToken ct = default) { Calls++; throw new IOException("smtp down"); } }
    private sealed class CountingTransport : ISmtpTransport { public int Calls; public Task SendAsync(RenderedEmail e, CancellationToken ct = default) { Interlocked.Increment(ref Calls); return Task.CompletedTask; } }

    private static async Task Seed(TestDb db)
    {
        using var ctx = db.NewContext();
        await new OutboxEmailSender(ctx, db.Clock).EnqueueAsync(new EmailMessage("a@x.test", "A", "confirm-email",
            new Dictionary<string, string> { ["DisplayName"] = "A", ["Link"] = "https://localhost/x" }));
    }

    [Fact]
    public async Task RetrySchedule_1_5_30_120_then_Failed()
    {
        using var db = new TestDb(); await Seed(db);
        var transport = new FailingTransport();
        foreach (var (attempt, minutes) in new[] { (1, 1), (2, 5), (3, 30), (4, 120) })
        {
            using var ctx = db.NewContext();
            await new EmailDispatcher(ctx, db.Clock, new EmailTemplateRenderer(), transport, NullLogger<EmailDispatcher>.Instance).DispatchBatchAsync(default);
            var row = await db.NewContext().EmailOutbox.AsNoTracking().SingleAsync();
            Assert.Equal(attempt, row.Attempts); Assert.Equal(EmailStatus.Pending, row.Status);
            Assert.Equal(db.Clock.UtcNow.AddMinutes(minutes), row.NextAttemptAt);
            db.Clock.UtcNow = row.NextAttemptAt;
        }
        using (var ctx = db.NewContext())
            await new EmailDispatcher(ctx, db.Clock, new EmailTemplateRenderer(), transport, NullLogger<EmailDispatcher>.Instance).DispatchBatchAsync(default);
        var last = await db.NewContext().EmailOutbox.AsNoTracking().SingleAsync();
        Assert.Equal(EmailStatus.Failed, last.Status); Assert.Equal(5, last.Attempts);
    }

    [Fact]
    public async Task SecondDispatcher_DoesNotSendAgain_WhileRowIsLocked()
    {
        using var db = new TestDb(); await Seed(db);
        var transport = new CountingTransport();
        using var c1 = db.NewContext(); using var c2 = db.NewContext();
        var d1 = new EmailDispatcher(c1, db.Clock, new EmailTemplateRenderer(), transport, NullLogger<EmailDispatcher>.Instance);
        var d2 = new EmailDispatcher(c2, db.Clock, new EmailTemplateRenderer(), transport, NullLogger<EmailDispatcher>.Instance);
        await d1.DispatchBatchAsync(default); await d2.DispatchBatchAsync(default);
        Assert.Equal(1, transport.Calls);
        Assert.Equal(EmailStatus.Sent, (await db.NewContext().EmailOutbox.AsNoTracking().SingleAsync()).Status);
    }
}
