using System.Text.Json;

namespace ProofCV.Application.Claims;

// ======[ AttemptNoteBuilder ]=========  public text only, never shows ErrorMessage
public static class AttemptNoteBuilder
{
    public static string Build(VerificationMethod method, AttemptOutcome outcome, string? resultJson)
    {
        var summary = TryGetSummary(resultJson);
        if (!string.IsNullOrWhiteSpace(summary)) return summary!;
        return outcome switch
        {
            AttemptOutcome.Succeeded => method switch
            {
                VerificationMethod.LinkCheck => "The link was reachable on a recognised provider domain.",
                VerificationMethod.Email => "The candidate confirmed control of an email address.",
                VerificationMethod.Referee => "A referee confirmed this claim.",
                VerificationMethod.ExternalApi => "Account control was confirmed and data was read from the provider.",
                VerificationMethod.IssuerRecord => "The credential matches a record from an approved issuer.",
                _ => "The check succeeded."
            },
            AttemptOutcome.Failed => "The check did not succeed.", AttemptOutcome.Rejected => "A referee rejected this claim.",
            AttemptOutcome.Declined => "A referee chose not to answer.", AttemptOutcome.Expired => "This check is no longer valid.",
            AttemptOutcome.Revoked => "This credential or check was revoked.", AttemptOutcome.Pending => "Waiting for a result.",
            _ => "The check could not be completed."
        };
    }

    private static string? TryGetSummary(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { using var d = JsonDocument.Parse(json); return d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("summary", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null; }
        catch (JsonException) { return null; }
    }
}
