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
    public const string ClosedMessage = "The fund is closed.";
    public const string OpenAccountMessage = "Close the accounts of the fund first.";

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
    /// it is valued, and never to a day in the past; a start day left as it is stays valid after it has passed.</summary>
    public void Change(
        string name,
        DateOnly startDate,
        string? supervisorName,
        string? custodianName,
        bool hasAccount,
        DateOnly today)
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
    /// <see cref="ValuedThrough"/>, or to the start day when no day is valued yet, whatever the status of the fund.</summary>
    public void MarkValued(DateOnly day)
    {
        if (day != (ValuedThrough?.AddDays(1) ?? StartDate))
        {
            throw new DomainException("A managed fund is valued one day at a time, from its start day, the day after the last one stored.");
        }

        ValuedThrough = day;
    }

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
