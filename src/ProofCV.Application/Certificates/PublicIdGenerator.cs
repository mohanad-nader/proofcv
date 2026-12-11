using System.Security.Cryptography;
using System.Text;
namespace ProofCV.Application.Certificates;

// ======[ PublicIdGenerator ]=========
public static class PublicIdGenerator
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";    // Crockford base32, 32 chars
    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[10];                              // 80 bits = 16 chars
        RandomNumberGenerator.Fill(bytes);
        var sb = new StringBuilder(16); int buffer = 0, bits = 0;
        foreach (var x in bytes)
        {
            buffer = (buffer << 8) | x; bits += 8;
            while (bits >= 5) { sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]); bits -= 5; }
            buffer &= (1 << bits) - 1;
        }
        return sb.ToString();
    }
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var s = new string(input.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray()).Replace('O', '0').Replace('I', '1').Replace('L', '1');
        if (s.Length == 19 && s.StartsWith("PCV", StringComparison.Ordinal)) s = s[3..];
        return s.Length == 16 && s.All(c => Alphabet.Contains(c)) ? s : null;
    }
    public static string Format(string id) => $"PCV-{id[..4]}-{id[4..8]}-{id[8..12]}-{id[12..16]}";
}
