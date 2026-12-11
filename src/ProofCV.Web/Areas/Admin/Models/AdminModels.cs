using System.ComponentModel.DataAnnotations;

namespace ProofCV.Web.Areas.Admin.Models;

public sealed class NoteVm { [Required, StringLength(500, MinimumLength = 3)] public string Note { get; set; } = ""; }
public sealed class ResolveVm { public bool Upheld { get; set; } [Required, StringLength(2000, MinimumLength = 3)] public string Note { get; set; } = ""; }

public sealed class PoliciesVm
{
    [Range(1, 720)] public int RefereeTokenHours { get; set; }
    [Range(5, 1440)] public int EmailChallengeMinutes { get; set; }
    [Range(1, 10)] public int MaxRefereeRequestsPerClaim { get; set; }
    [Range(102400, 20971520)] public int MaxUploadBytes { get; set; }
    [Range(1, 50)] public int MaxEvidencePerClaim { get; set; }
    [Range(1, 100)] public int MaxContactRequestsPerDay { get; set; }
    [Range(2, 15)] public int LinkCheckTimeoutSeconds { get; set; }
    [Range(1, 180)] public int ContactRequestExpiryDays { get; set; }

    public static PoliciesVm From(PolicyValues v) => new()
    {
        RefereeTokenHours = v.RefereeTokenHours, EmailChallengeMinutes = v.EmailChallengeMinutes, MaxRefereeRequestsPerClaim = v.MaxRefereeRequestsPerClaim,
        MaxUploadBytes = v.MaxUploadBytes, MaxEvidencePerClaim = v.MaxEvidencePerClaim, MaxContactRequestsPerDay = v.MaxContactRequestsPerDay,
        LinkCheckTimeoutSeconds = v.LinkCheckTimeoutSeconds, ContactRequestExpiryDays = v.ContactRequestExpiryDays
    };
    public PolicyValues ToValues() => new(RefereeTokenHours, EmailChallengeMinutes, MaxRefereeRequestsPerClaim, MaxUploadBytes, MaxEvidencePerClaim,
        MaxContactRequestsPerDay, LinkCheckTimeoutSeconds, ContactRequestExpiryDays);
}
