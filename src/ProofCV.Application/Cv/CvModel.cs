namespace ProofCV.Application.Cv;

// ======[ Renderer-agnostic CV model (no QuestPDF types in Application) ]=========
public sealed record CvItem(string Title, string? Organization, string Dates, string? Description, IReadOnlyList<string> Skills, string StatusChip);
public sealed record CvSection(string Key, string Title, IReadOnlyList<CvItem> Items);
public sealed record CvModel(string Name, string? Headline, string? Summary, string? Location, string? PublicEmail,
    IReadOnlyList<CvSection> Sections, string? TrustScoreText, string ProfileUrl, DateTime GeneratedAt);
