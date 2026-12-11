using Microsoft.Extensions.Configuration;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf;

// ======[ QuestPDF license + fonts, once ]=========
public static class PdfBootstrapper
{
    private static readonly object Gate = new();
    private static bool _done;

    public static void Configure(IConfiguration cfg)
    {
        lock (Gate)
        {
            if (_done) return;
            QuestPDF.Settings.License = LicenseType.Community;   // confirm current QuestPDF terms before production use
            var path = cfg["Pdf:FontsPath"] ?? "wwwroot/fonts";
            var candidates = Path.IsPathRooted(path) ? new[] { path } : new[] { Path.Combine(AppContext.BaseDirectory, path), Path.Combine(Directory.GetCurrentDirectory(), path) };
            var dir = candidates.FirstOrDefault(Directory.Exists);
            if (dir is not null)
                foreach (var name in new[] { "NotoSans-Regular.ttf", "NotoSans-Bold.ttf", "NotoSans-Italic.ttf", "NotoSansArabic-Regular.ttf", "NotoSansArabic-Bold.ttf" })
                {
                    var file = Path.Combine(dir, name);
                    if (File.Exists(file)) { using var s = File.OpenRead(file); FontManager.RegisterFont(s); }
                }
            _done = true;
        }
    }
}
