using ProofCV.Application.Abstractions;

namespace ProofCV.Application.Cv;

public interface ICvRenderer
{
    IReadOnlyList<CvTemplateInfo> Templates { get; }
    byte[] Render(CvModel model, string templateKey);
}
