using MyWealthV2.Domain.Tax;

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
    public const string LastDayBeforeTodayMessage = "MultiRatePieTo cannot be before today (UTC).";
    public const string LastDayBeforeFirstMessage = "MultiRatePieTo cannot be before MultiRatePieFrom.";
    public const string FirstDayAfterLastMessage = "MultiRatePieFrom cannot be after MultiRatePieTo.";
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

    /// <summary>Fund-limits R24: the last PIE day, through which the firm states that the fund is a multi-rate PIE and not after it;
    /// <c>null</c> while it states none.</summary>
    public DateOnly? MultiRatePieTo { get; private set; }

    /// <summary>With the two below, set with the last PIE day.</summary>
    public int? LastDayStatedByUserId { get; private set; }

    /// <summary>The name as it was then.</summary>
    public string? LastDayStatedByName { get; private set; }

    public DateTimeOffset? LastDayStatedAt { get; private set; }

    /// <summary>Fund-tax-statements R7: the number Inland Revenue gave the fund, when a person stored it. It is no part of the
    /// statement.</summary>
    public IrdNumber? IrdNumber { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R5: the statement of the person <paramref name="by"/> about <paramref name="fund"/>, an Open fund in NZD, from a
    /// day after <paramref name="today"/>.</summary>
    public static FundTaxSettings State(ManagedFund fund, DateOnly multiRatePieFrom, int by, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var settings = new FundTaxSettings { PublicId = Guid.NewGuid(), TenantId = fund.TenantId, ManagedFundId = fund.Id };
        settings.Apply(fund, multiRatePieFrom, by, today, now);
        return settings;
    }

    /// <summary>R5: states another day in the place of one that has not come.</summary>
    public void Change(ManagedFund fund, DateOnly multiRatePieFrom, int by, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fund);
        if (fund.TenantId != TenantId || fund.Id != ManagedFundId)
        {
            throw new DomainException("The tax settings of a fund are changed for their own fund.");
        }

        EnsurePending(today);
        if (multiRatePieFrom > MultiRatePieTo)
        {
            throw new DomainException(FirstDayAfterLastMessage);
        }

        Apply(fund, multiRatePieFrom, by, today, now);
    }

    /// <summary>Fund-limits R24: the last PIE day has passed, and what the settings state is fixed.</summary>
    public bool HasEnded(DateOnly today) => MultiRatePieTo < today;

    /// <summary>Fund-limits R24: why <paramref name="day"/> cannot be the last PIE day; <c>null</c> when it can, and for no day.</summary>
    public string? LastDayRefusal(DateOnly? day, DateOnly today) =>
        day < today ? LastDayBeforeTodayMessage : day < MultiRatePieFrom ? LastDayBeforeFirstMessage : null;

    /// <summary>Fund-limits R24: the firm states that the fund is a multi-rate PIE through <paramref name="day"/> and not after it, or takes
    /// that day away with <c>null</c>. Never after the last PIE day has passed.</summary>
    public void StateLastDay(DateOnly? day, int by, string byName, DateOnly today, DateTimeOffset now)
    {
        if (HasEnded(today))
        {
            throw new FundTaxSettingsEndedException();
        }

        if (LastDayRefusal(day, today) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        MultiRatePieTo = day;
        LastDayStatedByUserId = day is null ? null : by;
        LastDayStatedByName = day is null ? null : byName;
        LastDayStatedAt = day is null ? null : now;
    }

    /// <summary>R5: the day is on or before <paramref name="today"/>.</summary>
    public bool IsInEffect(DateOnly today) => MultiRatePieFrom <= today;

    /// <summary>Fund-limits R3: the fund is a multi-rate PIE on <paramref name="day"/>, as the firm states it.</summary>
    public bool IsTaxedOn(DateOnly day) => MultiRatePieFrom <= day && !(MultiRatePieTo < day);

    /// <summary>R5: refuses the change and the delete of settings in effect.</summary>
    public void EnsurePending(DateOnly today)
    {
        if (IsInEffect(today))
        {
            throw new FundTaxSettingsInEffectException();
        }
    }

    /// <summary>Fund-tax-statements R7: writes the IRD number of the fund, or takes it away. Allowed in every state: the number is no part
    /// of what the settings state, so the day and who stated it stay.</summary>
    public void SetIrdNumber(IrdNumber? number) => IrdNumber = number;

    /// <summary>R5: the refusal of a day for <paramref name="fund"/>, or none.</summary>
    public static string? Refusal(ManagedFund fund, DateOnly multiRatePieFrom, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(fund);
        if (multiRatePieFrom <= today)
        {
            return AfterTodayMessage;
        }

        return multiRatePieFrom < fund.StartDate ? BeforeStartDayMessage : null;
    }

    private void Apply(ManagedFund fund, DateOnly multiRatePieFrom, int by, DateOnly today, DateTimeOffset now)
    {
        fund.EnsureOpen();
        EnsureInNzd(fund);
        if (Refusal(fund, multiRatePieFrom, today) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        MultiRatePieFrom = multiRatePieFrom;
        StatedByUserId = by;
        StatedAt = now;
    }

    /// <summary>R5: throws <see cref="ManagedFundStatusException"/> for a fund in another currency.</summary>
    private static void EnsureInNzd(ManagedFund fund)
    {
        if (fund.BaseCurrency.Trim() != Currency)
        {
            throw new ManagedFundStatusException(CurrencyMessage);
        }
    }
}
