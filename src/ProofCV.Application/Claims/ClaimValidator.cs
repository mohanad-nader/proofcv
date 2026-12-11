namespace ProofCV.Application.Claims;

// ======[ ClaimValidator ]=========
public static class ClaimValidator
{
    public static Result<Dictionary<string, string>> Validate(string title, string? organization, string? description, DateTime? start, DateTime? end,
        IReadOnlyList<FieldDef> schema, IReadOnlyDictionary<string, string>? data)
    {
        var t = title?.Trim() ?? "";
        if (t.Length is < 3 or > 200) return Result<Dictionary<string, string>>.Fail(ErrorCodes.Validation, "Title must be between 3 and 200 characters.");
        if (organization is { Length: > 200 }) return Result<Dictionary<string, string>>.Fail(ErrorCodes.Validation, "Organization must be at most 200 characters.");
        if (description is { Length: > 2000 }) return Result<Dictionary<string, string>>.Fail(ErrorCodes.Validation, "Description must be at most 2000 characters.");
        if (start is not null && end is not null && end < start) return Result<Dictionary<string, string>>.Fail(ErrorCodes.Validation, "The end date cannot be before the start date.");
        var (clean, errors) = ClaimFieldSchema.Validate(schema, data);
        if (errors.Count > 0) return Result<Dictionary<string, string>>.Fail(ErrorCodes.Validation, string.Join(" ", errors.Values));
        return Result<Dictionary<string, string>>.Ok(clean);
    }
}
