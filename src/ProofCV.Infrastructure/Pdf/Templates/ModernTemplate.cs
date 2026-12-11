using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf.Templates;

// ======[ Modern: 30 percent navy sidebar (skills, links, score, QR), sections on the right ]=========
public sealed class ModernTemplate(IQrCodeService qr) : ICvTemplate
{
    public string Key => "modern";
    public string Name => "Modern";
    public string Description => "Navy sidebar with skills, links, trust score and QR code. Sections on the right.";

    public void Compose(IDocumentContainer container, CvModel m) => container.Page(page =>
    {
        page.Size(PageSizes.A4); page.Margin(0);
        page.DefaultTextStyle(x => x.FontFamily("Noto Sans", "Noto Sans Arabic").FontSize(10));
        var skills = m.Sections.SelectMany(s => s.Items).SelectMany(i => i.Skills).Distinct(StringComparer.OrdinalIgnoreCase).Take(18).ToList();
        var qrPng = qr.RenderPng(m.ProfileUrl, 8);

        page.Content().Row(row =>
        {
            row.RelativeItem(3).Background(PdfHelpers.Navy).Padding(16).Column(col =>
            {
                col.Spacing(8);
                col.Item().Text(m.Name, s => s.Bold().FontSize(18).FontColor(Colors.White));
                col.Item().Text(m.Headline, s => s.FontColor(Colors.Grey.Lighten3).FontSize(10));
                col.Item().Text(m.Location, s => s.FontColor(Colors.Grey.Lighten2).FontSize(9));
                col.Item().Text(m.PublicEmail, s => s.FontColor(Colors.Grey.Lighten2).FontSize(9));
                if (m.TrustScoreText is not null) col.Item().PaddingTop(6).Text(m.TrustScoreText, s => s.Bold().FontSize(9).FontColor(Colors.White));
                if (skills.Count > 0)
                {
                    col.Item().PaddingTop(8).Text("SKILLS", s => s.Bold().FontSize(9).FontColor(Colors.Grey.Lighten2));
                    foreach (var sk in skills) col.Item().Text(sk, s => s.FontSize(9).FontColor(Colors.White));
                }
                col.Item().PaddingTop(10).Width(70).Image(qrPng).FitWidth();
                col.Item().Text("Scan for the live verification status.", s => s.FontSize(8).FontColor(Colors.Grey.Lighten2));
                col.Item().Text(m.ProfileUrl, s => s.FontSize(7.5f).FontColor(Colors.Grey.Lighten2));
            });
            row.RelativeItem(7).Padding(18).Column(col =>
            {
                col.Spacing(8);
                if (!string.IsNullOrWhiteSpace(m.Summary)) col.Item().Text(m.Summary);
                foreach (var sec in m.Sections)
                    col.Item().Column(sc =>
                    {
                        sc.Item().PaddingBottom(4).Text(sec.Title.ToUpperInvariant(), s => s.Bold().FontSize(11).FontColor(PdfHelpers.Crimson));
                        foreach (var it in sec.Items) sc.Item().Item(it, compact: false);
                    });
                col.Item().PaddingTop(6).Text($"Printed status is a snapshot from {m.GeneratedAt:d MMM yyyy}. Verification explains what was checked, not how good the person is.",
                    s => s.FontSize(8).FontColor(PdfHelpers.Muted));
            });
        });
    });
}
