using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Certificates;

// ======[ CertificateStates ]=========  shared state rule, expiry is computed (never stored)
public static class CertificateStates
{
    public static string Of(DateTime? revokedAt, DateTime? expiresAt, IssuerStatus orgStatus, DateTime now) =>
        revokedAt is not null ? "Revoked"
        : expiresAt is not null && expiresAt <= now ? "Expired"
        : orgStatus != IssuerStatus.Approved ? "OrganizationSuspended"
        : "Valid";
}

// ======[ CertificatePublicQuery ]=========
public sealed class CertificatePublicQuery(IAppDbContext db, IClock clock, CertificateSigner signer) : ICertificatePublicQuery
{
    public async Task<CertificatePublicView?> GetByPublicIdAsync(string publicId, CancellationToken ct = default)
    {
        var id = PublicIdGenerator.Normalize(publicId); if (id is null) return null;
        var c = await db.Certificates.AsNoTracking().Include(x => x.Organization).FirstOrDefaultAsync(x => x.PublicId == id, ct);
        if (c?.Organization is null) return null;
        var state = CertificateStates.Of(c.RevokedAt, c.ExpiresAt, c.Organization.Status, clock.UtcNow);
        return new CertificatePublicView(c.PublicId, c.Title, c.RecipientName, c.Organization.Name, c.Organization.Status == IssuerStatus.Approved,
            c.IssuedAt, c.ExpiresAt, c.RevokedAt, c.RevocationReason, state, signer.Verify(c));
    }
}
