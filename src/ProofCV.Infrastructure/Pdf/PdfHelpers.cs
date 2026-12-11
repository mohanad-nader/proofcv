using ProofCV.Application.Cv;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf;

public static class PdfHelpers
{
    public const string Navy = "#0B1A3F", Crimson = "#9A3836", Muted = "#6B7280", Revoked = "#B91C1C";

    public static bool IsMostlyArabic(string? s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        int letters = 0, arabic = 0;
        foreach (var ch in s)
        {
            if (!char.IsLetter(ch)) continue;
            letters++;
            if (ch is >= '؀' and <= 'ۿ' or >= 'ݐ' and <= 'ݿ' or >= 'ࢠ' and <= 'ࣿ' or >= 'ﭐ' and <= '﷿' or >= 'ﹰ' and <= '﻿') arabic++;
        }
        return letters > 0 && arabic * 2 > letters;
    }

    // Text with right-to-left layout when more than half the letters are Arabic script
    public static void Text(this IContainer container, string? text, Func<TextSpanDescriptor, TextSpanDescriptor>? style = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var box = IsMostlyArabic(text) ? container.ContentFromRightToLeft() : container;
        box.Text(t => { var span = t.Span(text); if (style is not null) style(span); });
    }

    public static string ChipColor(string chip) => chip.StartsWith("REVOKED", StringComparison.Ordinal) ? Revoked : Muted;

    public static void Item(this IContainer c, CvItem item, bool compact)
    {
        c.PaddingBottom(compact ? 3 : 7).Column(col =>
        {
            col.Spacing(compact ? 0.5f : 1.5f);
            col.Item().Text(item.Title, s => s.Bold().FontSize(compact ? 10 : 11));
            var meta = string.Join(" | ", new[] { item.Organization, item.Dates }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (meta.Length > 0) col.Item().Text(meta, s => s.FontColor(Muted).FontSize(compact ? 8.5f : 9.5f));
            if (!compact && !string.IsNullOrWhiteSpace(item.Description)) col.Item().Text(item.Description, s => s.FontSize(9.5f));
            if (item.Skills.Count > 0) col.Item().Text(string.Join(", ", item.Skills), s => s.Italic().FontSize(8.5f).FontColor(Muted));
            col.Item().Text(item.StatusChip, s => s.Bold().FontSize(8.5f).FontColor(ChipColor(item.StatusChip)));
        });
    }

    // Footer on every page: page number left, QR and URL right, snapshot notice
    public static void Footer(this IContainer c, CvModel model, byte[] qrPng)
    {
        c.BorderTop(0.5f).BorderColor(Colors.Grey.Lighten1).PaddingTop(4).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(t => { t.Span("Page ").FontSize(8); t.CurrentPageNumber().FontSize(8); t.Span(" / ").FontSize(8); t.TotalPages().FontSize(8); });
                col.Item().Text($"Scan to see the live verification status. Printed status is a snapshot from {model.GeneratedAt:d MMM yyyy}.", s => s.FontSize(8).FontColor(Muted));
            });
            row.ConstantItem(200).AlignRight().Column(col =>
            {
                col.Item().AlignRight().Text(model.ProfileUrl, s => s.FontSize(8).FontColor(Navy));
            });
            row.ConstantItem(22, Unit.Millimetre).Image(qrPng);
        });
    }

    public static void Contact(this IContainer c, CvModel m)
    {
        var line = string.Join(" | ", new[] { m.Location, m.PublicEmail }.Where(x => !string.IsNullOrWhiteSpace(x)));
        c.Text(line, s => s.FontColor(Muted).FontSize(9.5f));
    }
}
