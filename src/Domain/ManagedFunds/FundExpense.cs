namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// A cost of running one managed fund other than its management fee: an amount in the base currency for a period of days,
/// spread evenly (docs/features/fund-charges.md R7 to R11). One person enters it and another approves it. An approved one is
/// stopped, never changed, and no day on or before today gains or loses an expense by a write.
/// </summary>
public class FundExpense : BaseAuditableEntity
{
    public const int NameMaxLength = 200;
    public const int MemoMaxLength = 500;
    public const int StopReasonMaxLength = 500;

    /// <summary>R7: from the first day to the last, both counted.</summary>
    public const int MaxDays = 366;

    /// <summary>What the daily amount of an expense of one day can hold.</summary>
    public const decimal MaxAmount = 9_999_999_999.9999m;

    public const string FromMessage = "From must be after today (UTC).";
    public const string ToMessage = "To must be on or after From, and at most 366 days in all.";
    public const string LastDayMessage = "LastDay must be on or after today (UTC) and before the last day of the expense.";
    public const string ApprovedMessage = "This expense is approved and cannot be changed. Stop it and enter another.";
    public const string AlreadyApprovedMessage = "This expense is already approved.";
    public const string SecondPersonMessage = "A fund expense is approved by a second person.";
    public const string FirstDayHasComeMessage = "The first day of this expense has come. Change its days first.";
    public const string NotApprovedMessage = "Only an approved expense can be stopped.";

    private FundExpense()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>What the cost is for.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>The base currency of the fund.</summary>
    public string Currency { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public DateOnly From { get; private set; }

    public DateOnly To { get; private set; }

    /// <summary>The last day it accrues on: <see cref="To"/> until it is stopped (R10).</summary>
    public DateOnly LastDay { get; private set; }

    /// <summary>R7: what each of its days accrues, to 8 decimals; a stop does not change it.</summary>
    public decimal DailyAmount { get; private set; }

    public FundExpenseStatus Status { get; private set; }

    public string? Memo { get; private set; }

    public int EnteredByUserId { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }

    public int? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public int? StoppedByUserId { get; private set; }

    public DateTimeOffset? StoppedAt { get; private set; }

    public string? StopReason { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R7: the days of its period.</summary>
    public int Days => FundChargeRules.Days(From, To);

    /// <summary>R8: a Proposed expense of <paramref name="fund"/>, from a day after <paramref name="today"/>.
    /// <paramref name="currencyDecimals"/> are those of the base currency.</summary>
    public static FundExpense Enter(
        ManagedFund fund, FundExpenseTerms terms, int currencyDecimals, int byUserId, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var expense = new FundExpense
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            Currency = fund.BaseCurrency.Trim(),
            Status = FundExpenseStatus.Proposed
        };
        expense.Apply(terms, currencyDecimals, byUserId, today, now);
        return expense;
    }

    /// <summary>R8: replaces the whole of a Proposed expense; <paramref name="byUserId"/> becomes the person who entered
    /// it.</summary>
    public void Change(FundExpenseTerms terms, int currencyDecimals, int byUserId, DateOnly today, DateTimeOffset now)
    {
        EnsureProposed();
        Apply(terms, currencyDecimals, byUserId, today, now);
    }

    /// <summary>R8: refuses the change and the delete of an Approved expense.</summary>
    public void EnsureProposed()
    {
        if (Status != FundExpenseStatus.Proposed)
        {
            throw new FundExpenseStatusException(ApprovedMessage);
        }
    }

    /// <summary>R9: by a person other than the one who entered it, before its first day.</summary>
    public void Approve(int byUserId, DateOnly today, DateTimeOffset now)
    {
        if (Status != FundExpenseStatus.Proposed)
        {
            throw new FundExpenseStatusException(AlreadyApprovedMessage);
        }

        if (byUserId == EnteredByUserId)
        {
            throw new FundExpenseStatusException(SecondPersonMessage);
        }

        if (From <= today)
        {
            throw new FundExpenseDayException(FirstDayHasComeMessage);
        }

        Status = FundExpenseStatus.Approved;
        ApprovedByUserId = byUserId;
        ApprovedAt = now;
    }

    /// <summary>R10: it accrues through <paramref name="lastDay"/> only, a day that has not passed. A day before
    /// <see cref="From"/> means that it never accrues.</summary>
    public void Stop(DateOnly lastDay, string reason, int byUserId, DateOnly today, DateTimeOffset now)
    {
        if (Status != FundExpenseStatus.Approved)
        {
            throw new FundExpenseStatusException(NotApprovedMessage);
        }

        if (lastDay < today || lastDay >= LastDay)
        {
            throw new FundExpenseDayException(LastDayMessage);
        }

        StopReason = Text(reason, StopReasonMaxLength, "Reason");
        LastDay = lastDay;
        StoppedByUserId = byUserId;
        StoppedAt = now;
    }

    /// <summary>R11: Approved, and a day from <see cref="From"/> to <see cref="LastDay"/>.</summary>
    public bool AccruesOn(DateOnly day) => Status == FundExpenseStatus.Approved && day >= From && day <= LastDay;

    /// <summary>R7: above 0, with at most <paramref name="currencyDecimals"/> decimals.</summary>
    public static bool IsAmount(decimal amount, int currencyDecimals) =>
        amount is > 0m and <= MaxAmount && decimal.Round(amount, currencyDecimals) == amount;

    public static string AmountMessage(int currencyDecimals) =>
        $"Amount must be above 0 and at most 9,999,999,999.9999, with at most {currencyDecimals} decimal places.";

    private void Apply(FundExpenseTerms terms, int currencyDecimals, int byUserId, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(terms);
        var name = Text(terms.Name, NameMaxLength, "Name");
        var memo = string.IsNullOrWhiteSpace(terms.Memo) ? null : Text(terms.Memo, MemoMaxLength, "Memo");
        if (!IsAmount(terms.Amount, currencyDecimals))
        {
            throw new DomainException(AmountMessage(currencyDecimals));
        }

        if (terms.From <= today)
        {
            throw new DomainException(FromMessage);
        }

        if (FundChargeRules.Days(terms.From, terms.To) is < 1 or > MaxDays)
        {
            throw new DomainException(ToMessage);
        }

        Name = name;
        Memo = memo;
        Amount = terms.Amount;
        From = terms.From;
        To = terms.To;
        LastDay = terms.To;
        DailyAmount = FundChargeRules.DailyAmount(terms.Amount, Days);
        EnteredByUserId = byUserId;
        EnteredAt = now;
    }

    private static string Text(string? value, int maxLength, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length >= 1 && trimmed.Length <= maxLength
            ? trimmed
            : throw new DomainException($"{label} must be 1 to {maxLength} characters.");
    }
}
