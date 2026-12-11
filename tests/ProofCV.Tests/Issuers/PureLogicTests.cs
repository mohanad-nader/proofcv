using ProofCV.Application.Certificates;
using ProofCV.Application.Integrations;
using ProofCV.Domain.Entities.Issuers;
using CodeforcesChallenge = ProofCV.Application.Integrations.CodeforcesChallenge;
namespace ProofCV.Tests.Issuers;

public class PublicIdGeneratorTests
{
    [Fact] public void Create_has_16_chars_from_the_alphabet() { var id = PublicIdGenerator.Create(); Assert.Equal(16, id.Length); Assert.All(id, c => Assert.Contains(c, "0123456789ABCDEFGHJKMNPQRSTVWXYZ")); }
    [Fact] public void Create_is_unique_over_10000_calls() => Assert.Equal(10_000, Enumerable.Range(0, 10_000).Select(_ => PublicIdGenerator.Create()).Distinct().Count());
    [Fact] public void Normalize_accepts_display_form() => Assert.Equal("ABCDEFGHJKMNPQRS", PublicIdGenerator.Normalize("pcv-abcd-efgh-jkmn-pqrs"));
    [Fact] public void Normalize_accepts_plain_id() => Assert.Equal("ABCDEFGH12345678", PublicIdGenerator.Normalize("abcdefgh12345678"));
    [Fact] public void Normalize_rejects_letter_u() => Assert.Null(PublicIdGenerator.Normalize("ABCDEFGHJKMNPQRU"));
    [Fact] public void Normalize_rejects_wrong_length_and_empty() { Assert.Null(PublicIdGenerator.Normalize("ABC")); Assert.Null(PublicIdGenerator.Normalize("")); Assert.Null(PublicIdGenerator.Normalize(null)); }
    [Fact] public void Format_round_trips() { var id = PublicIdGenerator.Create(); Assert.Equal(id, PublicIdGenerator.Normalize(PublicIdGenerator.Format(id))); }
}

public class CertificateSignerTests
{
    private static CertificateSigner Signer() => new(new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Certificates:SigningKey"] = "k-k-k-k-k-k-k-k" }).Build());
    private static Certificate Cert() => new()
    {
        PublicId = "ABCDEFGHJKMNPQRS", OrganizationId = Guid.NewGuid(), RecipientEmail = "a@b.test", Title = "Title | with pipe",
        IssuedAt = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), ExpiresAt = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc)
    };

    [Fact] public void Sign_then_verify_is_true_and_pipe_in_title_is_fine() { var s = Signer(); var c = Cert(); c.Signature = s.Sign(c); Assert.True(s.Verify(c)); }
    [Fact] public void Changed_title_email_expiry_org_or_id_fails()
    {
        var s = Signer();
        foreach (var tamper in new Action<Certificate>[]
        { c => c.Title = "Other", c => c.RecipientEmail = "x@y.test", c => c.ExpiresAt = c.ExpiresAt!.Value.AddDays(1), c => c.OrganizationId = Guid.NewGuid(), c => c.PublicId = "ZZZZZZZZZZZZZZZZ" })
        { var c = Cert(); c.Signature = s.Sign(c); tamper(c); Assert.False(s.Verify(c)); }
    }
    [Fact] public void Missing_signature_fails() { var s = Signer(); Assert.False(s.Verify(Cert())); }
}

public class CodeforcesChallengeTests
{
    private static readonly DateTime Start = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private static long Ts(DateTime d) => new DateTimeOffset(d).ToUnixTimeSeconds();
    private static CfSubmission Sub(long id = 1, int contest = 4, string index = "A", string verdict = "COMPILATION_ERROR", DateTime? at = null) => new(id, contest, index, verdict, Ts(at ?? Start.AddMinutes(5)));
    private static CfSubmission? Find(CfSubmission s, Func<long, bool>? used = null) => CodeforcesChallenge.Find([s], "4A", Start, Start.AddMinutes(20), used ?? (_ => false));

    [Fact] public void Matching_submission_is_returned() => Assert.NotNull(Find(Sub()));
    [Fact] public void Wrong_verdict_is_rejected() { Assert.Null(Find(Sub(verdict: "OK"))); Assert.Null(Find(Sub(verdict: "WRONG_ANSWER"))); }
    [Fact] public void Wrong_contest_or_index_is_rejected() { Assert.Null(Find(Sub(contest: 5))); Assert.Null(Find(Sub(index: "B"))); }
    [Fact] public void Window_edges() { Assert.Null(Find(Sub(at: Start.AddSeconds(-31)))); Assert.NotNull(Find(Sub(at: Start.AddSeconds(-29)))); Assert.Null(Find(Sub(at: Start.AddMinutes(20).AddSeconds(1)))); }
    [Fact] public void Used_submission_is_rejected() => Assert.Null(Find(Sub(id: 77), id => id == 77));
    [Fact] public void Lower_case_index_matches() => Assert.NotNull(Find(Sub(index: "a")));
    [Theory] [InlineData("4A")] [InlineData("1700B2")] public void ParseKey_valid(string key) => Assert.NotNull(CodeforcesChallenge.ParseKey(key));
    [Theory] [InlineData("A4")] [InlineData("")] [InlineData("123456A")] public void ParseKey_invalid(string key) => Assert.Null(CodeforcesChallenge.ParseKey(key));
}
