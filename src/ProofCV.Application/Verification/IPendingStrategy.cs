namespace ProofCV.Application.Verification;

// ======[ IPendingStrategy ]=========  B-internal. Strategies that return Pending create their follow-up row (challenge or request) here.
public interface IPendingStrategy
{
    Task OnAttemptCreatedAsync(VerificationContext context, Guid attemptId, StrategyResult result, CancellationToken ct = default);
}

// Thrown by a strategy for bad input; the orchestrator turns it into a Result.Fail and writes no attempt row.
public sealed class StrategyValidationException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
