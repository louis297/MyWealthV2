using MyWealthV2.Domain.Tax;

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
    public const string NotifiedOnMessage = "NotifiedOn cannot be after today (UTC).";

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
        int byUserId, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if ((RefusalOf(ratePercent, holderKind) ?? profile.RefusalOfInvestorRate()) is { } refusal)
        {
            throw new InvestorRateNoticeException(nameof(RatePercent), refusal);
        }

        if (notifiedOn > today)
        {
            throw new InvestorRateNoticeException(nameof(NotifiedOn), NotifiedOnMessage);
        }

        return new InvestorRateNotice
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            RatePercent = ratePercent,
            NotifiedOn = notifiedOn,
            RecordedByUserId = byUserId,
            RecordedAt = now
        };
    }

    /// <summary>R5: why a Customer of <paramref name="holderKind"/> cannot notify <paramref name="ratePercent"/>, or <c>null</c>
    /// when they can.</summary>
    private static string? RefusalOf(decimal ratePercent, HolderKind? holderKind)
    {
        if (!PrescribedInvestorRates.All.Contains(ratePercent))
        {
            return "RatePercent must be 0, 10.5, 17.5 or 28.";
        }

        if (PrescribedInvestorRates.For(holderKind).Contains(ratePercent))
        {
            return null;
        }

        return holderKind == HolderKind.Company
            ? "RatePercent must be 0 for a company."
            : "RatePercent must be 10.5, 17.5 or 28 for an individual.";
    }
}
