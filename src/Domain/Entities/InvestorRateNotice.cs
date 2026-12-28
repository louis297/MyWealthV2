namespace MyWealthV2.Domain.Entities;

/// <summary>A notice that cannot be recorded, with the field that is wrong (docs/features/fund-tax.md R5).</summary>
public sealed class InvestorRateNoticeException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}

/// <summary>
/// The record that a Customer told the firm a rate for the income of a multi-rate PIE, with the day they told it
/// (docs/features/fund-tax.md R4, R5). It hangs on the tax profile of the Customer and is no attribute of it. Never changed: a new
/// notice is recorded.
/// </summary>
public class InvestorRateNotice : BaseEntity
{
    private InvestorRateNotice()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer.</summary>
    public int UserId { get; private set; }

    public decimal RatePercent { get; private set; }

    /// <summary>The day the Customer told the firm.</summary>
    public DateOnly NotifiedOn { get; private set; }

    public int RecordedByUserId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>R5: records what the Customer <paramref name="userId"/>, of <paramref name="holderKind"/>, notified on
    /// <paramref name="notifiedOn"/>. The only way to build one.</summary>
    public static InvestorRateNotice Record(
        int tenantId, int userId, CustomerTaxProfile profile, HolderKind? holderKind, decimal ratePercent, DateOnly notifiedOn,
        int byUserId, DateOnly today, DateTimeOffset now) => new();
}
