using QRCoder;

namespace ProofCV.Infrastructure.Qr;

// ======[ QrCodeService ]=========
public sealed class QrCodeService : IQrCodeService
{
    public byte[] RenderPng(string content, int pixelsPerModule = 10)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(Math.Clamp(pixelsPerModule, 1, 40));
    }

    public string RenderSvg(string content)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(10);
    }
}
