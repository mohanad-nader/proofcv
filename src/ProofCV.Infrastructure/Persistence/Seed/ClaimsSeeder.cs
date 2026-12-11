using Microsoft.Extensions.DependencyInjection;

namespace ProofCV.Infrastructure.Persistence.Seed;

// ======[ ClaimsSeeder ]=========  order 20: claim types, score weights, certificate providers, trusted email domains. Adds what is missing, never overwrites admin edits.
public sealed class ClaimsSeeder : IModuleSeeder
{
    public int Order => 20;

    private const VerificationMethod Link = VerificationMethod.LinkCheck, Mail = VerificationMethod.Email, Ref = VerificationMethod.Referee,
        Api = VerificationMethod.ExternalApi, Issuer = VerificationMethod.IssuerRecord, Self = VerificationMethod.SelfClaimed;

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<IAppDbContext>(); var clock = sp.GetRequiredService<IClock>(); var now = clock.UtcNow;

        // ======[ Claim types ]=========
        var types = new (string Key, string Name, string Icon, VerificationMethod Methods, string Schema)[]
        {
            ("education", "Education", "mortarboard", Self | Mail | Ref | Issuer | Link, """[{"key":"degree","label":"Degree","type":"text","required":true,"max":120},{"key":"field","label":"Field of study","type":"text","max":120}]"""),
            ("training", "Training and courses", "journal-check", Self | Link | Ref | Issuer, """[{"key":"provider","label":"Provider","type":"text","max":120},{"key":"courseUrl","label":"Course link","type":"url"},{"key":"certificateUrl","label":"Certificate link","type":"url"},{"key":"hours","label":"Hours","type":"number"}]"""),
            ("employment", "Employment", "briefcase", Self | Mail | Ref, """[{"key":"jobTitle","label":"Job title","type":"text","required":true,"max":120},{"key":"employmentType","label":"Type","type":"select","options":["Full-time","Part-time","Internship","Freelance","Volunteer"]},{"key":"location","label":"Location","type":"text","max":120}]"""),
            ("project", "Project", "code-square", Self | Link | Ref | Api, """[{"key":"repoUrl","label":"Repository link","type":"url"},{"key":"liveUrl","label":"Live link","type":"url"},{"key":"role","label":"Your role","type":"text","max":120}]"""),
            ("skill", "Skill", "lightning-charge", Self | Ref | Api, """[{"key":"proficiency","label":"Proficiency","type":"select","options":["Beginner","Intermediate","Advanced","Expert"]},{"key":"years","label":"Years of experience","type":"number"}]"""),
            ("achievement", "Achievement", "trophy", Self | Link | Ref | Issuer, """[{"key":"awardedBy","label":"Awarded by","type":"text","max":120},{"key":"url","label":"Link","type":"url"}]"""),
            ("competitive", "Competitive programming", "flag", Self | Api | Ref | Link, """[{"key":"platform","label":"Platform","type":"select","options":["Codeforces","Other"]},{"key":"handle","label":"Handle","type":"text","max":60},{"key":"claimedRating","label":"Claimed rating","type":"number"}]""")
        };
        var existingTypes = await db.ClaimTypes.Select(t => t.Key).ToListAsync(ct);
        var order = 0;
        foreach (var t in types)
        {
            order++;
            if (!existingTypes.Contains(t.Key)) db.ClaimTypes.Add(new ClaimType { Key = t.Key, DisplayName = t.Name, Icon = t.Icon, AllowedMethods = t.Methods, FieldSchemaJson = t.Schema, SortOrder = order, IsActive = true });
        }

        // ======[ Score weights, version 1 ]=========
        var existingLevels = await db.ScoreWeights.Select(w => w.Level).ToListAsync(ct);
        var seedWeights = new (VerificationLevel L, int P, int C)[]
        {
            (VerificationLevel.IssuerVerified, 12, 5), (VerificationLevel.AccountApiVerified, 8, 3), (VerificationLevel.RefereeConfirmed, 5, 4),
            (VerificationLevel.EmailVerified, 4, 2), (VerificationLevel.LinkChecked, 2, 4), (VerificationLevel.SelfClaimed, 0, 0)
        };
        foreach (var w in seedWeights)
            if (!existingLevels.Contains(w.L)) db.ScoreWeights.Add(new ScoreWeight { Level = w.L, Points = w.P, Cap = w.C, Version = 1, UpdatedAt = now });

        // ======[ Certificate providers ]=========
        var providerDomains = await db.KnownCertificateProviders.Select(p => p.Domain).ToListAsync(ct);
        foreach (var (name, domain) in new[] { ("Udemy", "udemy.com"), ("Coursera", "coursera.org"), ("edX", "edx.org"), ("Credly", "credly.com"), ("Microsoft Learn", "learn.microsoft.com"),
                     ("LinkedIn Learning", "linkedin.com"), ("freeCodeCamp", "freecodecamp.org"), ("Udacity", "udacity.com"), ("Google Cloud Skills Boost", "cloudskillsboost.google"), ("GitHub", "github.com") })
            if (!providerDomains.Contains(domain)) db.KnownCertificateProviders.Add(new KnownCertificateProvider { Name = name, Domain = domain, Notes = "Seeded" });

        // ======[ Trusted email domains ]=========
        var mailDomains = await db.TrustedEmailDomains.Select(d => d.Domain).ToListAsync(ct);
        foreach (var (domain, name, kind) in new[] {
                     ("alexu.edu.eg", "Alexandria University", EmailDomainKind.Academic), ("cu.edu.eg", "Cairo University", EmailDomainKind.Academic),
                     ("asu.edu.eg", "Ain Shams University", EmailDomainKind.Academic), ("mans.edu.eg", "Mansoura University", EmailDomainKind.Academic),
                     ("aucegypt.edu", "The American University in Cairo", EmailDomainKind.Academic), ("guc.edu.eg", "German University in Cairo", EmailDomainKind.Academic),
                     ("stanford.edu", "Stanford University", EmailDomainKind.Academic), ("mit.edu", "Massachusetts Institute of Technology", EmailDomainKind.Academic) })
            if (!mailDomains.Contains(domain)) db.TrustedEmailDomains.Add(new TrustedEmailDomain { Domain = domain, InstitutionName = name, Kind = kind });

        await db.SaveChangesAsync(ct);
    }
}
