using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>One source of the income of a fund on one day (docs/features/fund-income.md R10 to R17, R23): the row it read, what it
/// counts as and why, and its figures. The amounts are stored and not read back from their source, because the FIF treatment and
/// the rate are part of them. Never changed.</summary>
public class FundIncomeLine
{
    private FundIncomeLine()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public long FundIncomeId { get; private set; }

    public FundIncomeLineKind Kind { get; private set; }

    public FundIncomeLineStatus Status { get; private set; }

    public FundIncomeLineReason? Reason { get; private set; }

    /// <summary>The Instrument of a holding, a dividend or a disposal, and its FIF treatment as it was read.</summary>
    public int? InstrumentId { get; private set; }

    public FifTreatment? Treatment { get; private set; }

    /// <summary>The fund account of the line; none for a charge of the fund.</summary>
    public int? AccountId { get; private set; }

    /// <summary>The line of the stored valuation of the day before that a <see cref="FundIncomeLineKind.Holding"/> line read.</summary>
    public long? StoredValuationLineId { get; private set; }

    /// <summary>The entitlement of a <see cref="FundIncomeLineKind.Dividend"/> line.</summary>
    public long? CorporateActionEntitlementId { get; private set; }

    /// <summary>The Transaction of an <see cref="FundIncomeLineKind.Interest"/> or a <see cref="FundIncomeLineKind.Disposal"/>
    /// line.</summary>
    public int? TransactionId { get; private set; }

    /// <summary>The accrual row of a <see cref="FundIncomeLineKind.ManagementFee"/> or an <see cref="FundIncomeLineKind.Expense"/>
    /// line.</summary>
    public long? FundChargeAccrualId { get; private set; }

    /// <summary>The currency of <see cref="SourceAmount"/>.</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>The figure that the line read, in its own currency; none only for a holding that was not valued (R20).</summary>
    public decimal? SourceAmount { get; private set; }

    public decimal? FxRate { get; private set; }

    public DateOnly? FxDate { get; private set; }

    public string? FxSource { get; private set; }

    /// <summary>In NZD; none if and only if the line is <see cref="FundIncomeLineStatus.NotWorkedOut"/> (R20).</summary>
    public decimal? Amount { get; private set; }

    public decimal? Quantity { get; private set; }

    /// <summary>R11: the value of the holding at the end of the day before, in NZD.</summary>
    public decimal? OpeningValue { get; private set; }

    public decimal? FairDividendRate { get; private set; }

    public DateOnly? ExDay { get; private set; }

    /// <summary>R12: in NZD.</summary>
    public decimal? ImputationCredit { get; private set; }

    /// <summary>R12: in NZD.</summary>
    public decimal? ForeignTax { get; private set; }

    /// <summary>What the totals of the day read (R18, R19).</summary>
    public FundIncomeFigures Figures => new(Status, Amount, ImputationCredit, ForeignTax);

    /// <summary>R11: the holding <paramref name="holding"/> of the stored <paramref name="valuation"/> of the day before the day of
    /// income, folded at the rate row that <paramref name="account"/>, the line of that account in the fund valuation of the day
    /// before, stored. None for a treatment that gives nothing for being held.</summary>
    public static FundIncomeLine? ForHolding(
        FundValuationLine account, StoredValuation valuation, StoredValuationLine holding, FifTreatment treatment)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(valuation);
        ArgumentNullException.ThrowIfNull(holding);
        if (account.TenantId != valuation.TenantId || account.StoredValuationId != valuation.Id || !valuation.Lines.Contains(holding))
        {
            throw new DomainException("A holding line reads the stored valuation that the fund valuation of the day before names.");
        }

        var rule = FundIncomeRules.ForHolding(treatment);
        if (rule == FundIncomeTreatment.NoLine)
        {
            return null;
        }

        var row = account.FxRate is { } stored ? new StoredRate(stored, account.FxDate!.Value, account.FxSource!) : null;
        var rate = new FundIncomeRate(valuation.Currency, row, valuation.Date);
        var line = New(
            valuation.TenantId, FundIncomeLineKind.Holding, valuation.AccountId, valuation.Currency, rule, holding.Value,
            holding.Value is { } value ? rate.Fold(value) : null);
        line.InstrumentId = holding.InstrumentId;
        line.Treatment = treatment;
        line.StoredValuationLineId = holding.Id;
        line.Quantity = holding.Quantity;

        // The amount of the line is the periodic amount on what the value of the holding folds to, and not that value.
        line.OpeningValue = holding.Value is { } worth ? rate.Fold(worth).Value : null;
        if (rule.Status == FundIncomeLineStatus.Income)
        {
            var taxYear = TaxYear.OfDay(valuation.Date.AddDays(1));
            line.FairDividendRate = Tax.FairDividendRate.For(taxYear);
            line.Amount = line.Status == FundIncomeLineStatus.Income
                ? FundIncomeRules.PeriodicAmount(line.OpeningValue!.Value, line.FairDividendRate.Value, TaxYear.DaysIn(taxYear))
                : null;
        }

        return line;
    }

    /// <summary>R12: the <paramref name="entitlement"/> of a fund account to <paramref name="dividend"/>, folded at the
    /// <paramref name="rate"/> of the day of income.</summary>
    public static FundIncomeLine ForDividend(
        CorporateActionEntitlement entitlement, CorporateAction dividend, FifTreatment treatment, FundIncomeRate rate)
    {
        ArgumentNullException.ThrowIfNull(entitlement);
        ArgumentNullException.ThrowIfNull(rate);
        if (entitlement is not { GrossAmount: { } gross, ImputationCredit: { } credit, ForeignTax: { } foreignTax })
        {
            throw new DomainException("Only the entitlement of a dividend is income of a fund.");
        }

        var rule = FundIncomeRules.ForDividend(treatment);
        var source = rule.Status == FundIncomeLineStatus.Income ? gross + credit : gross;
        var fold = rate.Fold(source);
        var line = New(entitlement.TenantId, FundIncomeLineKind.Dividend, entitlement.AccountId, rate.Currency, rule, source, fold);
        line.InstrumentId = dividend.InstrumentId;
        line.Treatment = treatment;
        line.CorporateActionEntitlementId = entitlement.Id;
        line.ExDay = FundValuationRules.ExDay(dividend);
        if (fold.Value is not null)
        {
            line.ImputationCredit = rate.Fold(credit).Value;
            line.ForeignTax = rate.Fold(foreignTax).Value;
        }

        return line;
    }

    /// <summary>R13: interest that the bank paid on the day of income.</summary>
    public static FundIncomeLine ForInterest(Transaction interest, FundIncomeRate rate)
    {
        ArgumentNullException.ThrowIfNull(interest);
        return interest.Type == TransactionType.Interest
            ? OfTransaction(interest, FundIncomeLineKind.Interest, FundIncomeTreatment.Line(FundIncomeLineStatus.Income), rate)
            : throw new DomainException("An interest line reads an Interest Transaction.");
    }

    /// <summary>R14: the proceeds of a sale that was booked on the day of income.</summary>
    public static FundIncomeLine ForDisposal(Transaction sale, FifTreatment treatment, FundIncomeRate rate)
    {
        ArgumentNullException.ThrowIfNull(sale);
        if (sale.Type != TransactionType.Sell)
        {
            throw new DomainException("A disposal line reads a Sell Transaction.");
        }

        var line = OfTransaction(sale, FundIncomeLineKind.Disposal, FundIncomeRules.ForDisposal(treatment), rate);
        line.InstrumentId = sale.SecurityLegs.Single().InstrumentId;
        line.Treatment = treatment;
        return line;
    }

    /// <summary>R15: a fund charge of the day of income, a deduction in full.</summary>
    public static FundIncomeLine ForCharge(FundChargeAccrual accrual)
    {
        ArgumentNullException.ThrowIfNull(accrual);
        var line = New(
            accrual.TenantId,
            accrual.Kind == FundChargeKind.ManagementFee ? FundIncomeLineKind.ManagementFee : FundIncomeLineKind.Expense,
            null, FundTaxSettings.Currency, FundIncomeTreatment.Line(FundIncomeLineStatus.Deduction), accrual.Amount,
            new FundLineFold(FundValuationLineStatus.Counted, null, accrual.Amount));
        line.FundChargeAccrualId = accrual.Id;
        return line;
    }

    private static FundIncomeLine OfTransaction(Transaction transaction, FundIncomeLineKind kind, FundIncomeTreatment rule, FundIncomeRate rate)
    {
        ArgumentNullException.ThrowIfNull(rate);
        var principal = transaction.CashLegs.Single(leg => leg.Role == CashLegRole.Principal);
        var line = New(transaction.TenantId, kind, principal.AccountId, principal.Currency, rule, principal.Amount, rate.Fold(principal.Amount));
        line.TransactionId = transaction.Id;
        return line;
    }

    /// <summary>R20: the line of <paramref name="source"/> under <paramref name="rule"/>. The first reason that applies stands: the
    /// treatment, no value (no <paramref name="fold"/>), no rate.</summary>
    private static FundIncomeLine New(
        int tenantId, FundIncomeLineKind kind, int? accountId, string currency, FundIncomeTreatment rule, decimal? source, FundLineFold? fold)
    {
        if (rule.Status is not { } status)
        {
            throw new DomainException("The income of a fund waits for an Instrument that nobody has classified.");
        }

        var reason = rule.Reason;
        if (status != FundIncomeLineStatus.NotWorkedOut && fold?.Value is null)
        {
            (status, reason) = (FundIncomeLineStatus.NotWorkedOut, fold is null ? FundIncomeLineReason.NotValued : FundIncomeLineReason.NoRate);
        }

        var fx = fold?.Value is null ? null : fold.Fx;
        return new FundIncomeLine
        {
            TenantId = tenantId,
            Kind = kind,
            Status = status,
            Reason = reason,
            AccountId = accountId,
            Currency = currency.Trim(),
            SourceAmount = source,
            FxRate = fx?.Rate,
            FxDate = fx?.AsOfDate,
            FxSource = fx?.Source,
            Amount = status == FundIncomeLineStatus.NotWorkedOut ? null : fold!.Value
        };
    }
}
