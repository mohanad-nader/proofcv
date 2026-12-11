using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace ProofCV.Infrastructure.Security;

// ======[ TokenService ]=========
public sealed class TokenService : ITokenService
{
    public GeneratedToken Create(int byteLength = 32)
    {
        var raw = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(byteLength));
        return new(raw, Hash(raw));
    }

    public string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();

    public bool HashEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
