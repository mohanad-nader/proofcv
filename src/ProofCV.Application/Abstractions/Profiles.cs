namespace ProofCV.Application.Abstractions;

// ======[ Profiles.cs / Recruiting.cs ]=========  (D)
public interface IProfileService
{
    Task EnsureProfileAsync(Guid userId, string displayName, CancellationToken ct = default);                          // called by A at registration, idempotent
    Task<Result> SetPublicAsync(Guid userId, bool isPublic, CancellationToken ct = default);
    Task<Result> ForceHideAsync(Guid adminId, Guid userId, string note, CancellationToken ct = default);              // dispute outcome
    Task<Result> ChangeSlugAsync(Guid userId, string newSlug, CancellationToken ct = default);                        // rules in Part 6
}

public sealed record PublicProfileView(Guid UserId, string Slug, string DisplayName, string? Headline, string? Summary, string? Location,
    string? PublicEmail, bool AllowSearchEngines, TrustScoreResult? TrustScore, IReadOnlyList<PublicClaimView> Claims,
    IReadOnlyList<ExternalAccountView> Accounts, DateTime AsOf, string ProfileUrl);
public interface IPublicProfileQuery { Task<PublicProfileView?> GetBySlugAsync(string slug, CancellationToken ct = default); }   // null when missing, not public, or account not Active

public sealed record CvOptions(string TemplateKey, IReadOnlyList<Guid>? ClaimIds, IReadOnlyList<string>? SectionOrder, bool IncludeTrustScore, bool IncludePublicEmail);
public sealed record CvTemplateInfo(string Key, string Name, string Description);
public interface ICvService
{
    IReadOnlyList<CvTemplateInfo> Templates { get; }
    Task<byte[]> RenderPdfAsync(Guid userId, CvOptions options, CancellationToken ct = default);
}

public sealed record CandidateSearchFilter(string? Keyword, IReadOnlyList<string>? SkillKeys, VerificationLevel? MinLevel, int? MinTrustScore,
    string? ClaimTypeKey, string? Location, int Page = 1, int PageSize = 12);
public sealed record CandidateCard(Guid UserId, string Slug, string DisplayName, string? Headline, string? Location, int TrustScore, string TrustBand,
    IReadOnlyDictionary<VerificationLevel, int> VerifiedCountByLevel, IReadOnlyList<string> TopSkills);
public interface ICandidateSearchService { Task<PagedResult<CandidateCard>> SearchAsync(Guid recruiterId, CandidateSearchFilter filter, CancellationToken ct = default); }

public interface IContactRequestService
{
    Task<Result<Guid>> SendAsync(Guid recruiterId, Guid candidateId, string subject, string message, CancellationToken ct = default);
    Task<Result> RespondAsync(Guid candidateId, Guid requestId, bool accept, CancellationToken ct = default);        // accept snapshots candidate email into SharedEmail
    Task<Result> WithdrawAsync(Guid recruiterId, Guid requestId, CancellationToken ct = default);
}
