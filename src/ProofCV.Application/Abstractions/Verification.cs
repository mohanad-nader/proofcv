namespace ProofCV.Application.Abstractions;

// ======[ Verification.cs ]=========  (B owns orchestrator + recorder; strategies are implemented by B and C)
public sealed record VerificationInput(string? Url = null, string? Email = null, string? RefereeName = null, string? RefereeEmail = null,
    string? Provider = null, string? ExternalHandle = null, string? CertificatePublicId = null, string? RepoFullName = null);

public interface IVerificationOrchestrator
{
    // Checks ownership + AllowedMethods + rate limit, runs the strategy, appends the attempt via IVerificationRecorder. Returns attempt id.
    Task<Result<Guid>> StartAsync(Guid ownerId, Guid claimId, VerificationMethod method, VerificationInput input, CancellationToken ct = default);
}

public sealed record VerificationContext(Guid ClaimId, Guid OwnerId, int ClaimTypeId, string ClaimTypeKey, string Title, string? DataJson, VerificationInput Input);
public sealed record StrategyResult(AttemptOutcome Outcome, VerificationLevel? Level, string SourceKey, string VerifierDisplay,
    string? ResultJson = null, DateTime? ExpiresAt = null, string? ErrorMessage = null);

public interface IVerificationStrategy
{
    VerificationMethod Method { get; }                                    // exactly one flag
    // Pending outcome is allowed (email, referee). Strategy must not write VerificationAttempt itself.
    Task<StrategyResult> StartAsync(VerificationContext context, Guid attemptId, CancellationToken ct = default);   // attemptId is pre-allocated by the orchestrator
}

public sealed record AppendAttemptRequest(Guid ClaimId, VerificationMethod Method, AttemptOutcome Outcome, VerificationLevel? Level, string SourceKey,
    string VerifierDisplay, string? ResultJson = null, DateTime? ExpiresAt = null, string? ErrorMessage = null, Guid? RequestedByUserId = null, Guid? AttemptId = null);
public sealed record CompleteAttemptRequest(AttemptOutcome Outcome, VerificationLevel? Level, string? ResultJson = null, DateTime? ExpiresAt = null, string? ErrorMessage = null, string? VerifierDisplay = null);

public interface IVerificationRecorder    // the ONLY writer of VerificationAttempt and of Claim.Status / CurrentLevel
{
    Task<Guid> AppendAsync(AppendAttemptRequest request, CancellationToken ct = default);                                             // new row, any outcome, then Recompute
    Task CompleteAsync(Guid attemptId, CompleteAttemptRequest request, CancellationToken ct = default);                              // Pending -> terminal only; throws if not Pending
    Task<Guid> SupersedeAsync(Guid claimId, Guid attemptId, AttemptOutcome newOutcome, string reason, CancellationToken ct = default); // appends Revoked or Expired row pointing at attemptId
    Task SupersedeBySourceAsync(string sourceKey, AttemptOutcome newOutcome, string reason, CancellationToken ct = default);          // all active successes with that SourceKey (certificate revoke, account unlink)
    Task InvalidateByAdminAsync(Guid adminId, Guid claimId, string note, CancellationToken ct = default);                            // AdminDecision attempt, Outcome Revoked, supersedes all active successes
    Task RecomputeAsync(Guid claimId, CancellationToken ct = default);                                                                // applies the resolution rules in Part 4.4, writes audit + notification on change
}
