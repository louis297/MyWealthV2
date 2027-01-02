using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The net asset value of one managed fund at the end of one UTC day, in the fund's base currency, as the valuation run
/// stored it (docs/features/fund-valuation.md R2, R19), with its lines, the run that stored it and when. Never changed
/// after it is stored (R20).
/// </summary>
public class FundValuation
{
    private readonly List<FundValuationLine> _lines = [];

    private FundValuation()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly Date { get; private set; }

    public string BaseCurrency { get; private set; } = string.Empty;

    /// <summary>The sum of the values of the <see cref="FundValuationLineStatus.Counted"/> asset lines (R13).</summary>
    public decimal Assets { get; private set; }

    public decimal Liabilities { get; private set; }

    public decimal NetAssetValue { get; private set; }

    /// <summary>R14: every line is counted, and every stored valuation it read is complete.</summary>
    public bool Complete { get; private set; }

    public int IncompleteLines { get; private set; }

    public int ValuationRunId { get; private set; }

    public DateTimeOffset ValuedAt { get; private set; }

    public IReadOnlyList<FundValuationLine> Lines => _lines;

    /// <summary>R13, R14, R19: the fund valuation of <paramref name="fund"/> and <paramref name="day"/> from its
    /// <paramref name="lines"/>, stored by the run <paramref name="runId"/> at <paramref name="at"/>. The only way to build
    /// one.</summary>
    public static FundValuation From(
        ManagedFund fund, DateOnly day, IReadOnlyCollection<FundValuationLine> lines, int runId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Any(line => line.TenantId != fund.TenantId))
        {
            throw new DomainException("A fund valuation counts lines of its own tenant only.");
        }

        var assets = AssetsOf(lines);
        var liabilities = Total(lines, FundValuationLineSide.Liability);
        var incomplete = lines.Count(line => line.IsIncomplete);
        var valuation = new FundValuation
        {
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            Date = day,
            BaseCurrency = fund.BaseCurrency.Trim(),
            Assets = assets,
            Liabilities = liabilities,
            NetAssetValue = assets - liabilities,
            Complete = incomplete == 0,
            IncompleteLines = incomplete,
            ValuationRunId = runId,
            ValuedAt = at
        };
        valuation._lines.AddRange(lines);
        return valuation;
    }

    /// <summary>Fund-charges R13: the assets of <paramref name="lines"/>, which the charges of the day are worked out on before
    /// their own lines exist.</summary>
    public static decimal AssetsOf(IEnumerable<FundValuationLine> lines) => Total(lines, FundValuationLineSide.Asset);

    private static decimal Total(IEnumerable<FundValuationLine> lines, FundValuationLineSide side) =>
        lines.Where(line => line.Side == side && line.Status == FundValuationLineStatus.Counted).Sum(line => line.Value!.Value);
}

/// <summary>One line of a fund valuation (docs/features/fund-valuation.md R8, R11, R12): the row it read, its amount in its
/// own currency, and its value in the base currency with the rate row it used. The figures of the row it read are not
/// copied: neither a stored valuation nor the source amounts of an entitlement ever change (R19).</summary>
public class FundValuationLine
{
    /// <summary>The stored valuation this line read was not complete. Read once, when the totals are worked out.</summary>
    private bool _sourceIsIncomplete;

    private FundValuationLine()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public long FundValuationId { get; private set; }

    public FundValuationLineKind Kind { get; private set; }

    /// <summary>The fund account the line is about; none for a charge of the fund, which is on no account until it is paid
    /// (fund-charges R19).</summary>
    public int? AccountId { get; private set; }

    /// <summary>The stored valuation an <see cref="FundValuationLineKind.Account"/> line read.</summary>
    public long? StoredValuationId { get; private set; }

    /// <summary>The entitlement a <see cref="FundValuationLineKind.DividendReceivable"/> line read.</summary>
    public long? CorporateActionEntitlementId { get; private set; }

    /// <summary>The dealing settlement an <see cref="FundValuationLineKind.ApplicationsReceivable"/>, a
    /// <see cref="FundValuationLineKind.RedemptionsPayable"/> or a <see cref="FundValuationLineKind.CompensationPayable"/> line
    /// read.</summary>
    public int? DealingSettlementId { get; private set; }

    /// <summary>The expense of an <see cref="FundValuationLineKind.ExpensePayable"/> line.</summary>
    public int? FundExpenseId { get; private set; }

    /// <summary>The pricing error of a <see cref="FundValuationLineKind.CompensationReceivable"/> line.</summary>
    public int? PricingErrorId { get; private set; }

    /// <summary>Fund-tax R27: the quarter whose tax the fund owes Inland Revenue, or is owed by it.</summary>
    public int? FundTaxQuarterId { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public FundValuationLineStatus Status { get; private set; }

    public decimal? FxRate { get; private set; }

    public DateOnly? FxDate { get; private set; }

    public string? FxSource { get; private set; }

    public decimal? Value { get; private set; }

    public FundValuationLineSide Side => SideOf(Kind);

    /// <summary>R14: the line is not counted, or the stored valuation it read left something out.</summary>
    internal bool IsIncomplete => Status != FundValuationLineStatus.Counted || _sourceIsIncomplete;

    /// <summary>R13: the side of a kind.</summary>
    public static FundValuationLineSide SideOf(FundValuationLineKind kind) => kind switch
    {
        FundValuationLineKind.Account or FundValuationLineKind.DividendReceivable
            or FundValuationLineKind.ApplicationsReceivable or FundValuationLineKind.CompensationReceivable
            or FundValuationLineKind.TaxReceivable => FundValuationLineSide.Asset,
        FundValuationLineKind.RedemptionsPayable or FundValuationLineKind.ManagementFeePayable
            or FundValuationLineKind.ExpensePayable or FundValuationLineKind.CompensationPayable
            or FundValuationLineKind.TaxPayable => FundValuationLineSide.Liability,
        _ => throw new DomainException("Unknown fund valuation line kind.")
    };

    /// <summary>R8: the line of a fund account: the total of its stored valuation of the day, as stored.</summary>
    public static FundValuationLine ForAccount(StoredValuation valuation, FundLineFold fold)
    {
        ArgumentNullException.ThrowIfNull(valuation);
        var line = New(valuation.TenantId, FundValuationLineKind.Account, valuation.AccountId, valuation.Currency, valuation.Total, fold);
        line.StoredValuationId = valuation.Id;
        line._sourceIsIncomplete = !valuation.Complete;
        return line;
    }

    /// <summary>R11: the line of a dividend that has gone ex and is not booked, in its quote
    /// <paramref name="currency"/>.</summary>
    public static FundValuationLine ForDividend(CorporateActionEntitlement entitlement, string currency, FundLineFold fold)
    {
        var line = New(
            entitlement.TenantId, FundValuationLineKind.DividendReceivable, entitlement.AccountId, currency,
            FundValuationRules.DividendAmount(entitlement), fold);
        line.CorporateActionEntitlementId = entitlement.Id;
        return line;
    }

    /// <summary>Fund-dealing R32, fund-pricing-errors R34: the line of a settlement whose money is not booked on the account of the fund in its base
    /// currency, <paramref name="accountId"/>.</summary>
    public static FundValuationLine ForSettlement(DealingSettlement settlement, int accountId, FundLineFold fold)
    {
        ArgumentNullException.ThrowIfNull(settlement);
        var line = New(
            settlement.TenantId,
            settlement.Direction switch
            {
                DealingDirection.Applications => FundValuationLineKind.ApplicationsReceivable,
                DealingDirection.Redemptions => FundValuationLineKind.RedemptionsPayable,
                DealingDirection.Compensation => FundValuationLineKind.CompensationPayable,
                _ => throw new DomainException("Unknown direction of a dealing settlement.")
            },
            accountId, settlement.Currency, settlement.Amount, fold);
        line.DealingSettlementId = settlement.Id;
        return line;
    }

    /// <summary>Fund-pricing-errors R34: what the firm owes the fund for <paramref name="error"/> and has not reached the account of
    /// the fund in its base currency, <paramref name="accountId"/>.</summary>
    public static FundValuationLine ForFirmPayment(PricingError error, int accountId)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (error.Status != PricingErrorStatus.Applied || error.FirmPaymentAmount <= 0m)
        {
            throw new DomainException("The firm owes the fund for a pricing error that is applied and has an amount to pay.");
        }

        var line = New(
            error.TenantId, FundValuationLineKind.CompensationReceivable, accountId, error.Currency, error.FirmPaymentAmount,
            new FundLineFold(FundValuationLineStatus.Counted, null, error.FirmPaymentAmount));
        line.PricingErrorId = error.Id;
        return line;
    }

    /// <summary>Fund-tax R27: the tax of <paramref name="quarter"/> that the fund owes Inland Revenue, or is owed by it, and that has
    /// not left or reached the account of the fund in its base currency, <paramref name="accountId"/>: its size less the
    /// <paramref name="settled"/> that is booked. <c>null</c> when nothing is left.</summary>
    public static FundValuationLine? ForTax(FundTaxQuarter quarter, decimal settled, int accountId, string baseCurrency)
    {
        ArgumentNullException.ThrowIfNull(quarter);
        if (quarter.TaxPayable is not { } payable || payable == 0m)
        {
            throw new DomainException("Tax is owed for a quarter that is applied and has an amount to pay.");
        }

        var amount = Math.Abs(payable) - settled;
        if (settled < 0m || amount < 0m)
        {
            throw new DomainException("No more of the tax of a quarter is settled than it has.");
        }

        if (amount == 0m)
        {
            return null;
        }

        var line = New(
            quarter.TenantId, payable > 0m ? FundValuationLineKind.TaxPayable : FundValuationLineKind.TaxReceivable, accountId, baseCurrency, amount,
            new FundLineFold(FundValuationLineStatus.Counted, null, amount));
        line.FundTaxQuarterId = quarter.Id;
        return line;
    }

    /// <summary>Fund-charges R18, R19: the management fee that <paramref name="fund"/> has accrued and not paid,
    /// <paramref name="payable"/>, in its base currency. <c>null</c> when it is 0.</summary>
    public static FundValuationLine? ForManagementFee(ManagedFund fund, decimal payable)
    {
        ArgumentNullException.ThrowIfNull(fund);
        return Payable(fund.TenantId, FundValuationLineKind.ManagementFeePayable, fund.BaseCurrency, payable);
    }

    /// <summary>Fund-charges R18, R19: what <paramref name="expense"/> has accrued and not been paid; see
    /// <see cref="ForManagementFee"/>.</summary>
    public static FundValuationLine? ForExpense(FundExpense expense, decimal payable)
    {
        ArgumentNullException.ThrowIfNull(expense);
        var line = Payable(expense.TenantId, FundValuationLineKind.ExpensePayable, expense.Currency, payable);
        if (line is not null)
        {
            line.FundExpenseId = expense.Id;
        }

        return line;
    }

    /// <summary>A charge is owed in the base currency, so its line is counted with no rate.</summary>
    private static FundValuationLine? Payable(int tenantId, FundValuationLineKind kind, string currency, decimal payable)
    {
        var line = New(tenantId, kind, null, currency, payable, new FundLineFold(FundValuationLineStatus.Counted, null, payable));
        return payable == 0m ? null : line;
    }

    private static FundValuationLine New(
        int tenantId, FundValuationLineKind kind, int? accountId, string currency, decimal amount, FundLineFold fold)
    {
        ArgumentNullException.ThrowIfNull(fold);
        if (amount < 0m)
        {
            throw new DomainException("The amount of a fund valuation line is 0 or more.");
        }

        if ((fold.Status == FundValuationLineStatus.Counted) != (fold.Value is not null))
        {
            throw new DomainException("A fund valuation line has a value if and only if it is Counted.");
        }

        return new FundValuationLine
        {
            TenantId = tenantId,
            Kind = kind,
            AccountId = accountId,
            Currency = currency.Trim(),
            Amount = amount,
            Status = fold.Status,
            FxRate = fold.Fx?.Rate,
            FxDate = fold.Fx?.AsOfDate,
            FxSource = fold.Fx?.Source,
            Value = fold.Value
        };
    }
}
