using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf.Templates;

// ======[ Classic: single column, crimson section rules ]=========
public sealed class ClassicTemplate(IQrCodeService qr) : ICvTemplate
{
    public string Key => "classic";
    public string Name => "Classic";
    public string Description => "Single column with crimson section rules. Safe for any applicant tracking system.";

    public void Compose(IDocumentContainer container, CvModel m) => container.Page(page =>
    {
        page.Size(PageSizes.A4); page.Margin(18, Unit.Millimetre);
        page.DefaultTextStyle(x => x.FontFamily("Noto Sans", "Noto Sans Arabic").FontSize(10));
        page.Header().PaddingBottom(8).Column(col =>
        {
            col.Item().Text(m.Name, s => s.Bold().FontSize(22).FontColor(PdfHelpers.Navy));
            col.Item().Text(m.Headline, s => s.FontSize(11.5f));
            col.Item().Contact(m);
            col.Item().Text(m.TrustScoreText, s => s.FontSize(9).FontColor(PdfHelpers.Crimson).Bold());
        });
        page.Content().Column(col =>
        {
            col.Spacing(8);
            if (!string.IsNullOrWhiteSpace(m.Summary)) col.Item().Text(m.Summary);
            foreach (var sec in m.Sections)
                col.Item().Column(sc =>
                {
                    sc.Item().BorderBottom(1).BorderColor(PdfHelpers.Crimson).PaddingBottom(2).PaddingTop(4)
                        .Text(sec.Title.ToUpperInvariant(), s => s.Bold().FontSize(11).FontColor(PdfHelpers.Crimson));
                    sc.Item().PaddingTop(4);
                    foreach (var it in sec.Items) sc.Item().Item(it, compact: false);
                });
        });
        page.Footer().Footer(m, qr.RenderPng(m.ProfileUrl, 8));
    });
}
