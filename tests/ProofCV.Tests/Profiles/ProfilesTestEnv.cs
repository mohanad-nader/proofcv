using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Entities.Claims;
using ProofCV.Domain.Entities.Platform;
using ProofCV.Domain.Entities.Profiles;
using ProofCV.Domain.Enums;
using ProofCV.Infrastructure.Persistence;

namespace ProofCV.Tests.Profiles;

public sealed class TestClock : IClock { public DateTime UtcNow { get; set; } = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc); }

// ======[ Local SQLite host so D tests do not depend on other agents' test helpers ]=========
public sealed class ProfilesTestEnv : IDisposable
{
    private readonly SqliteConnection _conn;
    public AppDbContext Db { get; }
    public TestClock Clock { get; } = new();
    private int _n;

    public ProfilesTestEnv()
    {
        _conn = new SqliteConnection("DataSource=:memory:"); _conn.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options, Clock);
        Db.Database.EnsureCreated();
    }

    public ApplicationUser AddUser(string name = "Test User", AccountStatus status = AccountStatus.Active)
    {
        var n = ++_n;
        var u = new ApplicationUser { UserName = $"u{n}@test.local", NormalizedUserName = $"U{n}@TEST.LOCAL", Email = $"u{n}@test.local", NormalizedEmail = $"U{n}@TEST.LOCAL", DisplayName = name, Status = status };
        Db.Users.Add(u); Db.SaveChanges();
        return u;
    }

    public Profile AddProfile(ApplicationUser u, bool isPublic = true, string? headline = "Developer", string? slug = null)
    {
        var p = new Profile { UserId = u.Id, Slug = slug ?? $"user-{Guid.NewGuid():N}"[..14], IsPublic = isPublic, Headline = headline };
        Db.Profiles.Add(p); Db.SaveChanges();
        return p;
    }

    public Claim AddClaim(ApplicationUser owner, string typeKey, bool isPublic, bool archived, ClaimStatus status, VerificationLevel level, params string[] skills)
    {
        var type = Db.ClaimTypes.FirstOrDefault(t => t.Key == typeKey);
        if (type is null) { type = new ClaimType { Key = typeKey, DisplayName = typeKey, Icon = "x", AllowedMethods = VerificationMethod.SelfClaimed }; Db.ClaimTypes.Add(type); Db.SaveChanges(); }
        var c = new Claim { OwnerId = owner.Id, ClaimTypeId = type.Id, Title = "Claim", IsPublic = isPublic, IsArchived = archived, Status = status, CurrentLevel = level };
        Db.Claims.Add(c); Db.SaveChanges();
        foreach (var s in skills) Db.ClaimSkills.Add(new ClaimSkill { ClaimId = c.Id, SkillKey = s.ToLowerInvariant(), SkillName = s });
        Db.SaveChanges();
        return c;
    }

    public void Dispose() { Db.Dispose(); _conn.Dispose(); }
}
