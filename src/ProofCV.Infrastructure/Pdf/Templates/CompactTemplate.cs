using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf.Templates;

// ======[ Compact: dense, small margins, no long descriptions, tries to stay on one page ]=========
public sealed class CompactTemplate(IQrCodeService qr) : ICvTemplate
{
    public string Key => "compact";
    public string Name => "Compact";
    public string Description => "Dense one-page layout. Descriptions are left out to save space.";

    public void Compose(IDocumentContainer container, CvModel m) => container.Page(page =>
    {
        page.Size(PageSizes.A4); page.Margin(12, Unit.Millimetre);
        page.DefaultTextStyle(x => x.FontFamily("Noto Sans", "Noto Sans Arabic").FontSize(9));
        page.Header().PaddingBottom(4).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(m.Name, s => s.Bold().FontSize(17).FontColor(PdfHelpers.Navy));
                col.Item().Text(m.Headline, s => s.FontSize(10));
                col.Item().Contact(m);
            });
            if (m.TrustScoreText is not null) row.ConstantItem(150).AlignRight().Text(m.TrustScoreText, s => s.Bold().FontSize(8.5f).FontColor(PdfHelpers.Crimson));
        });
        page.Content().Column(col =>
        {
            col.Spacing(4);
            if (!string.IsNullOrWhiteSpace(m.Summary)) col.Item().Text(m.Summary, s => s.FontSize(9));
            foreach (var sec in m.Sections)
                col.Item().Column(sc =>
                {
                    sc.Item().BorderBottom(0.75f).BorderColor(PdfHelpers.Crimson).Text(sec.Title.ToUpperInvariant(), s => s.Bold().FontSize(9.5f).FontColor(PdfHelpers.Crimson));
                    sc.Item().PaddingTop(2);
                    foreach (var it in sec.Items) sc.Item().Item(it, compact: true);
                });
        });
        page.Footer().Footer(m, qr.RenderPng(m.ProfileUrl, 8));
    });
}
