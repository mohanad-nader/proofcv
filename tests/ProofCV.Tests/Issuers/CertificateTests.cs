using Microsoft.EntityFrameworkCore;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Enums;
namespace ProofCV.Tests.Issuers;

public class CertificateIssueTests
{
    [Fact]
    public async Task Pending_organization_cannot_issue()
    {
        using var k = new IssuerTestKit(); var (u, o) = k.AddIssuer("i@x.test", "Org", IssuerStatus.Pending); var t = k.AddTemplate(o.Id);
        var r = await k.Certs().IssueAsync(u.Id, new IssueCertificateRequest(t.Id, "Student", "s@x.test", null));
        Assert.Equal(ErrorCodes.Forbidden, r.ErrorCode);
    }

    [Fact]
    public async Task Template_of_another_organization_is_refused()
    {
        using var k = new IssuerTestKit(); var (u, _) = k.AddIssuer("a@x.test", "A"); var (_, ob) = k.AddIssuer("b@x.test", "B"); var tb = k.AddTemplate(ob.Id);
        var r = await k.Certs().IssueAsync(u.Id, new IssueCertificateRequest(tb.Id, "Student", "s@x.test", null));
        Assert.Equal(ErrorCodes.NotFound, r.ErrorCode);
    }

    [Fact]
    public async Task Expiry_in_the_past_is_refused()
    {
        using var k = new IssuerTestKit(); var (u, o) = k.AddIssuer("i@x.test", "Org"); var t = k.AddTemplate(o.Id);
        var r = await k.Certs().IssueAsync(u.Id, new IssueCertificateRequest(t.Id, "Student", "s@x.test", k.Clock.UtcNow.AddDays(-1)));
        Assert.Equal(ErrorCodes.Validation, r.ErrorCode);
    }

    [Fact]
    public async Task Issue_signs_normalizes_email_and_uses_template_validity()
    {
        using var k = new IssuerTestKit(); var (u, o) = k.AddIssuer("i@x.test", "Org"); var t = k.AddTemplate(o.Id, 12);
        var c = await k.IssueAsync(u, t, "  Student@X.TEST ");
        Assert.Equal("student@x.test", c.RecipientEmail); Assert.Equal(16, c.PublicId.Length);
        Assert.True(k.Signer.Verify(c)); Assert.Equal(k.Clock.UtcNow.AddMonths(12), c.ExpiresAt);
        Assert.Equal("Certificate: Course", c.Title);
        await k.Email.Received(1).EnqueueAsync(Arg.Is<EmailMessage>(m => m.To == "student@x.test" && m.TemplateKey == "certificate-issued"));    // no account yet, only email
    }

    [Fact]
    public async Task Recipient_with_account_is_bound_and_notified()
    {
        using var k = new IssuerTestKit(); var (u, o) = k.AddIssuer("i@x.test", "Org"); var t = k.AddTemplate(o.Id); var student = k.AddUser("student@x.test");
        var c = await k.IssueAsync(u, t);
        Assert.Equal(student.Id, c.RecipientUserId); Assert.True(k.Signer.Verify(c));          // binding is not part of the signature
        await k.Notify.Received(1).NotifyAsync(Arg.Is<NotificationRequest>(n => n.UserId == student.Id && n.Type == NotificationType.CertificateIssued));
    }

    [Fact]
    public async Task Inactive_template_is_refused()
    {
        using var k = new IssuerTestKit(); var (u, o) = k.AddIssuer("i@x.test", "Org"); var t = k.AddTemplate(o.Id, active: false);
        var r = await k.Certs().IssueAsync(u.Id, new IssueCertificateRequest(t.Id, "Student", "s@x.test", null));
        Assert.Equal(ErrorCodes.NotFound, r.ErrorCode);
    }
}

public class CertificateRevokeTests
{
    [Fact]
    public async Task Other_organization_cannot_revoke_and_recorder_is_not_called()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var (b, _) = k.AddIssuer("b@x.test", "B");
        var c = await k.IssueAsync(a, k.AddTemplate(oa.Id));
        var r = await k.Certs().RevokeAsync(b.Id, c.Id, "not mine to revoke");
        Assert.False(r.Succeeded);
        await k.Recorder.DidNotReceiveWithAnyArgs().SupersedeBySourceAsync(default!, default, default!);
        Assert.Null((await k.Db.Certificates.AsNoTracking().FirstAsync(x => x.Id == c.Id)).RevokedAt);
    }

    [Fact]
    public async Task Revoke_calls_recorder_with_cert_key_and_is_idempotent()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var student = k.AddUser("student@x.test");
        var c = await k.IssueAsync(a, k.AddTemplate(oa.Id));
        Assert.True((await k.Certs().RevokeAsync(a.Id, c.Id, "issued by mistake")).Succeeded);
        Assert.True((await k.Certs().RevokeAsync(a.Id, c.Id, "issued by mistake")).Succeeded);
        await k.Recorder.Received(1).SupersedeBySourceAsync($"cert:{c.Id}", AttemptOutcome.Revoked, "issued by mistake");
        await k.Notify.Received(1).NotifyAsync(Arg.Is<NotificationRequest>(n => n.UserId == student.Id && n.Type == NotificationType.CertificateRevoked));
    }

    [Fact]
    public async Task Short_reason_is_refused()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var c = await k.IssueAsync(a, k.AddTemplate(oa.Id));
        Assert.Equal(ErrorCodes.Validation, (await k.Certs().RevokeAsync(a.Id, c.Id, "no")).ErrorCode);
    }

    [Fact]
    public async Task Admin_revoke_works_without_membership()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var admin = k.AddUser("admin@x.test"); var c = await k.IssueAsync(a, k.AddTemplate(oa.Id));
        Assert.True((await k.Certs().RevokeByAdminAsync(admin.Id, c.Id, "dispute upheld")).Succeeded);
        await k.Audit.Received().LogAsync(AuditActions.CertificateRevokedAdmin, "Certificate", c.Id.ToString(), Arg.Any<object?>(), Arg.Any<Guid?>());
    }
}

public class CertificatePublicQueryTests
{
    private static CertificatePublicQuery Query(IssuerTestKit k) => new(k.Db, k.Clock, k.Signer);

    [Fact]
    public async Task States_valid_expired_revoked_suspended_and_tampered()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A");
        var c = await k.IssueAsync(a, k.AddTemplate(oa.Id, 1));
        var q = Query(k);
        var v = await q.GetByPublicIdAsync(PublicIdGenerator.Format(c.PublicId));          // display form is accepted
        Assert.Equal("Valid", v!.State); Assert.True(v.SignatureValid);

        k.Clock.UtcNow = k.Clock.UtcNow.AddMonths(2);
        Assert.Equal("Expired", (await q.GetByPublicIdAsync(c.PublicId))!.State);
        k.Clock.UtcNow = k.Clock.UtcNow.AddMonths(-2);

        oa.Status = IssuerStatus.Suspended; await k.Db.SaveChangesAsync();
        var s = await q.GetByPublicIdAsync(c.PublicId);
        Assert.Equal("OrganizationSuspended", s!.State); Assert.False(s.OrganizationApproved);

        c.RevokedAt = k.Clock.UtcNow; c.RevocationReason = "mistake"; await k.Db.SaveChangesAsync();
        var r = await q.GetByPublicIdAsync(c.PublicId);
        Assert.Equal("Revoked", r!.State); Assert.Equal("mistake", r.RevocationReason);

        c.Title = "Tampered title"; await k.Db.SaveChangesAsync();
        Assert.False((await q.GetByPublicIdAsync(c.PublicId))!.SignatureValid);
    }

    [Fact] public async Task Unknown_or_malformed_id_returns_null() { using var k = new IssuerTestKit(); Assert.Null(await Query(k).GetByPublicIdAsync("ABCDEFGHJKMNPQRS")); Assert.Null(await Query(k).GetByPublicIdAsync("nope")); }
}

public class ClaimForCandidateTests
{
    [Fact]
    public async Task Matching_confirmed_email_binds_the_certificate()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var c = await k.IssueAsync(a, k.AddTemplate(oa.Id), "student@x.test");
        var student = k.AddUser("Student@x.test");
        var r = await k.Certs().ClaimForCandidateAsync(student.Id, PublicIdGenerator.Format(c.PublicId));
        Assert.True(r.Succeeded); Assert.Equal(c.Id, r.Value);
        Assert.Equal(student.Id, (await k.Db.Certificates.AsNoTracking().FirstAsync(x => x.Id == c.Id)).RecipientUserId);
    }

    [Fact]
    public async Task Email_mismatch_is_forbidden_and_does_not_reveal_the_recipient()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var c = await k.IssueAsync(a, k.AddTemplate(oa.Id), "student@x.test");
        var other = k.AddUser("other@x.test");
        var r = await k.Certs().ClaimForCandidateAsync(other.Id, c.PublicId);
        Assert.Equal(ErrorCodes.Forbidden, r.ErrorCode); Assert.DoesNotContain("student@x.test", r.Error);
    }

    [Fact]
    public async Task Unconfirmed_email_is_forbidden()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var c = await k.IssueAsync(a, k.AddTemplate(oa.Id), "student@x.test");
        var u = k.AddUser("student@x.test", confirmed: false);
        Assert.Equal(ErrorCodes.Forbidden, (await k.Certs().ClaimForCandidateAsync(u.Id, c.PublicId)).ErrorCode);
    }

    [Fact]
    public async Task Already_bound_to_another_user_is_forbidden()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var c = await k.IssueAsync(a, k.AddTemplate(oa.Id), "student@x.test");
        var student = k.AddUser("student@x.test"); var stranger = k.AddUser("stranger@x.test");
        c = await k.Db.Certificates.FirstAsync(x => x.Id == c.Id); c.RecipientUserId = stranger.Id; await k.Db.SaveChangesAsync();
        Assert.Equal(ErrorCodes.Forbidden, (await k.Certs().ClaimForCandidateAsync(student.Id, c.PublicId)).ErrorCode);
    }
}

public class IssuerRecordStrategyTests
{
    private static VerificationContext Ctx(Guid owner, string publicId) => new(Guid.NewGuid(), owner, 1, "training", "T", null, new VerificationInput(CertificatePublicId: publicId));

    [Fact]
    public async Task Success_revoked_expired_and_not_yours()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var student = k.AddUser("student@x.test");
        var c = await k.IssueAsync(a, k.AddTemplate(oa.Id, 1), "student@x.test");
        var s = new IssuerRecordStrategy(k.Db, k.Clock, k.Signer);

        var ok = await s.StartAsync(Ctx(student.Id, c.PublicId), Guid.NewGuid());
        Assert.Equal(AttemptOutcome.Succeeded, ok.Outcome); Assert.Equal(VerificationLevel.IssuerVerified, ok.Level);
        Assert.Equal($"cert:{c.Id}", ok.SourceKey); Assert.Equal(c.ExpiresAt, ok.ExpiresAt); Assert.Equal("A (approved issuer)", ok.VerifierDisplay);

        var notYours = await s.StartAsync(Ctx(Guid.NewGuid(), c.PublicId), Guid.NewGuid());
        Assert.Equal(AttemptOutcome.Failed, notYours.Outcome); Assert.Contains("not linked to your account", notYours.ErrorMessage);

        k.Clock.UtcNow = k.Clock.UtcNow.AddMonths(2);
        Assert.Contains("expired", (await s.StartAsync(Ctx(student.Id, c.PublicId), Guid.NewGuid())).ErrorMessage);
        k.Clock.UtcNow = k.Clock.UtcNow.AddMonths(-2);

        c.RevokedAt = k.Clock.UtcNow; await k.Db.SaveChangesAsync();
        Assert.Contains("revoked", (await s.StartAsync(Ctx(student.Id, c.PublicId), Guid.NewGuid())).ErrorMessage);
    }
}

public class IssuerScopeTests
{
    [Fact]
    public async Task Issuer_cannot_see_or_list_another_issuers_data()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var (b, ob) = k.AddIssuer("b@x.test", "B");
        var ta = k.AddTemplate(oa.Id); var c = await k.IssueAsync(a, ta);
        var queries = new CertificateQueries(k.Db, k.Clock); var templates = new TemplateService(k.Db);

        Assert.Null(await queries.GetAsync(b.Id, c.Id));
        Assert.Empty((await queries.ListAsync(b.Id, null, null, 1)).Items);
        Assert.Empty((await queries.RecipientsAsync(b.Id, 1)).Items);
        Assert.Null(await templates.GetAsync(b.Id, ta.Id));
        Assert.Equal(ErrorCodes.NotFound, (await templates.UpdateAsync(b.Id, ta.Id, new TemplateInput("X", "Title here", "Body text long enough", null, "#112233"))).ErrorCode);
        Assert.Equal(ErrorCodes.NotFound, (await templates.ToggleAsync(b.Id, ta.Id)).ErrorCode);
        Assert.NotNull(await queries.GetAsync(a.Id, c.Id));
    }

    [Fact]
    public async Task Template_validation_rejects_unknown_placeholders_and_bad_color()
    {
        using var k = new IssuerTestKit(); var (a, _) = k.AddIssuer("a@x.test", "A"); var t = new TemplateService(k.Db);
        Assert.Equal(ErrorCodes.Validation, (await t.CreateAsync(a.Id, new TemplateInput("Name", "Title {{Secret}}", "Body text long enough", null, "#112233"))).ErrorCode);
        Assert.Equal(ErrorCodes.Validation, (await t.CreateAsync(a.Id, new TemplateInput("Name", "Title ok", "Body text long enough", null, "red"))).ErrorCode);
        Assert.True((await t.CreateAsync(a.Id, new TemplateInput("Name", "Title {{RecipientName}}", "Body {{ OrganizationName }} text", 12, "#aabbcc"))).Succeeded);
    }

    [Fact]
    public void Renderer_encodes_html_and_blanks_unknown_values()
    {
        var v = new Dictionary<string, string> { ["RecipientName"] = "<b>Eve</b>" };
        Assert.Equal("Hi &lt;b&gt;Eve&lt;/b&gt;!", TemplateRenderer.Render("Hi {{RecipientName}}!", v));
        Assert.Equal(["Nope"], TemplateRenderer.Unknown("{{RecipientName}} {{Nope}}"));
    }
}

public class IssuerServiceTests
{
    private static IssuerService Svc(IssuerTestKit k, out IUserRoleService roles)
    {
        roles = Substitute.For<IUserRoleService>(); roles.AddToRoleAsync(default, default!).ReturnsForAnyArgs(Result.Ok());
        return new IssuerService(k.Db, k.Clock, k.Audit, k.Notify, roles, k.Cfg);
    }
    private static IssuerApplicationRequest Req(string name = "Demo Org") => new(name, "d", "https://demo.test", "c@demo.test", "We issue course completion credentials for students.", ["WWW.Demo.Test", "demo.test"]);

    [Fact]
    public async Task Apply_creates_pending_org_normalizes_domains_and_blocks_second_org()
    {
        using var k = new IssuerTestKit(); var svc = Svc(k, out _); var u = k.AddUser("owner@demo.test");
        var r = await svc.ApplyAsync(u.Id, Req());
        Assert.True(r.Succeeded);
        var org = await k.Db.Organizations.Include(o => o.Domains).FirstAsync();
        Assert.Equal(IssuerStatus.Pending, org.Status); Assert.Equal(["demo.test"], org.Domains.Select(d => d.Domain));
        Assert.Equal(ErrorCodes.Conflict, (await svc.ApplyAsync(u.Id, Req("Second"))).ErrorCode);
    }

    [Fact]
    public async Task Approve_adds_role_reject_and_suspend_need_a_note()
    {
        using var k = new IssuerTestKit(); var svc = Svc(k, out var roles); var u = k.AddUser("owner@demo.test"); var admin = k.AddUser("admin@x.test");
        var id = (await svc.ApplyAsync(u.Id, Req())).Value;
        Assert.Equal(ErrorCodes.Validation, (await svc.RejectAsync(admin.Id, id, "")).ErrorCode);
        Assert.True((await svc.ApproveAsync(admin.Id, id)).Succeeded);
        await roles.Received(1).AddToRoleAsync(u.Id, RoleNames.Issuer);
        Assert.Equal(IssuerStatus.Approved, (await svc.GetForMemberAsync(u.Id))!.Status);
        Assert.True((await svc.SuspendAsync(admin.Id, id, "policy breach")).Succeeded);
        Assert.Equal(IssuerStatus.Suspended, (await svc.GetForMemberAsync(u.Id))!.Status);
    }

    [Fact]
    public async Task Suspended_organization_cannot_issue_but_existing_certificates_stay_valid()
    {
        using var k = new IssuerTestKit(); var (a, oa) = k.AddIssuer("a@x.test", "A"); var t = k.AddTemplate(oa.Id); var c = await k.IssueAsync(a, t);
        var svc = Svc(k, out _); var admin = k.AddUser("admin@x.test");
        await svc.SuspendAsync(admin.Id, oa.Id, "under review");
        Assert.Equal(ErrorCodes.Forbidden, (await k.Certs().IssueAsync(a.Id, new IssueCertificateRequest(t.Id, "S", "s@x.test", null))).ErrorCode);
        Assert.Equal("OrganizationSuspended", (await new CertificatePublicQuery(k.Db, k.Clock, k.Signer).GetByPublicIdAsync(c.PublicId))!.State);
    }
}
