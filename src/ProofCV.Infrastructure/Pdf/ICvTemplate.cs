using ProofCV.Application.Cv;
using QuestPDF.Infrastructure;

namespace ProofCV.Infrastructure.Pdf;

// Internal to Infrastructure; used by QuestPdfCvRenderer
public interface ICvTemplate
{
    string Key { get; }
    string Name { get; }
    string Description { get; }
    void Compose(IDocumentContainer container, CvModel model);
}
