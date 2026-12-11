using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf;

public sealed class QuestPdfCvRenderer(IEnumerable<ICvTemplate> templates) : ICvRenderer
{
    private readonly IReadOnlyList<ICvTemplate> _templates = templates.ToList();

    public IReadOnlyList<CvTemplateInfo> Templates => _templates.Select(t => new CvTemplateInfo(t.Key, t.Name, t.Description)).ToList();

    public byte[] Render(CvModel model, string templateKey)
    {
        var t = _templates.FirstOrDefault(x => x.Key == templateKey) ?? throw new ArgumentException("Unknown CV template.", nameof(templateKey));
        return Document.Create(c => t.Compose(c, model)).GeneratePdf();
    }
}
