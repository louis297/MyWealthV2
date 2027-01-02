namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The tax of the unit holders of a managed fund for one quarter (docs/features/fund-tax.md R13 to R24, R29): a line per Account
/// that was attributed income in it. Worked out once, when every day of it is attributed; held while a day of income is not
/// complete, until a person releases it; applied at the price of a pricing day; and paid by the firm, which records the bank's
/// line. In NZD.
/// </summary>
public class FundTaxQuarter : BaseAuditableEntity
{
    public const int ReleaseReasonMaxLength = 500;

    public const string NotHeldMessage = "This quarter is not held.";
    public const string NoPaymentMessage = "This quarter has no payment to record.";
    public const string NotAppliedMessage = "This quarter is not applied.";

    private readonly List<FundTaxLine> _lines = [];

    private FundTaxQuarter()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public int TaxYear { get; private set; }

    /// <summary>1 to 4: April to June, to January to March.</summary>
    public int Quarter { get; private set; }

    public DateOnly From { get; private set; }

    public DateOnly To { get; private set; }

    public FundTaxQuarterStatus Status { get; private set; }

    /// <summary>R14: every day of it is complete.</summary>
    public bool Complete { get; private set; }

    /// <summary>R18: with the two below, set by a release.</summary>
    public string? ReleaseReason { get; private set; }

    public int? ReleasedByUserId { get; private set; }

    public DateTimeOffset? ReleasedAt { get; private set; }

    /// <summary>The sum over the lines.</summary>
    public decimal AttributedAmount { get; private set; }

    /// <summary>R24: the pricing day it was applied on, set with the fields below.</summary>
    public DateOnly? AppliedDay { get; private set; }

    public decimal? Price { get; private set; }

    public DateTimeOffset? AppliedAt { get; private set; }

    public int? AppliedRunId { get; private set; }

    public decimal? UnitsCancelled { get; private set; }

    public decimal? UnitsIssued { get; private set; }

    /// <summary>R24: above 0 what the fund owes Inland Revenue, below 0 what it is owed.</summary>
    public decimal? TaxPayable { get; private set; }

    /// <summary>R29: the sum of what payments settled of it, with the sign of <see cref="TaxPayable"/>.</summary>
    public decimal PaidAmount { get; private set; }

    /// <summary>R29: the size of what is not settled yet; 0 before it is applied.</summary>
    public decimal Outstanding => throw new NotImplementedException();

    public FundTaxPaymentStatus PaymentStatus { get; private set; }

    /// <summary>R29: the bank's line, set with the three below.</summary>
    public int? PaymentStatementLineId { get; private set; }

    public int? PaymentTransactionId { get; private set; }

    public int? PaymentRecordedByUserId { get; private set; }

    public DateTimeOffset? PaymentRecordedAt { get; private set; }

    public int WorkedOutRunId { get; private set; }

    public DateTimeOffset WorkedOutAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<FundTaxLine> Lines => _lines;

    /// <summary>R40: what a person can do with it now.</summary>
    public IReadOnlyList<FundTaxQuarterStep> Allowed => this switch
    {
        { Status: FundTaxQuarterStatus.Held } => [FundTaxQuarterStep.Release],
        { PaymentStatus: FundTaxPaymentStatus.Due } => [FundTaxQuarterStep.RecordPayment, FundTaxQuarterStep.MakeExitNotices],
        { Status: FundTaxQuarterStatus.Applied } => [FundTaxQuarterStep.MakeExitNotices],
        _ => []
    };

    /// <summary>R14: the quarter <paramref name="period"/> of <paramref name="fund"/> from its lines. <paramref name="complete"/>:
    /// no day of it is incomplete. The only way to build one.</summary>
    public static FundTaxQuarter WorkOut(
        ManagedFund fund, FundTaxPeriod period, bool complete, IReadOnlyCollection<FundTaxLineInput> lines, int runId,
        DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(lines);
        fund.EnsureHasUnit();
        if (fund.AttributedThrough is not { } attributed || attributed < period.To)
        {
            throw new DomainException("The tax of a quarter is worked out when every day of it is attributed.");
        }

        if (lines.Select(line => line.AccountId).Distinct().Count() != lines.Count)
        {
            throw new DomainException("An account has one tax line in a quarter.");
        }

        var quarter = new FundTaxQuarter
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            TaxYear = period.TaxYear,
            Quarter = period.Quarter,
            From = period.From,
            To = period.To,
            Status = complete ? FundTaxQuarterStatus.Ready : FundTaxQuarterStatus.Held,
            Complete = complete,
            AttributedAmount = lines.Sum(line => line.AttributedAmount),
            WorkedOutRunId = runId,
            WorkedOutAt = at
        };
        quarter._lines.AddRange(lines.OrderBy(line => line.AccountId).Select(line => FundTaxLine.WorkOut(quarter, line)));
        return quarter;
    }

    /// <summary>R18: a person has it applied as it was worked out.</summary>
    public void Release(string reason, int byUserId, DateTimeOffset now)
    {
        if (Status != FundTaxQuarterStatus.Held)
        {
            throw new FundTaxQuarterStatusException(NotHeldMessage);
        }

        var text = reason?.Trim() ?? string.Empty;
        if (text.Length is < 1 or > ReleaseReasonMaxLength)
        {
            throw new DomainException($"Reason must be 1 to {ReleaseReasonMaxLength} characters.");
        }

        Status = FundTaxQuarterStatus.Ready;
        ReleaseReason = text;
        ReleasedByUserId = byUserId;
        ReleasedAt = now;
    }

    /// <summary>R24: every line has its outcome, and the dealing of <paramref name="day"/> ends.</summary>
    public void MarkApplied(DateOnly day, decimal price, int runId, DateTimeOffset at)
    {
        if (Status != FundTaxQuarterStatus.Ready || _lines.Any(line => line.Outcome is null))
        {
            throw new DomainException("A quarter is applied once, when it is ready and each of its lines has its outcome.");
        }

        Status = FundTaxQuarterStatus.Applied;
        AppliedDay = day;
        Price = price;
        AppliedRunId = runId;
        AppliedAt = at;
        UnitsIssued = _lines.Where(line => line.Outcome == FundTaxLineOutcome.UnitsIssued).Sum(line => line.Units!.Value);
        UnitsCancelled = _lines.Sum(line => line.Units!.Value) - UnitsIssued;
        TaxPayable = _lines.Sum(line => line.Amount!.Value);
        PaymentStatus = TaxPayable == 0m ? FundTaxPaymentStatus.None : FundTaxPaymentStatus.Due;
        AddDomainEvent(new FundTaxQuarterApplied(TenantId, PublicId, at));
    }

    /// <summary>Fund-tax-statements R26, R33: refuses a quarter that is not applied yet.</summary>
    public void EnsureApplied()
    {
        if (Status != FundTaxQuarterStatus.Applied)
        {
            throw new FundTaxQuarterStatusException(NotAppliedMessage);
        }
    }

    /// <summary>R29: refuses a quarter that has nothing to pay, or whose payment is recorded.</summary>
    public void EnsurePaymentDue()
    {
        if (PaymentStatus != FundTaxPaymentStatus.Due)
        {
            throw new FundTaxQuarterStatusException(NoPaymentMessage);
        }
    }

    /// <summary>R29: a payment settles <paramref name="amount"/> of it, a size. With nothing outstanding any more it is recorded.</summary>
    public void Settle(decimal amount, DateTimeOffset now) => throw new NotImplementedException();

    /// <summary>R29: the bank's line <paramref name="statementLineId"/> paid it, and <paramref name="transactionId"/> is its entry on
    /// the fund's account.</summary>
    public void RecordPayment(int statementLineId, int transactionId, int byUserId, DateTimeOffset now)
    {
        EnsurePaymentDue();
        PaymentStatus = FundTaxPaymentStatus.Recorded;
        PaymentStatementLineId = statementLineId;
        PaymentTransactionId = transactionId;
        PaymentRecordedByUserId = byUserId;
        PaymentRecordedAt = now;
    }
}
