namespace ProofCV.Application.Abstractions;

// ======[ Referee.cs / TrustScore.cs ]=========  (B)
public sealed record RefereeInviteView(string ClaimTitle, string? Organization, string? Description, string CandidateDisplayName,
    DateTime? StartDate, DateTime? EndDate, DateTime ExpiresAt, RefereeResponse CurrentState, string? PublicProfileUrl);

public interface IRefereeService
{
    Task<Result<RefereeInviteView>> PreviewAsync(string rawToken, CancellationToken ct = default);                                    // never consumes
    Task<Result> RespondAsync(string rawToken, RefereeResponse response, string? reason, string? ipAddress, CancellationToken ct = default);   // atomic single use
    Task<Result> CancelAsync(Guid ownerId, Guid requestId, CancellationToken ct = default);
}

public sealed record TrustScoreLine(Guid ClaimId, string ClaimTitle, VerificationLevel Level, int Points, string Note);
public sealed record TrustScoreResult(int Score, string Band, int FormulaVersion, DateTime ComputedAt, IReadOnlyList<TrustScoreLine> Lines, string Disclaimer);

public interface ITrustScoreService
{
    Task<TrustScoreResult> GetAsync(Guid userId, CancellationToken ct = default);                                                      // snapshot, recompute when missing or version differs
    Task<TrustScoreResult> RecomputeAsync(Guid userId, CancellationToken ct = default);
}

public sealed record ScoreWeightView(VerificationLevel Level, int Points, int Cap);

public interface IScoreWeightService
{
    Task<IReadOnlyList<ScoreWeightView>> GetAsync(CancellationToken ct = default);
    Task<int> GetVersionAsync(CancellationToken ct = default);
    Task<Result> SaveAsync(Guid adminId, IReadOnlyList<ScoreWeightView> weights, CancellationToken ct = default);                      // bumps Version, audit, recompute job queued
}
