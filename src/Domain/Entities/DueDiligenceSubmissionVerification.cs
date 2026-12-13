namespace MyWealthV2.Domain.Entities;

/// <summary>Due-diligence-decision R9: a verification a submission rests on, kept when it is submitted.</summary>
public class DueDiligenceSubmissionVerification
{
    private DueDiligenceSubmissionVerification()
    {
    }

    public int SubmissionId { get; private set; }

    public int VerificationId { get; private set; }

    public int TenantId { get; private set; }

    internal static DueDiligenceSubmissionVerification Create(int tenantId, int verificationId) =>
        new() { TenantId = tenantId, VerificationId = verificationId };
}
