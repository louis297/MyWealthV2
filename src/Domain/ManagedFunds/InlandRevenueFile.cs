namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R33: what an Inland Revenue file holds.</summary>
public enum InlandRevenueFileKind
{
    /// <summary>R35: the figures of one applied quarter.</summary>
    PeriodicReturn = 0,

    /// <summary>R36: the sums of a fund tax year.</summary>
    AnnualReconciliation = 1,

    /// <summary>R37: one line per tax summary of a fund tax year.</summary>
    InvestorCertificates = 2
}

/// <summary>
/// The record that an Inland Revenue file of a managed fund was made (docs/features/fund-tax-statements.md R39): what it holds,
/// the hash of its bytes, who made it, with the name as it was, and when. Written once; never changed or deleted. The file itself
/// is not stored, and nothing here says that it was filed.
/// </summary>
public class InlandRevenueFile : BaseEntity
{
    private InlandRevenueFile()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public InlandRevenueFileKind Kind { get; private set; }

    public int TaxYear { get; private set; }

    /// <summary>The quarter of a periodic return; none for a file of a year.</summary>
    public int? FundTaxQuarterId { get; private set; }

    /// <summary>The last day of the quarter or of the tax year.</summary>
    public DateOnly PeriodEnd { get; private set; }

    public int Lines { get; private set; }

    /// <summary>How many certificates have no IRD number of the investor.</summary>
    public int InvestorNumbersMissing { get; private set; }

    /// <summary>The SHA-256 of the bytes that were sent.</summary>
    public byte[] Sha256 { get; private set; } = null!;

    public int MadeByUserId { get; private set; }

    public string MadeByName { get; private set; } = null!;

    public DateTimeOffset MadeAt { get; private set; }

    /// <summary>R39: the only way to build one.</summary>
    public static InlandRevenueFile Record(
        int tenantId, int managedFundId, InlandRevenueFileKind kind, int taxYear, int? fundTaxQuarterId, DateOnly periodEnd, int lines,
        int investorNumbersMissing, byte[] sha256, int madeByUserId, string madeByName, DateTimeOffset madeAt)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        if (kind == InlandRevenueFileKind.PeriodicReturn != fundTaxQuarterId.HasValue)
        {
            throw new DomainException("A periodic return names its quarter, and a file of a tax year names none.");
        }

        if (lines < 1 || investorNumbersMissing < 0 || investorNumbersMissing > lines)
        {
            throw new DomainException("A file has a line, and at most as many missing numbers as lines.");
        }

        if (sha256.Length != 32)
        {
            throw new DomainException("The hash of a file is a SHA-256.");
        }

        return new InlandRevenueFile
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            ManagedFundId = managedFundId,
            Kind = kind,
            TaxYear = taxYear,
            FundTaxQuarterId = fundTaxQuarterId,
            PeriodEnd = periodEnd,
            Lines = lines,
            InvestorNumbersMissing = investorNumbersMissing,
            Sha256 = sha256,
            MadeByUserId = madeByUserId,
            MadeByName = madeByName,
            MadeAt = madeAt
        };
    }
}
