using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// A pool of assets that a firm manages and that is not the firm's and not one Customer's
/// (docs/features/managed-funds.md R3–R7). It is a record of a Tenant beside the Customers: no login, no Adviser, no
/// tax profile. One name per Tenant is held by Application and an index.
/// </summary>
public class ManagedFund : BaseAuditableEntity
{
    public const int NameMaxLength = 200;
    public const int SupervisorNameMaxLength = 200;
    public const int CustodianNameMaxLength = 200;

    public const string StartDateInThePastMessage = "StartDate cannot be in the past.";
    public const string StartDateFixedMessage = "The start day cannot change once the fund has an account.";
    public const string StartDateValuedMessage = "The start day cannot change once the fund has been valued.";
    public const string StartDateAfterPieMessage = "The start day cannot be after the day from which the fund is a multi-rate PIE.";
    public const string ClosedMessage = "The fund is closed.";
    public const string OpenAccountMessage = "Close the accounts of the fund first.";
    public const string HasUnitMessage = "The fund already has a unit.";
    public const string NoUnitMessage = "The fund has no unit.";

    /// <summary>Fund-units R8: the highest launch price of a unit.</summary>
    public const decimal MaxLaunchPrice = 1_000_000m;

    private ManagedFund()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>The currency the value and the price of the fund are stated in; never changes (R4).</summary>
    public string BaseCurrency { get; private set; } = string.Empty;

    /// <summary>The first day the fund is valued as a fund (R4).</summary>
    public DateOnly StartDate { get; private set; }

    /// <summary>The supervisor the firm's governing document names; printed, and checked against nothing (R4).</summary>
    public string? SupervisorName { get; private set; }

    /// <summary>The custodian the firm's governing document names; printed, and checked against nothing (R4).</summary>
    public string? CustodianName { get; private set; }

    public ManagedFundStatus Status { get; private set; }

    public bool IsActive
    {
        get => Status == ManagedFundStatus.Open;
        private set { }
    }

    /// <summary>The last UTC day a fund valuation is stored for; <c>null</c> before the first (fund-valuation R6).</summary>
    public DateOnly? ValuedThrough { get; private set; }

    /// <summary>The price of every pricing day on which no unit is on issue; <c>null</c> on a fund with no unit
    /// (fund-units R8).</summary>
    public decimal? LaunchPrice { get; private set; }

    /// <summary>The last UTC day whose unit price is settled; <c>null</c> before the first and on a fund with no unit
    /// (fund-units R33).</summary>
    public DateOnly? PricedThrough { get; private set; }

    /// <summary>The last UTC day whose dealing is done: <see cref="PricedThrough"/>, or the day before it (fund-dealing
    /// R13).</summary>
    public DateOnly? DealtThrough { get; private set; }

    /// <summary>The last UTC day a fund income is stored for; <c>null</c> before the first and on a fund with no tax settings
    /// (fund-income R9).</summary>
    public DateOnly? IncomeThrough { get; private set; }

    /// <summary>Fund-tax R9: the last day whose income is attributed to the unit holders; <c>null</c> before the first, and never
    /// after <see cref="IncomeThrough"/>.</summary>
    public DateOnly? AttributedThrough { get; private set; }

    /// <summary>Fund-limits R8: the last day a fund limit check is stored for; <c>null</c> before the first and on a fund with no
    /// unit.</summary>
    public DateOnly? LimitsCheckedThrough { get; private set; }

    /// <summary>Fund-units R3: the units of the fund are set up.</summary>
    public bool HasUnit => LaunchPrice is not null;

    /// <summary>Fund-units R33: the next day whose price is to be settled.</summary>
    public DateOnly NextDayToPrice => PricedThrough?.AddDays(1) ?? StartDate;

    /// <summary>Fund-units R35: the price of the last day that was valued is held, so the next day cannot be valued.</summary>
    public bool WaitsForPrice => HasUnit && PricedThrough != ValuedThrough;

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R4, R5: an Open fund with no account. <paramref name="today"/> is the current UTC day.</summary>
    public static ManagedFund Open(
        int tenantId,
        string name,
        Currency baseCurrency,
        DateOnly startDate,
        string? supervisorName,
        string? custodianName,
        DateOnly today,
        Guid? publicId = null)
    {
        if (baseCurrency is null || string.IsNullOrWhiteSpace(baseCurrency.Code))
        {
            throw new DomainException("Base currency is required.");
        }

        if (!baseCurrency.IsActive)
        {
            throw new DomainException("Base currency must be enabled.");
        }

        EnsureNotInThePast(startDate, today);
        return new ManagedFund
        {
            TenantId = tenantId,
            Name = NormaliseName(name),
            BaseCurrency = baseCurrency.Code.ToUpperInvariant(),
            StartDate = startDate,
            SupervisorName = OptionalText(supervisorName, SupervisorNameMaxLength, "Supervisor name"),
            CustodianName = OptionalText(custodianName, CustodianNameMaxLength, "Custodian name"),
            PublicId = publicId ?? Guid.NewGuid(),
            Status = ManagedFundStatus.Open
        };
    }

    /// <summary>R6: the whole of the four fields. The start day may change only while the fund has no account and no day of
    /// it is valued, and never to a day in the past; a start day left as it is stays valid after it has passed. It never moves past
    /// <paramref name="multiRatePieFrom"/>, the first day of income of a fund with tax settings (fund-income R5).</summary>
    public void Change(
        string name,
        DateOnly startDate,
        string? supervisorName,
        string? custodianName,
        bool hasAccount,
        DateOnly today,
        DateOnly? multiRatePieFrom = null)
    {
        EnsureOpen();
        var newName = NormaliseName(name);
        var newSupervisorName = OptionalText(supervisorName, SupervisorNameMaxLength, "Supervisor name");
        var newCustodianName = OptionalText(custodianName, CustodianNameMaxLength, "Custodian name");
        if (startDate != StartDate)
        {
            if (hasAccount)
            {
                throw new ManagedFundStartDateException(StartDateFixedMessage);
            }

            if (ValuedThrough is not null)
            {
                throw new ManagedFundStartDateException(StartDateValuedMessage);
            }

            EnsureNotInThePast(startDate, today);
            if (startDate > multiRatePieFrom)
            {
                throw new ManagedFundStartDateException(StartDateAfterPieMessage);
            }
        }

        Name = newName;
        StartDate = startDate;
        SupervisorName = newSupervisorName;
        CustodianName = newCustodianName;
    }

    /// <summary>R12, R17: throws <see cref="ManagedFundStatusException"/> on a Closed fund.</summary>
    public void EnsureOpen()
    {
        if (Status == ManagedFundStatus.Closed)
        {
            throw new ManagedFundStatusException(ClosedMessage);
        }
    }

    /// <summary>R7: refused while an account of the fund is Open; nothing changes on a Closed fund.</summary>
    public void Close(bool hasOpenAccount)
    {
        if (Status == ManagedFundStatus.Closed)
        {
            return;
        }

        if (hasOpenAccount)
        {
            throw new ManagedFundStatusException(OpenAccountMessage);
        }

        Status = ManagedFundStatus.Closed;
    }

    /// <summary>R7: nothing changes on an Open fund.</summary>
    public void Reopen() => Status = ManagedFundStatus.Open;

    /// <summary>Fund-valuation R6: a fund valuation of <paramref name="day"/> was written. Only to the day after
    /// <see cref="ValuedThrough"/>, or to the start day when no day is valued yet, whatever the status of the fund. Not while
    /// the price of the last day is held (fund-units R35), nor before its instructions are dealt (fund-dealing R13).</summary>
    public void MarkValued(DateOnly day)
    {
        if (WaitsForPrice)
        {
            throw new DomainException("A managed fund is not valued past a day whose unit price is not settled.");
        }

        if (WaitsForDealing)
        {
            throw new DomainException("A managed fund is not valued past a day whose instructions are not dealt.");
        }

        if (day != (ValuedThrough?.AddDays(1) ?? StartDate))
        {
            throw new DomainException("A managed fund is valued one day at a time, from its start day, the day after the last one stored.");
        }

        ValuedThrough = day;
    }

    /// <summary>Fund-units R4, R8, R33: once, on an Open fund. A day that is valued already is never priced.
    /// <paramref name="priceDecimals"/> are those of the first row of its pricing settings.</summary>
    public void SetUpUnit(decimal launchPrice, int priceDecimals)
    {
        EnsureOpen();
        EnsureHasNoUnit();
        if (LaunchPriceRefusal(launchPrice, priceDecimals) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        LaunchPrice = launchPrice;
        PricedThrough = ValuedThrough;
        DealtThrough = PricedThrough;
    }

    /// <summary>Fund-units R4: throws <see cref="ManagedFundStatusException"/> on a fund that has a unit.</summary>
    public void EnsureHasNoUnit()
    {
        if (HasUnit)
        {
            throw new ManagedFundStatusException(HasUnitMessage);
        }
    }

    /// <summary>Fund-units R11: throws <see cref="ManagedFundStatusException"/> on a fund with no unit.</summary>
    public void EnsureHasUnit()
    {
        if (!HasUnit)
        {
            throw new ManagedFundStatusException(NoUnitMessage);
        }
    }

    /// <summary>Fund-units R33: the price of <paramref name="day"/> is settled. Only the next day to price, and never a day
    /// that is not valued.</summary>
    public void MarkPriced(DateOnly day)
    {
        if (!HasUnit || WaitsForDealing || day != NextDayToPrice || ValuedThrough is not { } valued || day > valued)
        {
            throw new DomainException("The price of a unit is settled one day at a time, and never for a day that is not valued.");
        }

        PricedThrough = day;
    }

    /// <summary>Fund-dealing R13: the price of the last day that was settled has not been dealt at yet.</summary>
    public bool WaitsForDealing => HasUnit && DealtThrough != PricedThrough;

    /// <summary>Fund-dealing R13: the instructions of <paramref name="day"/> are dealt. Only the last day whose price is
    /// settled, and once.</summary>
    public void MarkDealt(DateOnly day)
    {
        if (!WaitsForDealing || day != PricedThrough)
        {
            throw new DomainException("A managed fund is dealt one day at a time, and only the last day whose price is settled.");
        }

        DealtThrough = day;
    }

    /// <summary>Fund-income R9: the next day whose income is to be worked out, under the tax settings of the fund.</summary>
    public DateOnly NextDayOfIncome(FundTaxSettings settings)
    {
        EnsureOwn(settings);
        return IncomeThrough?.AddDays(1) ?? settings.MultiRatePieFrom;
    }

    /// <summary>Fund-income R9: a fund income of <paramref name="day"/> was written. Only the next day of income, from the day of the
    /// <paramref name="settings"/> on, and never a day that is not valued.</summary>
    public void MarkIncomeWorkedOut(FundTaxSettings settings, DateOnly day)
    {
        if (day != NextDayOfIncome(settings) || !settings.IsTaxedOn(day) || ValuedThrough is not { } valued || day > valued)
        {
            throw new DomainException(
                "The income of a managed fund is worked out one day at a time, and never for a day that is not valued or is after its last PIE day.");
        }

        IncomeThrough = day;
    }

    /// <summary>Fund-tax R9: the next day whose income is to be attributed, under the tax settings of the fund.</summary>
    public DateOnly NextDayToAttribute(FundTaxSettings settings)
    {
        EnsureOwn(settings);
        return AttributedThrough?.AddDays(1) ?? settings.MultiRatePieFrom;
    }

    /// <summary>Fund-tax R9: the income of <paramref name="day"/> is attributed. Only the next day, from the day of the
    /// <paramref name="settings"/> on, and never a day whose income is not worked out.</summary>
    public void MarkAttributed(FundTaxSettings settings, DateOnly day)
    {
        if (day != NextDayToAttribute(settings) || !settings.IsTaxedOn(day) || IncomeThrough is not { } worked || day > worked)
        {
            throw new DomainException("The income of a managed fund is attributed one day at a time, and never before it is worked out.");
        }

        AttributedThrough = day;
    }

    /// <summary>Fund-limits R8: the next day whose limits are to be checked.</summary>
    public DateOnly NextDayToCheckLimits => LimitsCheckedThrough?.AddDays(1) ?? StartDate;

    /// <summary>Fund-limits R8: the check of <paramref name="day"/> was written. Only the next day, and never a day that is not
    /// dealt.</summary>
    public void MarkLimitsChecked(DateOnly day)
    {
        if (!HasUnit || day != NextDayToCheckLimits || DealtThrough is not { } dealt || day > dealt)
        {
            throw new DomainException("The limits of a managed fund are checked one day at a time, and never for a day that is not dealt.");
        }

        LimitsCheckedThrough = day;
    }

    private void EnsureOwn(FundTaxSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.TenantId != TenantId || settings.ManagedFundId != Id)
        {
            throw new DomainException("The income of a managed fund is worked out under its own tax settings.");
        }
    }

    /// <summary>Fund-units R9, R22: the launch price is still above 0 when it is rounded to
    /// <paramref name="priceDecimals"/>.</summary>
    public bool HasLaunchPriceAt(int priceDecimals) =>
        LaunchPrice is not { } launchPrice || decimal.Round(launchPrice, priceDecimals, MidpointRounding.AwayFromZero) > 0m;

    /// <summary>Fund-units R8: the refusal of a launch price, or none.</summary>
    public static string? LaunchPriceRefusal(decimal launchPrice, int priceDecimals) =>
        launchPrice is > 0m and <= MaxLaunchPrice && decimal.Round(launchPrice, priceDecimals) == launchPrice
            ? null
            : $"LaunchPrice must be above 0 and at most 1,000,000, with at most {priceDecimals} decimal places.";

    private static void EnsureNotInThePast(DateOnly startDate, DateOnly today)
    {
        if (startDate < today)
        {
            throw new ManagedFundStartDateException(StartDateInThePastMessage);
        }
    }

    private static string NormaliseName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 1 or > NameMaxLength)
        {
            throw new DomainException($"Name must be 1 to {NameMaxLength} characters.");
        }

        return trimmed;
    }

    private static string? OptionalText(string? value, int maxLength, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= maxLength
            ? trimmed
            : throw new DomainException($"{label} must be 1 to {maxLength} characters.");
    }
}
