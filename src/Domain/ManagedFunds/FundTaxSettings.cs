namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The firm's statement of how a managed fund is taxed (docs/features/fund-income.md R4 to R6): the day from which it is a
/// multi-rate PIE, at most one record per fund. It is always written before that day and never changes once it has come, so
/// the first day of income never moves. The platform checks nothing of what the firm states.
/// </summary>
public class FundTaxSettings : BaseAuditableEntity
{
    /// <summary>R4: the currency the income of a fund is worked out in, and its decimal places.</summary>
    public const string Currency = "NZD";
    public const int CurrencyDecimals = 2;

    public const string CurrencyMessage = "The income of a fund is worked out for a fund in NZD only.";
    public const string AfterTodayMessage = "MultiRatePieFrom must be after today (UTC).";
    public const string BeforeStartDayMessage = "MultiRatePieFrom cannot be before the start day of the fund.";
    public const string ExistsMessage = "The fund already has tax settings.";

    private FundTaxSettings()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>The first day of income of the fund.</summary>
    public DateOnly MultiRatePieFrom { get; private set; }

    public int StatedByUserId { get; private set; }

    public DateTimeOffset StatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R5: the statement of the person <paramref name="by"/> about <paramref name="fund"/>, an Open fund in NZD, from a
    /// day after <paramref name="today"/>.</summary>
    public static FundTaxSettings State(ManagedFund fund, DateOnly multiRatePieFrom, int by, DateOnly today, DateTimeOffset now) =>
        new();

    /// <summary>R5: states another day in the place of one that has not come.</summary>
    public void Change(ManagedFund fund, DateOnly multiRatePieFrom, int by, DateOnly today, DateTimeOffset now)
    {
    }

    /// <summary>R5: the day is on or before <paramref name="today"/>.</summary>
    public bool IsInEffect(DateOnly today) => false;

    /// <summary>R5: refuses the change and the delete of settings in effect.</summary>
    public void EnsurePending(DateOnly today)
    {
    }

    /// <summary>R5: the refusal of a day for <paramref name="fund"/>, or none.</summary>
    public static string? Refusal(ManagedFund fund, DateOnly multiRatePieFrom, DateOnly today) => null;
}
