namespace MyWealthV2.Domain.Entities;

/// <summary>Due-diligence-review R23: a review reason a submission answers, kept when it is submitted.</summary>
public class DueDiligenceSubmissionReviewReason
{
    private DueDiligenceSubmissionReviewReason()
    {
    }

    public int SubmissionId { get; private set; }

    public int ReasonId { get; private set; }

    public int TenantId { get; private set; }

    internal static DueDiligenceSubmissionReviewReason Create(int tenantId, int reasonId) =>
        new() { TenantId = tenantId, ReasonId = reasonId };
}
