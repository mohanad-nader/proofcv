using System.Numerics;

namespace ProofCV.Application.Verification;

// ======[ VerificationOrchestrator ]=========
public sealed class VerificationOrchestrator(IAppDbContext db, IEnumerable<IVerificationStrategy> strategies, IVerificationRecorder recorder) : IVerificationOrchestrator
{
    public const int MaxPendingPerClaim = 3;

    public async Task<Result<Guid>> StartAsync(Guid ownerId, Guid claimId, VerificationMethod method, VerificationInput input, CancellationToken ct = default)
    {
        // 1. ownership first: a foreign claim looks exactly like a missing one
        var claim = await db.Claims.AsNoTracking().Include(c => c.ClaimType).FirstOrDefaultAsync(c => c.Id == claimId && c.OwnerId == ownerId, ct);
        if (claim is null) return Result<Guid>.Fail(ErrorCodes.NotFound, "Claim not found.");
        if (claim.IsArchived) return Result<Guid>.Fail(ErrorCodes.Validation, "Archived claims cannot be verified. Restore the claim first.");

        // 2. one real method, allowed for this claim type
        if (BitOperations.PopCount((uint)method) != 1 || method is VerificationMethod.SelfClaimed or VerificationMethod.AdminDecision or VerificationMethod.None
            || (claim.ClaimType!.AllowedMethods & method) == 0)
            return Result<Guid>.Fail(ErrorCodes.NotAllowedMethod, "This verification method is not available for this claim type.");

        // 3. pending limit
        var pending = await db.VerificationAttempts.CountAsync(a => a.ClaimId == claimId && a.Outcome == AttemptOutcome.Pending, ct);
        if (pending >= MaxPendingPerClaim) return Result<Guid>.Fail(ErrorCodes.Conflict, "This claim already has the maximum number of checks waiting for an answer.");

        // 4. strategy
        var strategy = strategies.SingleOrDefault(s => s.Method == method);
        if (strategy is null) return Result<Guid>.Fail(ErrorCodes.Unsupported, "This verification method is not available yet.");

        var ctx = new VerificationContext(claim.Id, ownerId, claim.ClaimTypeId, claim.ClaimType!.Key, claim.Title, claim.DataJson, input);
        var attemptId = Guid.CreateVersion7();
        StrategyResult result;
        try { result = await strategy.StartAsync(ctx, attemptId, ct); }
        catch (StrategyValidationException ex) { return Result<Guid>.Fail(ex.Code, ex.Message); }       // bad input: no attempt row

        // 6. record
        await recorder.AppendAsync(new AppendAttemptRequest(claimId, method, result.Outcome, result.Level, result.SourceKey, result.VerifierDisplay,
            result.ResultJson, result.ExpiresAt, result.ErrorMessage, ownerId, attemptId), ct);

        // 7. pending follow-up (challenge row, referee request, outgoing mail)
        if (strategy is IPendingStrategy pendingStrategy)
        {
            try { await pendingStrategy.OnAttemptCreatedAsync(ctx, attemptId, result, ct); }
            catch (StrategyValidationException ex)
            {
                await CloseAsync(attemptId, ex.Message, ct);
                return Result<Guid>.Fail(ex.Code, ex.Message);
            }
            catch (Exception) when (result.Outcome == AttemptOutcome.Pending)
            {
                await CloseAsync(attemptId, "Could not start the check", ct);       // never leave a Pending row without its follow-up
                return Result<Guid>.Fail(ErrorCodes.ExternalUnavailable, "We could not start this check. Please try again.");
            }
        }
        return Result<Guid>.Ok(attemptId);
    }

    private async Task CloseAsync(Guid attemptId, string reason, CancellationToken ct)
    {
        try { await recorder.CompleteAsync(attemptId, new CompleteAttemptRequest(AttemptOutcome.Error, null, null, null, reason), ct); }
        catch (InvalidOperationException) { /* already completed */ }
    }
}
