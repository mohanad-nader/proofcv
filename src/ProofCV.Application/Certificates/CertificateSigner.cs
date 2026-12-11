using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using ProofCV.Domain.Entities.Issuers;
namespace ProofCV.Application.Certificates;

// ======[ CertificateSigner ]=========
public sealed class CertificateSigner(IConfiguration cfg)
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(cfg["Certificates:SigningKey"] ?? throw new InvalidOperationException("Certificates:SigningKey is missing"));
    private static string Esc(string v) => v.Replace("%", "%25").Replace("|", "%7C");
    private static string Fmt(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    public static string Canonical(Certificate c) => string.Join("|", "v1", c.PublicId, c.OrganizationId.ToString("D"), Esc(c.RecipientEmail), Esc(c.Title), Fmt(c.IssuedAt), c.ExpiresAt is null ? "" : Fmt(c.ExpiresAt.Value));
    public string Sign(Certificate c) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(Canonical(c)))).ToLowerInvariant();
    public bool Verify(Certificate c) => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sign(c)), Encoding.ASCII.GetBytes(c.Signature ?? ""));
}
