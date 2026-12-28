namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// A dated row of what a firm states that a managed fund aims to hold (docs/features/fund-update.md R7, R8): a whole percentage per
/// asset category, adding up to 100. The first row has no <see cref="EffectiveFrom"/> and holds from the fund's first day. A row in
/// effect never changes.
/// </summary>
public class FundTargetInvestmentMix : BaseEntity
{
    private readonly List<FundTargetInvestmentMixRow> _rows = [];

    private FundTargetInvestmentMix()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>The first day of the row; <c>null</c> on the first row of the fund.</summary>
    public DateOnly? EffectiveFrom { get; private set; }

    public int CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<FundTargetInvestmentMixRow> Rows => _rows;
}

/// <summary>The part of a target investment mix in one asset category (R7).</summary>
public class FundTargetInvestmentMixRow : BaseEntity
{
    private FundTargetInvestmentMixRow()
    {
    }

    public int TenantId { get; private set; }

    public int FundTargetInvestmentMixId { get; private set; }

    public AssetCategory Category { get; private set; }

    public int Percent { get; private set; }
}
