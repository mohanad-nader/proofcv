using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Platform;
using ProofCV.Domain.Entities.Profiles;
using ProofCV.Domain.Enums;
using ProofCV.Tests.Profiles;
using Xunit;

namespace ProofCV.Tests.Recruiting;

public class ContactRequestTests
{
    private sealed class Ctx : IDisposable
    {
        public ProfilesTestEnv Env = new(); public ContactRequestService Svc; public INotificationService Notify = Substitute.For<INotificationService>();
        public ApplicationUser Recruiter, Candidate;
        public Ctx(int dailyCap = 10)
        {
            var policy = Substitute.For<IPlatformPolicy>(); policy.GetAsync().Returns(new PolicyValues(MaxContactRequestsPerDay: dailyCap));
            var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicBaseUrl"] = "https://pcv.test" }).Build();
            Svc = new ContactRequestService(Env.Db, Env.Clock, policy, Notify, Substitute.For<IAuditLogger>(), cfg);
            Recruiter = Env.AddUser("Rita Recruiter"); Candidate = Env.AddUser("Carl Candidate");
            Env.Db.RecruiterProfiles.Add(new RecruiterProfile { UserId = Recruiter.Id, CompanyName = "Acme" });
            Env.AddProfile(Candidate, slug: "carl-one"); Env.Db.SaveChanges();
        }
        public Task<Result<Guid>> Send(string subject = "Hello there", string message = "We would like to talk about a role with you.") => Svc.SendAsync(Recruiter.Id, Candidate.Id, subject, message);
        public void Dispose() => Env.Dispose();
    }

    [Fact]
    public async Task Send_creates_pending_request_and_notifies_the_candidate()
    {
        using var c = new Ctx(); var r = await c.Send();
        Assert.True(r.Succeeded);
        var row = await c.Env.Db.ContactRequests.AsNoTracking().SingleAsync();
        Assert.Equal(ContactRequestStatus.Pending, row.Status); Assert.Null(row.SharedEmail);
        await c.Notify.Received(1).NotifyAsync(Arg.Is<NotificationRequest>(n => n.UserId == c.Candidate.Id && n.Type == NotificationType.ContactRequestReceived && n.EmailTemplate == "contact-request"));
    }

    [Theory]
    [InlineData("ab", "We would like to talk about a role with you.")]
    [InlineData("Hello there", "too short")]
    public async Task Send_validates_lengths(string subject, string message) => Assert.Equal(ErrorCodes.Validation, (await new Ctx().Send(subject, message)).ErrorCode);

    [Fact]
    public async Task Send_requires_company_profile()
    {
        using var c = new Ctx(); c.Env.Db.RecruiterProfiles.RemoveRange(c.Env.Db.RecruiterProfiles); c.Env.Db.SaveChanges();
        Assert.Equal(ErrorCodes.Forbidden, (await c.Send()).ErrorCode);
    }

    [Fact]
    public async Task Send_to_private_or_suspended_candidate_is_not_found()
    {
        using var c = new Ctx(); (await c.Env.Db.Profiles.FirstAsync()).IsPublic = false; c.Env.Db.SaveChanges();
        Assert.Equal(ErrorCodes.NotFound, (await c.Send()).ErrorCode);
    }

    [Fact]
    public async Task Duplicate_pending_is_blocked()
    {
        using var c = new Ctx(); Assert.True((await c.Send()).Succeeded);
        Assert.Equal(ErrorCodes.Conflict, (await c.Send()).ErrorCode);
    }

    [Fact]
    public async Task Cooldown_of_30_days_after_reject()
    {
        using var c = new Ctx(); var id = (await c.Send()).Value;
        Assert.True((await c.Svc.RespondAsync(c.Candidate.Id, id, false)).Succeeded);
        c.Env.Clock.UtcNow = c.Env.Clock.UtcNow.AddDays(29);
        Assert.Equal(ErrorCodes.Conflict, (await c.Send()).ErrorCode);
        c.Env.Clock.UtcNow = c.Env.Clock.UtcNow.AddDays(2);
        Assert.True((await c.Send()).Succeeded);
    }

    [Fact]
    public async Task Daily_cap_is_enforced()
    {
        using var c = new Ctx(dailyCap: 2);
        for (var i = 0; i < 2; i++)
        {
            var other = c.Env.AddUser(); c.Env.AddProfile(other);
            Assert.True((await c.Svc.SendAsync(c.Recruiter.Id, other.Id, "Hello there", "We would like to talk about a role with you.")).Succeeded);
        }
        Assert.Equal(ErrorCodes.RateLimited, (await c.Send()).ErrorCode);
        c.Env.Clock.UtcNow = c.Env.Clock.UtcNow.AddHours(25);
        Assert.True((await c.Send()).Succeeded);
    }

    [Fact]
    public async Task Accept_snapshots_the_email_and_reject_keeps_it_hidden()
    {
        using var c = new Ctx(); var id = (await c.Send()).Value;
        Assert.True((await c.Svc.RespondAsync(c.Candidate.Id, id, true)).Succeeded);
        var accepted = await c.Env.Db.ContactRequests.AsNoTracking().SingleAsync();
        Assert.Equal(ContactRequestStatus.Accepted, accepted.Status); Assert.Equal(c.Candidate.Email!.ToLowerInvariant(), accepted.SharedEmail);

        var other = c.Env.AddUser(); c.Env.AddProfile(other);
        var id2 = (await c.Svc.SendAsync(c.Recruiter.Id, other.Id, "Hello there", "We would like to talk about a role with you.")).Value;
        Assert.True((await c.Svc.RespondAsync(other.Id, id2, false)).Succeeded);
        Assert.Null((await c.Env.Db.ContactRequests.AsNoTracking().SingleAsync(x => x.Id == id2)).SharedEmail);
    }

    [Fact]
    public async Task Wrong_candidate_cannot_respond()
    {
        using var c = new Ctx(); var id = (await c.Send()).Value; var intruder = c.Env.AddUser("Intruder");
        var r = await c.Svc.RespondAsync(intruder.Id, id, true);
        Assert.Equal(ErrorCodes.NotFound, r.ErrorCode);
        Assert.Equal(ContactRequestStatus.Pending, (await c.Env.Db.ContactRequests.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Second_response_fails_and_expired_requests_cannot_be_answered()
    {
        using var c = new Ctx(); var id = (await c.Send()).Value;
        Assert.True((await c.Svc.RespondAsync(c.Candidate.Id, id, true)).Succeeded);
        Assert.Equal(ErrorCodes.Conflict, (await c.Svc.RespondAsync(c.Candidate.Id, id, false)).ErrorCode);

        var other = c.Env.AddUser(); c.Env.AddProfile(other);
        var id2 = (await c.Svc.SendAsync(c.Recruiter.Id, other.Id, "Hello there", "We would like to talk about a role with you.")).Value;
        c.Env.Clock.UtcNow = c.Env.Clock.UtcNow.AddDays(31);
        Assert.Equal(ErrorCodes.Conflict, (await c.Svc.RespondAsync(other.Id, id2, true)).ErrorCode);
    }

    [Fact]
    public async Task Only_the_sender_can_withdraw_and_only_while_pending()
    {
        using var c = new Ctx(); var id = (await c.Send()).Value;
        Assert.Equal(ErrorCodes.NotFound, (await c.Svc.WithdrawAsync(c.Env.AddUser().Id, id)).ErrorCode);
        Assert.True((await c.Svc.WithdrawAsync(c.Recruiter.Id, id)).Succeeded);
        Assert.Equal(ErrorCodes.Conflict, (await c.Svc.WithdrawAsync(c.Recruiter.Id, id)).ErrorCode);
    }

    [Fact]
    public async Task Outbox_hides_email_until_accepted()
    {
        using var c = new Ctx(); var id = (await c.Send()).Value; var q = new ContactRequestQueries(c.Env.Db);
        Assert.Null((await q.OutboxAsync(c.Recruiter.Id, 1)).Items[0].SharedEmail);
        await c.Svc.RespondAsync(c.Candidate.Id, id, true);
        Assert.NotNull((await q.OutboxAsync(c.Recruiter.Id, 1)).Items[0].SharedEmail);
        Assert.Empty((await q.InboxAsync(c.Recruiter.Id, 1)).Items);                 // inbox is addressed-to-me only
    }
}
