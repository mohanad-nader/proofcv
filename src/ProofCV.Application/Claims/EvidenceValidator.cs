namespace ProofCV.Application.Claims;

// ======[ EvidenceValidator ]=========  extension and magic bytes must agree; the client's content type is never trusted
public static class EvidenceValidator
{
    private static readonly Dictionary<string, (string Mime, byte[][] Magic)> Types = new()
    {
        [".pdf"] = ("application/pdf", [[0x25, 0x50, 0x44, 0x46, 0x2D]]),
        [".png"] = ("image/png", [[0x89, 0x50, 0x4E, 0x47]]),
        [".jpg"] = ("image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        [".jpeg"] = ("image/jpeg", [[0xFF, 0xD8, 0xFF]])
    };

    public static (string? Mime, string? Error) CheckFile(string fileName, ReadOnlySpan<byte> head)
    {
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (!Types.TryGetValue(ext, out var t)) return (null, "Only PDF, PNG and JPG files are accepted.");
        foreach (var magic in t.Magic) if (head.Length >= magic.Length && head[..magic.Length].SequenceEqual(magic)) return (t.Mime, null);
        return (null, "The file content does not match its extension.");
    }

    public static string? CheckUrl(string? url) =>
        url is { Length: > 0 and <= 2000 } && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && string.IsNullOrEmpty(u.UserInfo) ? null : "Enter a full http(s) link (max 2000 characters).";
}
