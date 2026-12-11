using System.Globalization;
using System.Text.Json;

namespace ProofCV.Application.Claims;

public sealed record FieldDef(string Key, string Label, string Type, bool Required = false, int? Max = null, IReadOnlyList<string>? Options = null);

// ======[ ClaimFieldSchema ]=========
// ClaimType.FieldSchemaJson: [{"key":"degree","label":"Degree","type":"text","required":true,"max":120}, ...]
// Types: text, url, number, select (options), date (yyyy-MM-dd). Unknown keys are dropped.
public static class ClaimFieldSchema
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    public static readonly string[] IdentityDataKeys = ["handle", "repoUrl", "certificateUrl", "courseUrl", "url"];   // decision 7

    public static IReadOnlyList<FieldDef> Parse(string? schemaJson)
    {
        if (string.IsNullOrWhiteSpace(schemaJson)) return [];
        try { return JsonSerializer.Deserialize<List<FieldDef>>(schemaJson, Json) ?? []; } catch (JsonException) { return []; }
    }

    // returns cleaned values (only schema keys, trimmed, empty dropped) and per-field errors
    public static (Dictionary<string, string> Clean, Dictionary<string, string> Errors) Validate(IReadOnlyList<FieldDef> schema, IReadOnlyDictionary<string, string>? input)
    {
        var clean = new Dictionary<string, string>(); var errors = new Dictionary<string, string>();
        foreach (var f in schema)
        {
            string? raw = null; input?.TryGetValue(f.Key, out raw);
            var v = raw?.Trim() ?? "";
            if (v.Length == 0) { if (f.Required) errors[f.Key] = $"{f.Label} is required."; continue; }
            var max = f.Max ?? 200;
            if (v.Length > max) { errors[f.Key] = $"{f.Label} must be at most {max} characters."; continue; }
            switch (f.Type)
            {
                case "url":
                    if (v.Length > 2000 || !Uri.TryCreate(v, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) { errors[f.Key] = $"{f.Label} must be a full http(s) link."; continue; }
                    break;
                case "number":
                    if (!decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) || n < 0 || n > 1_000_000) { errors[f.Key] = $"{f.Label} must be a number."; continue; }
                    v = n.ToString(CultureInfo.InvariantCulture);
                    break;
                case "select":
                    if (f.Options is null || !f.Options.Contains(v)) { errors[f.Key] = $"{f.Label} has an unknown choice."; continue; }
                    break;
                case "date":
                    if (!DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) { errors[f.Key] = $"{f.Label} must be a date."; continue; }
                    break;
            }
            clean[f.Key] = v;
        }
        return (clean, errors);
    }

    public static Dictionary<string, string> ReadData(string? dataJson)
    {
        if (string.IsNullOrWhiteSpace(dataJson)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(dataJson) ?? []; } catch (JsonException) { return []; }
    }
}
