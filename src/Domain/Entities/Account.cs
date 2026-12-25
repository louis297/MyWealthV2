using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

public class Account : BaseAuditableEntity
{
    public const int NameMaxLength = 200;

    private Account()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer the account belongs to; null on an account of a managed fund (managed-funds R10).</summary>
    public int? CustomerId { get; private set; }

    /// <summary>The managed fund the account belongs to; null on an account of a Customer (managed-funds R10). An account
    /// has exactly one owner, set when it is opened and never changed.</summary>
    public int? ManagedFundId { get; private set; }

    /// <summary>Managed-funds R11: the owner is a managed fund.</summary>
    public bool IsFundAccount => ManagedFundId is not null;

    public string Name { get; private set; } = string.Empty;

    public AccountType Type { get; private set; }

    /// <summary>Interest-run R19: the last UTC day this account was accrued through; null before the first time.</summary>
    public DateOnly? InterestAccruedThrough { get; private set; }

    /// <summary>Valuation-run R5: the last UTC day a stored valuation exists for; null before the first. On an External
    /// account never after the close date of its Tenant (closed-day-valuations R6).</summary>
    public DateOnly? ValuedThrough { get; private set; }

    /// <summary>Advisory-fee-accrual R17: the last UTC day the advisory fee was accrued through; null before the first
    /// time. Only on a Custodial account, and never after <see cref="ValuedThrough"/>.</summary>
    public DateOnly? AdvisoryFeeAccruedThrough { get; private set; }

    /// <summary>Dividends R17: the standing election to reinvest dividends under a plan; only on a Custodial account.</summary>
    public bool ReinvestDividends { get; private set; }

    /// <summary>Dividends R17: who last changed the election, and when.</summary>
    public int? ReinvestDividendsChangedByUserId { get; private set; }

    public DateTimeOffset? ReinvestDividendsChangedAt { get; private set; }

    public CustodyMode CustodyMode { get; private set; }

    public AccountStatus Status { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    /// <summary>Set once on a Custodial account, never on an External one (client-money-accounts R14, R18).</summary>
    public DepositReference? DepositReference { get; private set; }

    public bool IsActive
    {
        get => Status == AccountStatus.Open;
        private set { }
    }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>Managed-funds R28 (a): the entitlement of a fund account never reinvests.</summary>
    public const string FundReinvestmentMessage = "Dividends are not reinvested on a fund account.";

    /// <summary>Custody modes R3: a Custodial account is a Brokerage account.</summary>
    public const string CustodialTypeMessage = "A Custodial account must be a Brokerage account.";

    public static Account Create(
        int tenantId,
        int customerId,
        string name,
        AccountType type,
        CustodyMode custodyMode,
        Currency currency,
        DepositReference? depositReference = null,
        Guid? publicId = null)
    {
        EnsureCurrency(currency);
        if (custodyMode == CustodyMode.Custodial && type != AccountType.Brokerage)
        {
            throw new DomainException(CustodialTypeMessage);
        }

        // Client money accounts R14: a Custodial account has a deposit reference, an External account has none.
        if (custodyMode == CustodyMode.Custodial && depositReference is null)
        {
            throw new DomainException("A Custodial account needs a deposit reference.");
        }

        if (custodyMode == CustodyMode.External && depositReference is not null)
        {
            throw new DomainException("An External account has no deposit reference.");
        }

        var account = new Account
        {
            TenantId = tenantId,
            CustomerId = customerId,
            Name = NormaliseName(name),
            Type = type,
            CustodyMode = custodyMode,
            Currency = currency.Code,
            DepositReference = depositReference,
            PublicId = publicId ?? Guid.NewGuid(),
            Status = AccountStatus.Open
        };
        account.AddDomainEvent(new AccountOpened(account));
        return account;
    }

    /// <summary>Managed-funds R11, R12: an account of a managed fund. It is Custodial and Brokerage, and has a deposit
    /// reference as every Custodial account has.</summary>
    public static Account CreateForFund(
        int tenantId,
        int managedFundId,
        string name,
        Currency currency,
        DepositReference depositReference,
        Guid? publicId = null)
    {
        EnsureCurrency(currency);
        if (depositReference is null)
        {
            throw new DomainException("A Custodial account needs a deposit reference.");
        }

        var account = new Account
        {
            TenantId = tenantId,
            ManagedFundId = managedFundId,
            Name = NormaliseName(name),
            Type = AccountType.Brokerage,
            CustodyMode = CustodyMode.Custodial,
            Currency = currency.Code,
            DepositReference = depositReference,
            PublicId = publicId ?? Guid.NewGuid(),
            Status = AccountStatus.Open
        };
        account.AddDomainEvent(new AccountOpened(account));
        return account;
    }

    /// <summary>Interest-run R19: the account was accrued through <paramref name="through"/>. Only moves forward; only
    /// on a Custodial account.</summary>
    public void MarkInterestAccrued(DateOnly through)
    {
        if (CustodyMode != CustodyMode.Custodial)
        {
            throw new DomainException("Only a Custodial account is accrued.");
        }

        if (InterestAccruedThrough is { } current && through < current)
        {
            throw new DomainException("An account's interest is never accrued back to an earlier day.");
        }

        InterestAccruedThrough = through;
    }

    /// <summary>Valuation-run R5, closed-day-valuations R6: a stored valuation of <paramref name="day"/> was written. Only
    /// to the day after <see cref="ValuedThrough"/>; the first day is checked by the caller, which knows it. On an
    /// External account only to a closed day: <paramref name="closedThrough"/>, the close date of the Tenant, is set and
    /// not before <paramref name="day"/>. A Custodial account does not read it.</summary>
    public void MarkValued(DateOnly day, DateOnly? closedThrough)
    {
        if (CustodyMode == CustodyMode.External && (closedThrough is not { } closed || day > closed))
        {
            throw new DomainException("An External account is valued only for a closed day.");
        }

        if (ValuedThrough is { } current && day != current.AddDays(1))
        {
            throw new DomainException("An account is valued one day at a time, the day after the last one stored.");
        }

        ValuedThrough = day;
    }

    /// <summary>Advisory-fee-accrual R17: the account was accrued through <paramref name="through"/>. Only moves forward,
    /// only on a Custodial account, and never after <see cref="ValuedThrough"/>.</summary>
    public void MarkAdvisoryFeeAccrued(DateOnly through)
    {
        if (CustodyMode != CustodyMode.Custodial)
        {
            throw new DomainException("Only a Custodial account is accrued an advisory fee.");
        }

        if (ValuedThrough is not { } valued || through > valued)
        {
            throw new DomainException("An account is accrued an advisory fee only through a day it has a stored valuation for.");
        }

        if (AdvisoryFeeAccruedThrough is { } current && through < current)
        {
            throw new DomainException("An account's advisory fee is never accrued back to an earlier day.");
        }

        AdvisoryFeeAccruedThrough = through;
    }

    /// <summary>Dividends R17: the standing reinvestment election, set by <paramref name="byUserId"/>.</summary>
    public void SetDividendReinvestment(bool reinvest, int byUserId, DateTimeOffset at)
    {
        if (CustodyMode != CustodyMode.Custodial)
        {
            throw new DomainException("Dividends are reinvested only on a Custodial account.");
        }

        if (IsFundAccount)
        {
            throw new DomainException(FundReinvestmentMessage);
        }

        if (Status != AccountStatus.Open)
        {
            throw new DomainException("Cannot change the election of a closed account. Reopen the account first.");
        }

        ReinvestDividends = reinvest;
        ReinvestDividendsChangedByUserId = byUserId;
        ReinvestDividendsChangedAt = at.ToUniversalTime();
    }

    public void Rename(string name)
    {
        Name = NormaliseName(name);
    }

    public void Close()
    {
        if (Status == AccountStatus.Closed)
        {
            return;
        }

        Status = AccountStatus.Closed;
        AddDomainEvent(new AccountClosed(this));
    }

    public void Reopen()
    {
        if (Status == AccountStatus.Open)
        {
            return;
        }

        Status = AccountStatus.Open;
        AddDomainEvent(new AccountReopened(this));
    }

    private static string NormaliseName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 1 or > NameMaxLength)
        {
            throw new DomainException("Name is required.");
        }

        return trimmed;
    }

    private static void EnsureCurrency(Currency currency)
    {
        if (currency is null || string.IsNullOrWhiteSpace(currency.Code))
        {
            throw new DomainException("Currency is required.");
        }
    }
}
