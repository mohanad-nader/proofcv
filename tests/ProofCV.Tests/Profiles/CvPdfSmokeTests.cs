using System.Text;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using ProofCV.Infrastructure.Pdf;
using ProofCV.Infrastructure.Pdf.Templates;
using Xunit;

namespace ProofCV.Tests.Profiles;

public class CvPdfSmokeTests
{
    // 1x1 PNG so QuestPDF can decode the QR slot without the real QR service
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private static QuestPdfCvRenderer Renderer(out IQrCodeService qr)
    {
        // Fonts come from wwwroot/fonts when present. Without them, skip the glyph check so the smoke test still runs.
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pdf:FontsPath"] = "../../../../../src/ProofCV.Web/wwwroot/fonts" }).Build();
        PdfBootstrapper.Configure(cfg);
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;
        qr = Substitute.For<IQrCodeService>();
        qr.RenderPng(Arg.Any<string>(), Arg.Any<int>()).Returns(Png);
        return new QuestPdfCvRenderer([new ClassicTemplate(qr), new ModernTemplate(qr), new CompactTemplate(qr)]);
    }

    private static CvModel Model(string name) => new(name, "Full-stack developer", "Summary text. " + new string('x', 400), "Alexandria", "me@example.com",
        [new CvSection("education", "Education", [new CvItem("BSc Computer Science", "Alexandria University", "2021 - 2025", "Thesis on compression.", ["C#", "SQL"], "Email-verified · 5 Mar 2026")]),
         new CvSection("training", "Training", [new CvItem("Course", "Udemy", "2024", null, [], "REVOKED 1 Jun 2026")])],
        "Trust score 40/100 · Some verified evidence", "https://pcv.test/p/sara-one", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));

    [Theory]
    [InlineData("classic", "Sara Ahmed")] [InlineData("modern", "Sara Ahmed")] [InlineData("compact", "Sara Ahmed")]
    [InlineData("classic", "محمد أحمد")] [InlineData("modern", "محمد أحمد")] [InlineData("compact", "محمد أحمد")]
    public void Every_template_renders_a_pdf(string key, string name)
    {
        var bytes = Renderer(out _).Render(Model(name), key);
        Assert.True(bytes.Length > 5_000, $"PDF too small: {bytes.Length}");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void QR_payload_is_the_profile_url()
    {
        var r = Renderer(out var qr);
        r.Render(Model("Sara"), "classic");
        qr.Received().RenderPng("https://pcv.test/p/sara-one", 8);
    }

    [Fact]
    public void Unknown_template_throws() => Assert.Throws<ArgumentException>(() => Renderer(out _).Render(Model("x"), "nope"));

    [Fact]
    public void Arabic_detection_needs_more_than_half_arabic_letters()
    {
        Assert.True(PdfHelpers.IsMostlyArabic("محمد أحمد"));
        Assert.False(PdfHelpers.IsMostlyArabic("Sara Ahmed"));
        Assert.False(PdfHelpers.IsMostlyArabic("Sara محمد Ahmed Ali"));
    }
}
