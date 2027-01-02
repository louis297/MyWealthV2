using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

public class Transaction : BaseAuditableEntity
{
    private Transaction()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public TransactionType Type { get; private set; }

    public DateTimeOffset BookedAt { get; private set; }

    public string? Memo { get; private set; }

    public string? Reference { get; private set; }

    public int? OriginalTransactionId { get; private set; }

    public int? ReversedByTransactionId { get; private set; }

    private Transaction? ReversedBy { get; set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The process that wrote this Transaction (transaction-source R2). Set by the factory or <see cref="Reverse"/>.</summary>
    public TransactionSource Source => TransactionSource.FromStored(SourceKind, SourcePublicId);

    /// <summary>Stored in <c>Transactions.SourceKind</c>; read through <see cref="Source"/>.</summary>
    public TransactionSourceKind SourceKind { get; private set; }

    /// <summary>Stored in <c>Transactions.SourcePublicId</c>; read through <see cref="Source"/>.</summary>
    public Guid? SourcePublicId { get; private set; }

    public List<TransactionCashLeg> CashLegs { get; private set; } = [];

    public List<TransactionSecurityLeg> SecurityLegs { get; private set; } = [];

    /// <summary>The rate this Transaction used, when it has one (FX conversions R14).</summary>
    public TransactionFxDetail? FxDetail { get; private set; }

    /// <summary>Why the adjustment was entered, on an <c>Adjustment</c> and its Reversal (adjustments §5).</summary>
    public TransactionAdjustmentDetail? AdjustmentDetail { get; private set; }

    /// <summary>The bank's details, on a deposit and on its Reversal (deposit-matching R32, R33).</summary>
    public TransactionBankReceiptDetail? BankReceiptDetail { get; private set; }

    /// <summary>The bank's details of a payout and of its Reversal (withdrawals R41).</summary>
    public TransactionPaymentDetail? PaymentDetail { get; private set; }

    /// <summary>One per <see cref="CashLegRole.Fee"/> cash leg (trade-fees R18).</summary>
    public List<TransactionFeeDetail> FeeDetails { get; private set; } = [];

    /// <summary>One per <see cref="CashLegRole.Tax"/> cash leg (interest-run R25).</summary>
    public List<TransactionTaxDetail> TaxDetails { get; private set; } = [];

    /// <summary>The period an interest posting pays, on the posting and its Reversal (interest-run R26).</summary>
    public TransactionInterestDetail? InterestDetail { get; private set; }

    /// <summary>The event behind an entitlement posting, on the posting and its Reversal (corporate-actions R27).</summary>
    public TransactionCorporateActionDetail? CorporateActionDetail { get; private set; }

    /// <summary>Orders R35: the execution detail of an order fill and of its Reversal; null on every other Transaction.</summary>
    public TransactionExecutionDetail? ExecutionDetail { get; private set; }

    /// <summary>Migration-batches R22: where a migrated opening balance came from, on the Transaction and its Reversal;
    /// null on every other Transaction.</summary>
    public TransactionMigrationDetail? MigrationDetail { get; private set; }

    /// <summary>In-kind-transfers R38: the transfer behind a <c>StockIn</c> or <c>StockOut</c>, on the Transaction and its
    /// Reversal; null on every other Transaction.</summary>
    public TransactionInKindTransferDetail? InKindTransferDetail { get; private set; }

    /// <summary>Dividends R39: the dividend behind a <c>Dividend</c>, on the Transaction and its Reversal; null on every
    /// other Transaction.</summary>
    public TransactionDividendDetail? DividendDetail { get; private set; }

    /// <summary>Fund-dealing R21: exactly one on a <c>UnitIssue</c> and on a <c>UnitCancellation</c>.</summary>
    public TransactionUnitDealingDetail? UnitDealingDetail { get; private set; }

    /// <summary>Fund-dealing R21: units of a managed fund issued or cancelled.</summary>
    public bool IsUnitDeal => Type is TransactionType.UnitIssue or TransactionType.UnitCancellation;

    /// <summary>Fund-dealing R21: the refusal of a reverse of an issue or a cancellation of units.</summary>
    public const string UnitReverseMessage = "An issue or a cancellation of units is corrected by its fund.";

    /// <summary>
    /// Dividends R32–R40: the <c>Dividend</c> of one entitlement, on the Account in its currency. One <c>Principal</c>
    /// leg of the gross; a <c>Tax</c> leg of kind <c>ForeignWithholding</c> when the foreign tax is above 0; a <c>Tax</c>
    /// leg of the New Zealand tax of <paramref name="withholding"/> when it is above 0; with
    /// <paramref name="reinvestedQuantity"/> a <c>Reinvestment</c> leg of the reinvested amount (at most the net) and one
    /// security leg with that cost in the quote currency. <paramref name="amounts"/> are in the quote currency; with
    /// <paramref name="fxRate"/> (quote currency → Account currency) each is converted and rounded, and the rate is
    /// stored. Source <c>CorporateAction</c>; a dividend detail. Built without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostDividend(
        int tenantId,
        int accountId,
        string accountCurrency,
        int decimalPlaces,
        int instrumentId,
        string symbol,
        string quoteCurrency,
        CorporateActions.DividendTerms terms,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate,
        decimal entitledQuantity,
        CorporateActions.DividendSourceAmounts amounts,
        CorporateActions.DividendTax? withholding,
        decimal? reinvestedQuantity,
        AppliedFxRate? fxRate,
        DateTimeOffset bookedAt,
        TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.CorporateAction)
        {
            throw new DomainException("A dividend posting comes from a corporate action.");
        }

        if (entitledQuantity <= 0m)
        {
            throw new DomainException("A dividend is paid on an entitled quantity above 0.");
        }

        if (withholding is { Kind: TaxKind.ForeignWithholding })
        {
            throw new DomainException("The New Zealand tax on a dividend is RWT or NRWT.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var quote = Money.Create(0m, quoteCurrency).Currency;
        var converted = !string.Equals(currency, quote, StringComparison.Ordinal);
        if (converted && fxRate is null)
        {
            throw new DomainException("A dividend in another currency than the Account's needs the rate it is converted at.");
        }

        if (fxRate is not null && (!converted
            || !string.Equals(fxRate.BaseCurrency, quote, StringComparison.Ordinal)
            || !string.Equals(fxRate.QuoteCurrency, currency, StringComparison.Ordinal)))
        {
            throw new DomainException("The rate must be for the quote currency to the Account's currency.");
        }

        decimal Convert(decimal amount) => fxRate is null
            ? amount
            : decimal.Round(amount * fxRate.Rate, decimalPlaces, MidpointRounding.AwayFromZero);

        var gross = Convert(amounts.Gross);
        var credit = Convert(amounts.ImputationCredit);
        var foreignTax = Convert(amounts.ForeignTax);
        if (gross <= 0m)
        {
            throw new DomainException("A dividend posting needs a gross amount above 0.");
        }

        var cashLegs = new List<TransactionCashLeg> { TransactionCashLeg.Create(tenantId, accountId, gross, currency) };
        var taxDetails = new List<TransactionTaxDetail>();
        if (foreignTax > 0m)
        {
            var detail = TransactionTaxDetail.Create(
                tenantId, TaxKind.ForeignWithholding, terms.ForeignTaxRatePercent, gross, foreignTax, currency);
            cashLegs.Add(TransactionCashLeg.CreateTax(tenantId, accountId, -foreignTax, currency, detail));
            taxDetails.Add(detail);
        }

        var newZealandTax = 0m;
        if (withholding is not null)
        {
            newZealandTax = CorporateActions.DividendWithholding.Amount(withholding, gross, credit, foreignTax, decimalPlaces);
            if (newZealandTax > 0m)
            {
                var detail = TransactionTaxDetail.Create(
                    tenantId, withholding.Kind, withholding.RatePercent,
                    CorporateActions.DividendWithholding.Basis(withholding, gross, credit), newZealandTax, currency);
                cashLegs.Add(TransactionCashLeg.CreateTax(tenantId, accountId, -newZealandTax, currency, detail));
                taxDetails.Add(detail);
            }
        }

        var net = Math.Max(0m, gross - foreignTax - newZealandTax);
        var securityLegs = new List<TransactionSecurityLeg>();
        if (reinvestedQuantity is { } quantity)
        {
            if (quantity <= 0m)
            {
                throw new DomainException("A reinvested quantity is above 0.");
            }

            if (terms.ReinvestmentPrice is not { } price)
            {
                throw new DomainException("Only a dividend with a reinvestment plan is reinvested.");
            }

            if (converted)
            {
                throw new DomainException("A dividend is reinvested only on an Account in the Instrument's quote currency.");
            }

            var reinvested = Math.Min(
                decimal.Round(quantity * price, decimalPlaces, MidpointRounding.AwayFromZero), net);
            if (reinvested > 0m)
            {
                cashLegs.Add(TransactionCashLeg.CreateReinvestment(tenantId, accountId, -reinvested, currency));
            }

            securityLegs.Add(TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, quantity, reinvested, quote));
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Dividend,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = DividendMemo(symbol, terms.AmountPerShare),
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = cashLegs,
            SecurityLegs = securityLegs,
            TaxDetails = taxDetails,
            FxDetail = fxRate is null ? null : TransactionFxDetail.Create(tenantId, fxRate),
            DividendDetail = TransactionDividendDetail.Create(
                tenantId, instrumentId, entitledQuantity, terms.AmountPerShare, quote, terms.TaxSource, credit,
                reinvestedQuantity, reinvestedQuantity is null ? null : terms.ReinvestmentPrice, exDate, recordDate, paymentDate)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// External-income R14, R16, R17: a dividend an outside party paid into an External account, as the caller states
    /// it. <paramref name="grossAmount"/>, <paramref name="imputationCredit"/> and each tax amount are in the quote
    /// currency; with <paramref name="fxRate"/> (quote currency → Account currency, source <c>Caller</c>) each is
    /// converted as <c>Round(amount × rate, decimalPlaces, AwayFromZero)</c> and the rate is stored. One <c>Principal</c>
    /// leg of the gross and one <c>Tax</c> leg per tax with its tax detail (a tax that converts to 0 books no leg); a
    /// dividend detail; no security leg. Source <c>Manual</c> only. Nothing is multiplied and no rate is applied (R4).
    /// </summary>
    public static Transaction PostEnteredDividend(
        int tenantId,
        int accountId,
        string accountCurrency,
        int decimalPlaces,
        int instrumentId,
        string quoteCurrency,
        decimal quantity,
        decimal? amountPerShare,
        decimal grossAmount,
        DividendTaxSource taxSource,
        decimal imputationCredit,
        IReadOnlyList<EnteredTax> taxes,
        AppliedFxRate? fxRate,
        DateOnly? exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.Manual)
        {
            throw new DomainException("An entered dividend is entered by a person.");
        }

        if (quantity <= 0m || grossAmount <= 0m)
        {
            throw new DomainException("An entered dividend has a quantity and a gross amount above 0.");
        }

        if (imputationCredit < 0m || imputationCredit > grossAmount)
        {
            throw new DomainException("The imputation credit is 0 or more and not above the gross amount.");
        }

        if (imputationCredit > 0m && taxSource != DividendTaxSource.NewZealand)
        {
            throw new DomainException("Only a New Zealand company attaches imputation credits.");
        }

        if (EnteredTaxes.RefusalOf(taxes) is { } shape)
        {
            throw new DomainException(shape.Message);
        }

        if (EnteredTaxes.RefusalOf(taxes, taxSource) is { } pair)
        {
            throw new DomainException(pair.Message);
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var quote = Money.Create(0m, quoteCurrency).Currency;
        var converted = !string.Equals(currency, quote, StringComparison.Ordinal);
        if (converted && fxRate is null)
        {
            throw new DomainException("A dividend in another currency than the Account's needs the rate it is converted at.");
        }

        if (fxRate is not null && (!converted
            || !string.Equals(fxRate.BaseCurrency, quote, StringComparison.Ordinal)
            || !string.Equals(fxRate.QuoteCurrency, currency, StringComparison.Ordinal)))
        {
            throw new DomainException("The rate must be for the quote currency to the Account's currency.");
        }

        var gross = ConvertEntered(grossAmount, fxRate, decimalPlaces);
        var credit = ConvertEntered(imputationCredit, fxRate, decimalPlaces);
        if (gross <= 0m)
        {
            throw new DomainException(EnteredGrossConvertsTo0Message);
        }

        var cashLegs = new List<TransactionCashLeg> { TransactionCashLeg.Create(tenantId, accountId, gross, currency) };
        var taxDetails = EnteredTaxLegs(
            tenantId, accountId, currency, gross, taxes,
            tax => ConvertEntered(tax.Amount, fxRate, decimalPlaces),
            kind => kind == TaxKind.Rwt ? gross + credit : gross,
            cashLegs);

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Dividend,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = cashLegs,
            TaxDetails = taxDetails,
            FxDetail = fxRate is null ? null : TransactionFxDetail.Create(tenantId, fxRate),
            DividendDetail = TransactionDividendDetail.Create(
                tenantId, instrumentId, quantity, amountPerShare, quote, taxSource, credit, null, null, exDate, recordDate,
                paymentDate)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// External-income R22, R23: a hand <c>Interest</c> on an External account with the tax an outside payer withheld.
    /// One <c>Principal</c> leg of <paramref name="grossAmount"/> (above 0) and one <c>Tax</c> leg per tax with its tax
    /// detail on the gross; at least one tax; no interest detail. Source <c>Manual</c> only. A hand <c>Interest</c>
    /// without tax is <see cref="Post"/>.
    /// </summary>
    public static Transaction PostEnteredInterest(
        int tenantId,
        int accountId,
        string accountCurrency,
        decimal grossAmount,
        IReadOnlyList<EnteredTax> taxes,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.Manual)
        {
            throw new DomainException("An entered interest is entered by a person.");
        }

        if (taxes.Count == 0)
        {
            throw new DomainException("An entered interest has at least one tax. Interest without tax is a plain Interest.");
        }

        if (grossAmount <= 0m)
        {
            throw new DomainException(InterestWithTaxNeedsGrossMessage);
        }

        if (EnteredTaxes.RefusalOf(taxes) is { } shape)
        {
            throw new DomainException(shape.Message);
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var cashLegs = new List<TransactionCashLeg> { TransactionCashLeg.Create(tenantId, accountId, grossAmount, currency) };
        var taxDetails = EnteredTaxLegs(
            tenantId, accountId, currency, grossAmount, taxes, tax => tax.Amount, _ => grossAmount, cashLegs);

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Interest,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = cashLegs,
            TaxDetails = taxDetails
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>External-income R22.</summary>
    public const string InterestWithTaxNeedsGrossMessage = "Interest with tax withheld needs a gross amount above 0.";

    /// <summary>External-income R14: a gross that converts to 0 in the Account's currency.</summary>
    public const string EnteredGrossConvertsTo0Message = "GrossAmount converts to 0 in the account currency.";

    private static decimal ConvertEntered(decimal amount, AppliedFxRate? fxRate, int decimalPlaces) => fxRate is null
        ? amount
        : decimal.Round(amount * fxRate.Rate, decimalPlaces, MidpointRounding.AwayFromZero);

    /// <summary>External-income R7, R8: one <c>Tax</c> leg of minus the booked amount per entered tax, added to
    /// <paramref name="cashLegs"/>, each with its tax detail (the stated rate and <paramref name="basis"/> of its kind). A
    /// tax booked as 0 has no leg. The booked taxes may not add up to more than <paramref name="gross"/>.</summary>
    private static List<TransactionTaxDetail> EnteredTaxLegs(
        int tenantId,
        int accountId,
        string currency,
        decimal gross,
        IReadOnlyList<EnteredTax> taxes,
        Func<EnteredTax, decimal> booked,
        Func<TaxKind, decimal> basis,
        List<TransactionCashLeg> cashLegs)
    {
        var amounts = taxes.Select(tax => (Tax: tax, Amount: booked(tax))).ToList();
        if (EnteredTaxes.AboveGross(amounts.Select(row => row.Amount), gross))
        {
            throw new DomainException(EnteredTaxes.AboveGrossMessage);
        }

        var details = new List<TransactionTaxDetail>();
        foreach (var (tax, amount) in amounts.Where(row => row.Amount > 0m))
        {
            var detail = TransactionTaxDetail.Create(tenantId, tax.Kind, tax.RatePercent, basis(tax.Kind), amount, currency);
            cashLegs.Add(TransactionCashLeg.CreateTax(tenantId, accountId, -amount, currency, detail));
            details.Add(detail);
        }

        return details;
    }

    /// <summary>R37: <c>Dividend ACME.SIM 0.72 per share</c>, the amount with at least two decimals.</summary>
    private static string DividendMemo(string symbol, decimal amountPerShare) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Dividend {symbol} {amountPerShare:0.00######} per share");

    /// <summary>In-kind-transfers R37: the memo of a transfer in.</summary>
    public const string TransferInMemo = "Transfer in";

    /// <summary>In-kind-transfers R37: the memo of a transfer out.</summary>
    public const string TransferOutMemo = "Transfer out";

    /// <summary>
    /// In-kind-transfers R37: the <c>StockIn</c> of a transfer in. One security leg of <c>+quantity</c> with the
    /// transfer's cost, no cash leg, source <c>InKindTransfer</c>, memo <see cref="TransferInMemo"/>, no reference and an
    /// in-kind transfer detail. Built without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostTransferIn(
        int tenantId,
        int accountId,
        AccountType accountType,
        int instrumentId,
        decimal quantity,
        decimal cost,
        string quoteCurrency,
        DateTimeOffset bookedAt,
        TransactionSource source,
        Custody.InKindTransferOrigin origin)
    {
        EnsureInKindTransfer(source);
        var transaction = PostStockIn(tenantId, accountId, accountType, instrumentId, quantity, cost, quoteCurrency, bookedAt,
            TransferInMemo, null, source);
        transaction.InKindTransferDetail = TransactionInKindTransferDetail.Create(tenantId, origin);
        return transaction;
    }

    /// <summary>
    /// In-kind-transfers R37: the <c>StockOut</c> of a transfer out. One security leg of <c>−quantity</c> releasing cost
    /// at the holding's average (buy-sell R15), memo <see cref="TransferOutMemo"/>, and the rest as
    /// <see cref="PostTransferIn"/>.
    /// </summary>
    public static Transaction PostTransferOut(
        int tenantId,
        int accountId,
        AccountType accountType,
        int instrumentId,
        decimal quantity,
        string quoteCurrency,
        DateTimeOffset bookedAt,
        TransactionSource source,
        Custody.InKindTransferOrigin origin,
        decimal currentQuantity,
        decimal currentCost)
    {
        EnsureInKindTransfer(source);
        var transaction = PostStockOut(tenantId, accountId, accountType, instrumentId, quantity, quoteCurrency, bookedAt,
            TransferOutMemo, null, source, currentQuantity, currentCost);
        transaction.InKindTransferDetail = TransactionInKindTransferDetail.Create(tenantId, origin);
        return transaction;
    }

    private static void EnsureInKindTransfer(TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.InKindTransfer)
        {
            throw new DomainException("A transfer of securities in kind comes from an in-kind transfer.");
        }
    }

    /// <summary>Migration-batches R22: the memo of every Transaction a migration batch writes.</summary>
    public const string OpeningBalanceMemo = "Opening balance";

    /// <summary>
    /// Migration-batches R22: a migrated opening cash balance. One <c>Opening</c> <c>Principal</c> cash leg of
    /// <c>+amount</c>, source <c>Migration</c>, memo <see cref="OpeningBalanceMemo"/>, the entry's reference and a
    /// migration detail. Flows build it without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostMigratedCash(
        int tenantId,
        int accountId,
        string accountCurrency,
        decimal amount,
        DateTimeOffset bookedAt,
        string? reference,
        TransactionSource source,
        Migrations.MigrationOrigin origin)
    {
        if (amount <= 0)
        {
            throw new DomainException("A migrated opening balance must be greater than zero.");
        }

        EnsureMigration(source);
        var currency = Money.Create(0m, accountCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Opening,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = OpeningBalanceMemo,
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, amount, currency)],
            MigrationDetail = TransactionMigrationDetail.Create(tenantId, origin)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// Migration-batches R22: migrated opening holdings. The legs of <see cref="PostOpeningHoldings"/>, source
    /// <c>Migration</c>, memo <see cref="OpeningBalanceMemo"/>, the entry's reference and a migration detail.
    /// </summary>
    public static Transaction PostMigratedHoldings(
        int tenantId,
        int accountId,
        AccountType accountType,
        DateTimeOffset bookedAt,
        string? reference,
        TransactionSource source,
        Migrations.MigrationOrigin origin,
        IEnumerable<OpeningSecurityLeg> securityLegs)
    {
        EnsureMigration(source);
        var transaction = PostOpeningHoldings(tenantId, accountId, accountType, bookedAt, OpeningBalanceMemo, reference,
            source, securityLegs);
        transaction.MigrationDetail = TransactionMigrationDetail.Create(tenantId, origin);
        return transaction;
    }

    private static void EnsureMigration(TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.Migration)
        {
            throw new DomainException("A migrated opening balance comes from a migration batch.");
        }
    }

    /// <summary>Orders R32: the memo of a buy order's fill.</summary>
    public const string BuyOrderMemo = "Buy order";

    /// <summary>Orders R32: the memo of a sell order's fill.</summary>
    public const string SellOrderMemo = "Sell order";

    /// <summary>The memo every <c>Fee</c> Transaction of the advisory fee run carries (advisory-fee-collection R10).</summary>
    public const string AdvisoryFeeMemo = "Advisory fee";

    /// <summary>
    /// Advisory-fee-collection R10, R11: a collection of <paramref name="amount"/> for <paramref name="charge"/>. Type
    /// <c>Fee</c>; one <c>Fee</c> cash leg of <c>−amount</c> with a fee detail of kind <c>Advisory</c> that names the
    /// charge, with its average value as the basis; source <c>AdvisoryFeeRun</c>. Built without the manual entry matrix
    /// (custody-modes R7).
    /// </summary>
    public static Transaction PostAdvisoryFee(
        Account account,
        int decimalPlaces,
        AdvisoryFeeCharge charge,
        decimal amount,
        DateTimeOffset bookedAt,
        TransactionSource source)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(charge);
        if (source.Kind != TransactionSourceKind.AdvisoryFeeRun)
        {
            throw new DomainException("An advisory fee is posted by the advisory fee run.");
        }

        if (account.IsFundAccount)
        {
            throw new DomainException("A fund account is charged no advisory fee.");
        }

        if (charge.TenantId != account.TenantId || charge.AccountId != account.Id)
        {
            throw new DomainException("An advisory fee is collected from the account of its charge.");
        }

        if (amount <= 0m || amount > charge.Unpaid || decimal.Round(amount, decimalPlaces) != amount)
        {
            throw new DomainException(
                "An advisory fee collection is above 0, no more than the unpaid part of its charge, in the currency's decimals.");
        }

        var currency = Money.Create(0m, account.Currency).Currency;
        var detail = TransactionFeeDetail.CreateAdvisory(account.TenantId, charge.Id, charge.AverageValue, amount, currency);
        var transaction = new Transaction
        {
            TenantId = account.TenantId,
            Type = TransactionType.Fee,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = AdvisoryFeeMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.CreateFee(account.TenantId, account.Id, -amount, currency, detail)],
            FeeDetails = [detail]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo of the management fee a fund paid (fund-charges R30).</summary>
    public const string ManagementFeeMemo = "Management fee";

    /// <summary>The memo of an expense a fund paid (fund-charges R30).</summary>
    public const string FundExpenseMemo = "Fund expense";

    /// <summary>
    /// Fund-charges R30: the money of <paramref name="payment"/>, on the account of its fund in the base currency. Type
    /// <c>Fee</c>; one <c>Fee</c> cash leg of minus the payment's amount, with a fee detail that names the payment; source
    /// <c>FundChargePayment</c> and the payment detail. The basis is the average base of a management fee, and the amount of
    /// <paramref name="expense"/>, which the payment of an expense needs. Built without the manual entry matrix (custody-modes
    /// R7).
    /// </summary>
    public static Transaction PostFundCharge(
        Account account, FundChargePayment payment, FundExpense? expense, DateTimeOffset bookedAt, BankPayment bankPayment)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(payment);
        if (account.ManagedFundId != payment.ManagedFundId || account.TenantId != payment.TenantId
            || !string.Equals(account.Currency.Trim(), payment.Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("A fund charge is paid from the account of its fund in the base currency.");
        }

        if (payment.FundExpenseId != expense?.Id)
        {
            throw new DomainException("The payment of an expense is posted with its expense, and that of a management fee with none.");
        }

        var currency = Money.Create(0m, account.Currency).Currency;
        var detail = TransactionFeeDetail.CreateFundCharge(
            account.TenantId, expense is null ? FeeKind.Management : FeeKind.FundExpense, payment.Id,
            expense?.Amount ?? payment.AverageBase!.Value, payment.Amount, currency);
        var source = TransactionSource.FundChargePayment(payment.PublicId);
        var transaction = new Transaction
        {
            TenantId = account.TenantId,
            Type = TransactionType.Fee,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = expense is null ? ManagementFeeMemo : FundExpenseMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.CreateFee(account.TenantId, account.Id, -payment.Amount, currency, detail)],
            FeeDetails = [detail],
            PaymentDetail = TransactionPaymentDetail.Create(account.TenantId, bankPayment)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo every interest posting carries (interest-run R23).</summary>
    public const string InterestMemo = "Interest";

    /// <summary>
    /// Interest-run R22–R26: an interest posting. One <c>Principal</c> <c>Interest</c> cash leg of
    /// <c>gross = Round(accrued, decimalPlaces)</c>; when the tax of <paramref name="withholding"/> on the gross is above
    /// 0, a <c>Tax</c> cash leg of <c>−tax</c> with its tax detail; an interest detail; source <c>InterestRun</c>. Built
    /// without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostInterest(
        int tenantId,
        int accountId,
        string accountCurrency,
        int decimalPlaces,
        decimal accrued,
        Interest.InterestPeriod period,
        Interest.Withholding withholding,
        DateTimeOffset bookedAt,
        TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.InterestRun)
        {
            throw new DomainException("An interest posting comes from an interest run.");
        }

        if (withholding.Kind is not (TaxKind.Rwt or TaxKind.Nrwt))
        {
            throw new DomainException("Interest is taxed with RWT or NRWT only.");
        }

        var gross = decimal.Round(accrued, decimalPlaces, MidpointRounding.AwayFromZero);
        if (gross <= 0m)
        {
            throw new DomainException("An interest posting needs a gross amount above 0.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var tax = decimal.Round(gross * withholding.RatePercent / 100m, decimalPlaces, MidpointRounding.AwayFromZero);
        var cashLegs = new List<TransactionCashLeg> { TransactionCashLeg.Create(tenantId, accountId, gross, currency) };
        var taxDetails = new List<TransactionTaxDetail>();
        if (tax > 0m)
        {
            var detail = TransactionTaxDetail.Create(tenantId, withholding.Kind, withholding.RatePercent, gross, tax, currency);
            cashLegs.Add(TransactionCashLeg.CreateTax(tenantId, accountId, -tax, currency, detail));
            taxDetails.Add(detail);
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Interest,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = InterestMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = cashLegs,
            TaxDetails = taxDetails,
            InterestDetail = TransactionInterestDetail.Create(tenantId, period, accrued, gross)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// Corporate-actions R26, R27: an entitlement posting. Type <c>Split</c> for a split or a consolidation, <c>Bonus</c>
    /// for a bonus; one security leg on the Account of <c>quantityAfter − quantityBefore</c> with cost 0 in the quote
    /// currency; no cash leg; source <c>CorporateAction</c>; memo <c>Split 2 for 1</c>; a corporate action detail.
    /// Built without the manual entry matrix (custody-modes R7). The holding's total cost does not change (R29).
    /// </summary>
    public static Transaction PostCorporateAction(
        int tenantId,
        int accountId,
        int instrumentId,
        string quoteCurrency,
        CorporateActionKind kind,
        CorporateActions.CorporateActionRatio ratio,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate,
        decimal quantityBefore,
        decimal quantityAfter,
        DateTimeOffset bookedAt,
        TransactionSource source)
    {
        if (source.Kind != TransactionSourceKind.CorporateAction)
        {
            throw new DomainException("An entitlement posting comes from a corporate action.");
        }

        if (!ratio.IsValidFor(kind))
        {
            throw new DomainException($"A ratio of {ratio.Text} does not fit a {kind}.");
        }

        if (quantityBefore <= 0m)
        {
            throw new DomainException("A holding must already exist.");
        }

        if (quantityAfter <= 0m || quantityAfter == quantityBefore)
        {
            throw new DomainException("The quantity after must be above 0 and differ from the quantity before.");
        }

        var currency = Money.Create(0m, quoteCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = kind == CorporateActionKind.Bonus ? TransactionType.Bonus : TransactionType.Split,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = $"{kind} {ratio.Text}",
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            SecurityLegs =
            [
                TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, quantityAfter - quantityBefore, 0m, currency)
            ],
            CorporateActionDetail = TransactionCorporateActionDetail.Create(
                tenantId, kind, ratio, exDate, recordDate, paymentDate, quantityBefore, quantityAfter)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    public static Transaction Post(
        int tenantId,
        int accountId,
        TransactionType type,
        decimal amount,
        string accountCurrency,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal currentCashSum,
        int existingTransactionCount)
    {
        EnsureSign(type, amount);
        if (type == TransactionType.Opening && existingTransactionCount != 0)
        {
            throw new DomainException("Opening is allowed only while the account has no other transaction.");
        }

        if (type == TransactionType.CloseOut && amount != -currentCashSum)
        {
            throw new DomainException("CloseOut must bring the cash balance to zero.");
        }

        if (currentCashSum + amount < 0)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = type,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, amount, currency)]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo every deposit carries (deposit-matching R32).</summary>
    public const string BankDepositMemo = "Bank deposit";

    /// <summary>
    /// A deposit from the bank statement (deposit-matching R32): one <c>TransferIn</c> cash leg, source
    /// <c>BankFeed</c>, memo <see cref="BankDepositMemo"/>, no reference, and the bank receipt detail. Flows build it
    /// without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostBankDeposit(
        int tenantId,
        int accountId,
        string accountCurrency,
        decimal amount,
        DateTimeOffset bookedAt,
        TransactionSource source,
        BankReceipt receipt)
    {
        if (amount <= 0)
        {
            throw new DomainException("A deposit must be greater than zero.");
        }

        if (source.Kind != TransactionSourceKind.BankFeed)
        {
            throw new DomainException("A deposit comes from the bank feed.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.TransferIn,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = BankDepositMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, amount, currency)],
            BankReceiptDetail = TransactionBankReceiptDetail.Create(tenantId, receipt)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo of the bank's interest on a fund bank account (managed-funds R23).</summary>
    public const string BankInterestMemo = "Bank interest";

    /// <summary>
    /// The bank's interest on a fund bank account, the income of the fund (managed-funds R23, R29): one <c>Interest</c> cash
    /// leg of the line's amount, source <c>BankFeed</c>, memo <see cref="BankInterestMemo"/>, no reference, the bank receipt
    /// detail, and neither an interest detail nor a <c>Tax</c> leg. Flows build it without the manual entry matrix
    /// (custody-modes R7).
    /// </summary>
    public static Transaction PostBankInterest(
        int tenantId,
        int accountId,
        string accountCurrency,
        decimal amount,
        DateTimeOffset bookedAt,
        TransactionSource source,
        BankReceipt receipt)
    {
        if (amount <= 0)
        {
            throw new DomainException("The bank's interest must be greater than zero.");
        }

        if (source.Kind != TransactionSourceKind.BankFeed)
        {
            throw new DomainException("The bank's interest comes from the bank feed.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Interest,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = BankInterestMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, amount, currency)],
            BankReceiptDetail = TransactionBankReceiptDetail.Create(tenantId, receipt)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo of what a fund received for the applications of a pricing day (fund-dealing R28).</summary>
    public const string DealingReceiptMemo = "Applications";

    /// <summary>The memo of what a fund paid for the redemptions of a pricing day (fund-dealing R27).</summary>
    public const string DealingPaymentMemo = "Redemptions";

    /// <summary>The memo of what a fund paid to former unit holders for pricing errors (fund-pricing-errors R32).</summary>
    public const string CompensationPaymentMemo = "Compensation";

    /// <summary>
    /// The money of an <c>Applications</c> settlement on the account of the fund (fund-dealing R28): one <c>TransferIn</c> cash
    /// leg, source <c>DealingSettlement</c>, memo <see cref="DealingReceiptMemo"/> and the bank receipt detail.
    /// </summary>
    public static Transaction PostDealingReceipt(
        int tenantId, int accountId, string accountCurrency, decimal amount, DateTimeOffset bookedAt, TransactionSource source, BankReceipt receipt)
    {
        var transaction = PostDealingMoney(tenantId, accountId, accountCurrency, amount, 1, bookedAt, source);
        transaction.BankReceiptDetail = TransactionBankReceiptDetail.Create(tenantId, receipt);
        return transaction;
    }

    /// <summary>
    /// The money of a <c>Redemptions</c> or a <c>Compensation</c> settlement on the account of the fund (fund-dealing R27,
    /// fund-pricing-errors R32): one <c>TransferOut</c> cash leg of <c>−amount</c>, source <c>DealingSettlement</c>, the memo
    /// <see cref="DealingPaymentMemo"/> or <see cref="CompensationPaymentMemo"/>, and the payment detail.
    /// </summary>
    public static Transaction PostDealingPayment(
        int tenantId, int accountId, string accountCurrency, decimal amount, DateTimeOffset bookedAt, TransactionSource source, BankPayment payment,
        DealingDirection direction = DealingDirection.Redemptions)
    {
        var transaction = PostDealingMoney(tenantId, accountId, accountCurrency, amount, -1, bookedAt, source);
        if (direction == DealingDirection.Compensation)
        {
            transaction.Memo = CompensationPaymentMemo;
        }

        transaction.PaymentDetail = TransactionPaymentDetail.Create(tenantId, payment);
        return transaction;
    }

    private static Transaction PostDealingMoney(
        int tenantId, int accountId, string accountCurrency, decimal amount, int sign, DateTimeOffset bookedAt, TransactionSource source)
    {
        if (amount <= 0m)
        {
            throw new DomainException("The money of a dealing settlement must be greater than zero.");
        }

        if (source.Kind != TransactionSourceKind.DealingSettlement)
        {
            throw new DomainException("The money of a dealing settlement comes from the settlement.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = sign > 0 ? TransactionType.TransferIn : TransactionType.TransferOut,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = sign > 0 ? DealingReceiptMemo : DealingPaymentMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, sign * amount, Money.Create(0m, accountCurrency).Currency)]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo every payout carries (withdrawals R41).</summary>
    public const string PayoutMemo = "Withdrawal";

    /// <summary>
    /// A withdrawal's payout from the bank statement (withdrawals R41): one <c>TransferOut</c> cash leg of
    /// <c>−amount</c>, source <c>Payment</c>, memo <see cref="PayoutMemo"/>, no reference, and the payment detail.
    /// Flows build it without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostPayout(
        int tenantId,
        int accountId,
        string accountCurrency,
        decimal amount,
        DateTimeOffset bookedAt,
        TransactionSource source,
        BankPayment payment)
    {
        if (amount <= 0)
        {
            throw new DomainException("A payout must be greater than zero.");
        }

        if (source.Kind != TransactionSourceKind.Payment)
        {
            throw new DomainException("A payout comes from a payment.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.TransferOut,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = PayoutMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, -amount, currency)],
            PaymentDetail = TransactionPaymentDetail.Create(tenantId, payment)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo every remainder write-off carries (account-closure R18).</summary>
    public const string RemainderWriteOffMemo = "Account closure remainder";

    /// <summary>
    /// Account closure R18: the remainder write-off. One <c>CloseOut</c> <c>Principal</c> cash leg of
    /// <c>−cashSum</c>, which brings the cash <c>SUM</c> to exactly 0; source <c>AccountClosure</c>, memo
    /// <see cref="RemainderWriteOffMemo"/>, no reference. Only a remainder (<c>0 &lt; cashSum &lt; u</c>) is written off.
    /// The flow builds it without the manual entry matrix (custody-modes R7); it is exempt from the minor-unit rule
    /// (posting R8).
    /// </summary>
    public static Transaction PostRemainderWriteOff(
        int tenantId,
        int accountId,
        string accountCurrency,
        int decimalPlaces,
        decimal cashSum,
        DateTimeOffset bookedAt,
        TransactionSource source)
    {
        if (cashSum <= 0m || !ClosureAmounts.IsRemainder(cashSum, decimalPlaces))
        {
            throw new DomainException("Only a remainder smaller than the currency's minor unit is written off.");
        }

        if (source.Kind != TransactionSourceKind.AccountClosure)
        {
            throw new DomainException("A remainder write-off comes from an account closure.");
        }

        var currency = Money.Create(0m, accountCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.CloseOut,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = RemainderWriteOffMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, -cashSum, currency)]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>Custody modes I2: every leg account of one Transaction has the same custody mode.</summary>
    public const string DifferentCustodyModesMessage = "Both accounts must have the same custody mode.";

    private static void EnsureSameCustodyMode(CustodyMode fromCustodyMode, CustodyMode toCustodyMode)
    {
        if (fromCustodyMode != toCustodyMode)
        {
            throw new DomainException(DifferentCustodyModesMessage);
        }
    }

    /// <summary>
    /// Builds an InternalTransfer: a negative cash leg on the from Account and a positive cash leg
    /// on the to Account, same currency, summing to zero.
    /// </summary>
    public static Transaction PostInternalTransfer(
        int tenantId,
        int fromAccountId,
        string fromAccountCurrency,
        CustodyMode fromCustodyMode,
        int toAccountId,
        string toAccountCurrency,
        CustodyMode toCustodyMode,
        Money amount,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal fromCurrentCashSum)
    {
        if (fromAccountId == toAccountId)
        {
            throw new DomainException("The from and to accounts must be different.");
        }

        EnsureSameCustodyMode(fromCustodyMode, toCustodyMode);

        var currency = Money.Create(0m, fromAccountCurrency).Currency;
        if (!string.Equals(currency, Money.Create(0m, toAccountCurrency).Currency, StringComparison.Ordinal))
        {
            throw new DomainException("The from and to accounts must have the same currency.");
        }

        if (!string.Equals(amount.Currency, currency, StringComparison.Ordinal))
        {
            throw new DomainException("The amount currency must match the account currency.");
        }

        if (amount.Amount <= 0)
        {
            throw new DomainException("Amount must be greater than 0.");
        }

        if (fromCurrentCashSum - amount.Amount < 0)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.InternalTransfer,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs =
            [
                TransactionCashLeg.Create(tenantId, fromAccountId, -amount.Amount, currency),
                TransactionCashLeg.Create(tenantId, toAccountId, amount.Amount, currency)
            ]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// Builds an FxConversion: a negative cash leg in the sell currency on the from Account and a
    /// positive cash leg in the buy currency on the to Account, priced at <paramref name="rate"/>.
    /// <paramref name="fixedAmount"/> is the side the caller named; its currency says which side it is.
    /// </summary>
    public static Transaction PostFxConversion(
        int tenantId,
        int fromAccountId,
        string fromAccountCurrency,
        CustodyMode fromCustodyMode,
        int toAccountId,
        string toAccountCurrency,
        CustodyMode toCustodyMode,
        AppliedFxRate rate,
        Money fixedAmount,
        int computedDecimalPlaces,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal fromCurrentCashSum)
    {
        if (fromAccountId == toAccountId)
        {
            throw new DomainException("The from and to accounts must be different.");
        }

        EnsureSameCustodyMode(fromCustodyMode, toCustodyMode);

        var sellCurrency = Money.Create(0m, fromAccountCurrency).Currency;
        var buyCurrency = Money.Create(0m, toAccountCurrency).Currency;
        if (string.Equals(sellCurrency, buyCurrency, StringComparison.Ordinal))
        {
            throw new DomainException("The from and to accounts must have different currencies.");
        }

        if (!string.Equals(rate.BaseCurrency, sellCurrency, StringComparison.Ordinal)
            || !string.Equals(rate.QuoteCurrency, buyCurrency, StringComparison.Ordinal))
        {
            throw new DomainException("The rate must be for the sell currency to the buy currency.");
        }

        var (sell, buy) = ComputeFxConversionAmounts(rate, fixedAmount, computedDecimalPlaces);

        if (fromCurrentCashSum - sell < 0)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.FxConversion,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs =
            [
                TransactionCashLeg.Create(tenantId, fromAccountId, -sell, sellCurrency),
                TransactionCashLeg.Create(tenantId, toAccountId, buy, buyCurrency)
            ],
            FxDetail = TransactionFxDetail.Create(tenantId, rate)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// External caller numbers R17, R18: an FxConversion from both amounts as the caller entered them.
    /// </summary>
    public static Transaction PostFxConversionWithAmounts(
        int tenantId,
        int fromAccountId,
        string fromAccountCurrency,
        CustodyMode fromCustodyMode,
        int toAccountId,
        string toAccountCurrency,
        CustodyMode toCustodyMode,
        Money sell,
        Money buy,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal fromCurrentCashSum)
    {
        if (fromAccountId == toAccountId)
        {
            throw new DomainException("The from and to accounts must be different.");
        }

        EnsureSameCustodyMode(fromCustodyMode, toCustodyMode);

        var sellCurrency = Money.Create(0m, fromAccountCurrency).Currency;
        var buyCurrency = Money.Create(0m, toAccountCurrency).Currency;
        if (string.Equals(sellCurrency, buyCurrency, StringComparison.Ordinal))
        {
            throw new DomainException("The from and to accounts must have different currencies.");
        }

        if (!string.Equals(sell.Currency, sellCurrency, StringComparison.Ordinal)
            || !string.Equals(buy.Currency, buyCurrency, StringComparison.Ordinal))
        {
            throw new DomainException(
                "The sell amount must be in the from account's currency and the buy amount in the to account's currency.");
        }

        if (sell.Amount <= 0 || buy.Amount <= 0)
        {
            throw new DomainException("Amount must be greater than 0.");
        }

        var rate = FxRateFromAmounts(sell.Amount, buy.Amount);
        if (!FitsStoredFxRate(rate))
        {
            throw new DomainException(FxRateFromAmountsOutOfRangeMessage);
        }

        if (fromCurrentCashSum - sell.Amount < 0)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var applied = AppliedFxRate.Create(
            sellCurrency, buyCurrency, rate, DateOnly.FromDateTime(bookedAt.UtcDateTime), AppliedFxRate.CallerSource);
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.FxConversion,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs =
            [
                TransactionCashLeg.Create(tenantId, fromAccountId, -sell.Amount, sellCurrency),
                TransactionCashLeg.Create(tenantId, toAccountId, buy.Amount, buyCurrency)
            ],
            FxDetail = TransactionFxDetail.Create(tenantId, applied)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The largest rate <c>TransactionFxDetails.Rate</c> (<c>decimal(18,8)</c>) holds.</summary>
    public const decimal MaxStoredFxRate = 9_999_999_999.99999999m;

    public const string FxRateFromAmountsOutOfRangeMessage =
        "The rate from the two amounts must be greater than 0 and below 10,000,000,000.";

    /// <summary>External caller numbers R17: buy currency per 1 sell currency, rounded to 8 decimals away from zero.</summary>
    public static decimal FxRateFromAmounts(decimal sellAmount, decimal buyAmount) =>
        decimal.Round(buyAmount / sellAmount, 8, MidpointRounding.AwayFromZero);

    /// <summary>A rate above 0 that fits <c>TransactionFxDetails.Rate</c>.</summary>
    public static bool FitsStoredFxRate(decimal rate) => rate > 0 && rate <= MaxStoredFxRate;

    /// <summary>
    /// FX conversions R11: the sell and buy amounts for <paramref name="fixedAmount"/> at <paramref name="rate"/>.
    /// The fixed side is the one in its currency; the other side is rounded to
    /// <paramref name="computedDecimalPlaces"/>, away from zero.
    /// </summary>
    public static (decimal Sell, decimal Buy) ComputeFxConversionAmounts(
        AppliedFxRate rate,
        Money fixedAmount,
        int computedDecimalPlaces)
    {
        if (fixedAmount.Amount <= 0)
        {
            throw new DomainException("Amount must be greater than 0.");
        }

        decimal sell;
        decimal buy;
        if (string.Equals(fixedAmount.Currency, rate.BaseCurrency, StringComparison.Ordinal))
        {
            sell = fixedAmount.Amount;
            buy = decimal.Round(sell * rate.Rate, computedDecimalPlaces, MidpointRounding.AwayFromZero);
        }
        else if (string.Equals(fixedAmount.Currency, rate.QuoteCurrency, StringComparison.Ordinal))
        {
            buy = fixedAmount.Amount;
            sell = decimal.Round(buy / rate.Rate, computedDecimalPlaces, MidpointRounding.AwayFromZero);
        }
        else
        {
            throw new DomainException("The amount currency must be the sell or the buy currency.");
        }

        if (sell == 0 || buy == 0)
        {
            throw new DomainException("The computed amount rounds to 0.");
        }

        return (sell, buy);
    }

    public static Transaction PostOpeningHoldings(
        int tenantId,
        int accountId,
        AccountType accountType,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        IEnumerable<OpeningSecurityLeg> securityLegs)
    {
        if (accountType is not AccountType.Brokerage and not AccountType.Other)
        {
            throw new DomainException($"Account type {accountType.ToString()} is not allowed for holding securities.");
        }

        IEnumerable<OpeningSecurityLeg> openingSecurityLegs = securityLegs.ToList();
        if (!openingSecurityLegs.Any())
        {
            throw new DomainException("Empty security legs when creating OpeningHolding transaction");
        }

        if (openingSecurityLegs.Select(t => t.InstrumentId).Distinct().Count() != openingSecurityLegs.Count())
        {
            throw new DomainException("Duplicated instruments in OpeningHolding transaction.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.OpeningHoldings,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            SecurityLegs = openingSecurityLegs.Select(t => TransactionSecurityLeg.Create(
                    tenantId, accountId, t.InstrumentId, t.Quantity, t.Cost, t.QuoteCurrency
                    )).ToList()
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    public static Transaction PostBuy(
        int tenantId,
        int accountId,
        AccountType accountType,
        string accountCurrency,
        int instrumentId,
        decimal quantity,
        Money price,
        decimal fxRate,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal currentCashSum,
        TradeFeeSchedule? feeSchedule = null,
        int quoteDecimalPlaces = 2,
        decimal? enteredFee = null,
        AppliedFxRate? appliedRate = null,
        TradeExecution? execution = null)
    {
        EnsureSecurityAccount(accountType);
        EnsurePriced(price);
        var currency = Money.Create(0m, accountCurrency).Currency;
        EnsureTradeRate(appliedRate, price.Currency, currency, fxRate);
        var cost = RoundMoney(quantity * price.Amount);
        var cash = -RoundMoney(cost * fxRate);
        var executionDetail = ExecutionOf(tenantId, source, execution, price.Amount);
        var brokerage = executionDetail is null
            ? TradeFee(feeSchedule, enteredFee, cost, price.Currency, fxRate, quoteDecimalPlaces)
            : FillFee(feeSchedule, enteredFee, cost, price.Currency, fxRate);
        if (currentCashSum + cash + (brokerage?.Leg ?? 0m) < 0)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Buy,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, cash, currency)],
            SecurityLegs =
            [
                TransactionSecurityLeg.Create(
                    tenantId, accountId, instrumentId, quantity, cost + (brokerage?.Fee ?? 0m), price.Currency)
            ],
            FxDetail = appliedRate is null ? null : TransactionFxDetail.Create(tenantId, appliedRate),
            ExecutionDetail = executionDetail
        };
        transaction.AddBrokerageLeg(accountId, currency, brokerage);
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    public static Transaction PostSell(
        int tenantId,
        int accountId,
        AccountType accountType,
        string accountCurrency,
        int instrumentId,
        decimal quantity,
        Money price,
        decimal fxRate,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal currentCashSum,
        decimal currentQuantity,
        decimal currentCost,
        TradeFeeSchedule? feeSchedule = null,
        int quoteDecimalPlaces = 2,
        decimal? enteredFee = null,
        AppliedFxRate? appliedRate = null,
        TradeExecution? execution = null)
    {
        EnsureSecurityAccount(accountType);
        EnsurePriced(price);
        EnsureCanRelease(quantity, currentQuantity);
        var currency = Money.Create(0m, accountCurrency).Currency;
        EnsureTradeRate(appliedRate, price.Currency, currency, fxRate);
        var released = AverageCost.Release(currentCost, quantity, currentQuantity, 4);
        var cash = RoundMoney(quantity * price.Amount * fxRate);
        var gross = RoundMoney(quantity * price.Amount);
        var executionDetail = ExecutionOf(tenantId, source, execution, price.Amount);
        var brokerage = executionDetail is null
            ? TradeFee(feeSchedule, enteredFee, gross, price.Currency, fxRate, quoteDecimalPlaces)
            : FillFee(feeSchedule, enteredFee, gross, price.Currency, fxRate);
        if (brokerage is not null && currentCashSum + cash + brokerage.Leg < 0)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Sell,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(tenantId, accountId, cash, currency)],
            SecurityLegs =
            [
                TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, -quantity, -released, price.Currency)
            ],
            FxDetail = appliedRate is null ? null : TransactionFxDetail.Create(tenantId, appliedRate),
            ExecutionDetail = executionDetail
        };
        transaction.AddBrokerageLeg(accountId, currency, brokerage);
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    public static Transaction PostStockIn(
        int tenantId,
        int accountId,
        AccountType accountType,
        int instrumentId,
        decimal quantity,
        decimal cost,
        string quoteCurrency,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source)
    {
        EnsureSecurityAccount(accountType);
        if (cost < 0)
        {
            throw new DomainException("Cost must be greater than or equal to 0.");
        }

        var currency = Money.Create(0m, quoteCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.StockIn,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            SecurityLegs =
            [
                TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, quantity, cost, currency)
            ]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    public static Transaction PostStockOut(
        int tenantId,
        int accountId,
        AccountType accountType,
        int instrumentId,
        decimal quantity,
        string quoteCurrency,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal currentQuantity,
        decimal currentCost)
    {
        EnsureSecurityAccount(accountType);
        EnsureCanRelease(quantity, currentQuantity);
        var released = AverageCost.Release(currentCost, quantity, currentQuantity, 4);
        var currency = Money.Create(0m, quoteCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.StockOut,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            SecurityLegs =
            [
                TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, -quantity, -released, currency)
            ]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// A dealt application (fund-dealing R15, R20, R21): a <c>Principal</c> cash leg of <c>−amount</c> and a security leg of
    /// <c>+units</c> of the unit Instrument, whose cost is the amount. Source <c>DealingInstruction</c>, the unit dealing
    /// detail, no memo and no reference, no fee and no tax. <paramref name="bookedAt"/> is the platform time, never the
    /// pricing day. The flow builds it without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostUnitIssue(
        int tenantId,
        int accountId,
        string baseCurrency,
        int instrumentId,
        UnitDealing dealing,
        decimal amount,
        DateTimeOffset bookedAt,
        TransactionSource source,
        decimal currentCashSum)
    {
        if (amount <= 0m)
        {
            throw new DomainException("An issue of units is paid for.");
        }

        if (currentCashSum - amount < 0m)
        {
            throw new DomainException("Cash balance cannot become negative.");
        }

        var currency = Money.Create(0m, baseCurrency).Currency;
        return Deal(
            TransactionType.UnitIssue, tenantId, dealing, bookedAt, source,
            [TransactionCashLeg.Create(tenantId, accountId, -amount, currency)],
            TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, dealing.Units, amount, currency));
    }

    /// <summary>
    /// A dealt redemption (fund-dealing R16, R20, R21): a security leg of <c>−units</c> that releases cost as a <c>Sell</c>
    /// does, and a <c>Principal</c> cash leg of <c>+amount</c>, left out when the units are worth nothing. Otherwise as
    /// <see cref="PostUnitIssue"/>.
    /// </summary>
    public static Transaction PostUnitCancellation(
        int tenantId,
        int accountId,
        string baseCurrency,
        int instrumentId,
        UnitDealing dealing,
        decimal amount,
        DateTimeOffset bookedAt,
        TransactionSource source,
        decimal currentQuantity,
        decimal currentCost)
    {
        if (amount < 0m)
        {
            throw new DomainException("A cancellation of units pays 0 or more.");
        }

        EnsureCanRelease(dealing.Units, currentQuantity);
        var currency = Money.Create(0m, baseCurrency).Currency;
        var released = AverageCost.Release(currentCost, dealing.Units, currentQuantity, HoldingWalk.CostDecimalPlaces);
        return Deal(
            TransactionType.UnitCancellation, tenantId, dealing, bookedAt, source,
            amount == 0m ? [] : [TransactionCashLeg.Create(tenantId, accountId, amount, currency)],
            TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, -dealing.Units, -released, currency));
    }

    /// <summary>The memo of what is posted for a pricing error (fund-pricing-errors R30, R33).</summary>
    public const string PricingErrorMemo = "Pricing error compensation";

    /// <summary>Fund-pricing-errors R30: the refusal of a reverse of a compensation.</summary>
    public const string CompensationReverseMessage = "A compensation for a pricing error is corrected by its fund.";

    /// <summary>
    /// The units of a compensation (fund-pricing-errors R27, R30): one security leg of plus the units of
    /// <paramref name="line"/>, at a cost of 0, and no cash leg. Its unit dealing detail has the pricing day the error is applied
    /// on and the price of that day. The flow builds it without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostUnitIssue(
        Account account, PricingErrorCompensationLine line, int instrumentId, DateOnly pricingDay, decimal unitPrice, DateTimeOffset bookedAt)
    {
        EnsureOwed(account, line);
        var units = line.Units!.Value;
        var transaction = PricingErrorPosting(
            account, TransactionType.UnitIssue, TransactionSource.PricingErrorCompensation(line.PublicId), bookedAt);
        transaction.SecurityLegs =
            [TransactionSecurityLeg.Create(account.TenantId, account.Id, instrumentId, units, 0m, CurrencyOf(account))];
        transaction.UnitDealingDetail = TransactionUnitDealingDetail.Create(
            account.TenantId, new UnitDealing(line.PricingError.ManagedFundId, pricingDay, unitPrice, units));
        return transaction;
    }

    /// <summary>
    /// The money of a compensation (fund-pricing-errors R28, R30): one <c>Principal</c> cash leg of plus the amount of
    /// <paramref name="line"/> and no security leg. Otherwise as <see cref="PostUnitIssue(Account, PricingErrorCompensationLine, int, DateOnly, decimal, DateTimeOffset)"/>.
    /// </summary>
    public static Transaction PostUnitCompensation(Account account, PricingErrorCompensationLine line, DateTimeOffset bookedAt)
    {
        EnsureOwed(account, line);
        var transaction = PricingErrorPosting(
            account, TransactionType.UnitCompensation, TransactionSource.PricingErrorCompensation(line.PublicId), bookedAt);
        transaction.CashLegs = [TransactionCashLeg.Create(account.TenantId, account.Id, line.Amount!.Value, CurrencyOf(account))];
        return transaction;
    }

    /// <summary>The memo of units cancelled for the tax of a managed fund (fund-tax R23).</summary>
    public const string FundTaxMemo = "PIE tax";

    /// <summary>The memo of units issued for a tax credit (fund-tax R23).</summary>
    public const string FundTaxCreditMemo = "PIE tax credit";

    /// <summary>Fund-tax R23: the refusal of a reverse of either.</summary>
    public const string FundTaxReverseMessage = "A cancellation or an issue of units for tax is corrected by its fund.";

    /// <summary>
    /// The units that the credit of <paramref name="line"/> gives its Account (fund-tax R22, R23): one security leg of
    /// <c>+units</c> at a cost of 0, and no cash leg. Its unit dealing detail has the pricing day the tax is applied on and the price
    /// of that day. The flow builds it without the manual entry matrix (custody-modes R7).
    /// </summary>
    public static Transaction PostUnitIssue(
        Account account, FundTaxLine line, int instrumentId, DateOnly pricingDay, decimal unitPrice, decimal units, DateTimeOffset bookedAt) =>
        FundTaxDeal(account, line, TransactionType.UnitIssue, FundTaxCreditMemo, instrumentId, pricingDay, unitPrice, units, units, 0m, bookedAt);

    /// <summary>
    /// The units that are cancelled for the tax of <paramref name="line"/> (fund-tax R22, R23): one security leg of <c>−units</c> that
    /// releases cost as a redemption does, and no cash leg. Otherwise as
    /// <see cref="PostUnitIssue(Account, FundTaxLine, int, DateOnly, decimal, decimal, DateTimeOffset)"/>.
    /// </summary>
    public static Transaction PostUnitCancellation(
        Account account, FundTaxLine line, int instrumentId, DateOnly pricingDay, decimal unitPrice, decimal units, DateTimeOffset bookedAt,
        decimal currentQuantity, decimal currentCost)
    {
        EnsureCanRelease(units, currentQuantity);
        var released = AverageCost.Release(currentCost, units, currentQuantity, HoldingWalk.CostDecimalPlaces);
        return FundTaxDeal(
            account, line, TransactionType.UnitCancellation, FundTaxMemo, instrumentId, pricingDay, unitPrice, units, -units, -released, bookedAt);
    }

    private static Transaction FundTaxDeal(
        Account account, FundTaxLine line, TransactionType type, string memo, int instrumentId, DateOnly pricingDay, decimal unitPrice, decimal units,
        decimal quantity, decimal cost, DateTimeOffset bookedAt)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(line);
        if (account.Id != line.AccountId || account.TenantId != line.TenantId || units <= 0m)
        {
            throw new DomainException("Units are cancelled for tax, or issued for a tax credit, on the account of their tax line.");
        }

        var source = TransactionSource.FundTax(line.PublicId);
        var transaction = new Transaction
        {
            TenantId = account.TenantId,
            Type = type,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = memo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            SecurityLegs = [TransactionSecurityLeg.Create(account.TenantId, account.Id, instrumentId, quantity, cost, CurrencyOf(account))],
            UnitDealingDetail = TransactionUnitDealingDetail.Create(
                account.TenantId, new UnitDealing(line.FundTaxQuarter.ManagedFundId, pricingDay, unitPrice, units))
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>The memo of a refund of the tax of a managed fund (fund-tax R29).</summary>
    public const string FundTaxRefundMemo = "PIE tax refund";

    /// <summary>The <paramref name="payment"/> of the tax of a fund on the account of the fund (fund-tax R29, R46).</summary>
    public static Transaction PostFundTaxPayment(Account account, FundTaxPayment payment, BankStatementLine line, DateTimeOffset bookedAt) =>
        throw new NotImplementedException();

    /// <summary>
    /// The tax of <paramref name="quarter"/> on the account of its fund (fund-tax R29), from the bank's <paramref name="line"/>: a
    /// <c>TransferOut</c> with the payment detail, or a <c>TransferIn</c> with the bank receipt detail when Inland Revenue paid the
    /// fund. One <c>Principal</c> cash leg.
    /// </summary>
    public static Transaction PostFundTaxPayment(Account account, FundTaxQuarter quarter, BankStatementLine line, DateTimeOffset bookedAt)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(quarter);
        ArgumentNullException.ThrowIfNull(line);
        quarter.EnsurePaymentDue();
        var payable = quarter.TaxPayable!.Value;
        if (account.TenantId != quarter.TenantId || account.ManagedFundId != quarter.ManagedFundId
            || !line.CanPayFundTax(payable) || line.Amount != Math.Abs(payable)
            || !string.Equals(account.Currency.Trim(), line.Currency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("The tax of a managed fund is paid from the account of the fund, by the bank's line of that amount.");
        }

        var isRefund = payable < 0m;
        var source = TransactionSource.FundTaxPayment(quarter.PublicId);
        var transaction = new Transaction
        {
            TenantId = account.TenantId,
            Type = isRefund ? TransactionType.TransferIn : TransactionType.TransferOut,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = isRefund ? FundTaxRefundMemo : FundTaxMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = [TransactionCashLeg.Create(account.TenantId, account.Id, -payable, CurrencyOf(account))]
        };
        if (isRefund)
        {
            transaction.BankReceiptDetail = TransactionBankReceiptDetail.Create(
                account.TenantId, new BankReceipt(line.ValueDate, line.ReferenceText, line.PayerName, line.PayerAccountMasked));
        }
        else
        {
            // The platform sent no payment, so the reference is the bank's text, when it fits the one of a payment.
            var reference = line.ReferenceText?.Length <= TransactionPaymentDetail.ReferenceMaxLength ? line.ReferenceText : null;
            transaction.PaymentDetail = TransactionPaymentDetail.Create(
                account.TenantId, new BankPayment(line.ValueDate, reference, line.PayerName, line.PayerAccountMasked));
        }

        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// What the firm paid into the fund of <paramref name="error"/> (fund-pricing-errors R33), on an account of the fund in the
    /// base currency: a <c>TransferIn</c> with one <c>Principal</c> cash leg and the bank receipt detail.
    /// </summary>
    public static Transaction PostPricingErrorPayment(Account account, PricingError error, DateTimeOffset bookedAt, BankReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(error);
        if (account.ManagedFundId != error.ManagedFundId || !IsIn(account, error) || error.FirmPaymentAmount <= 0m)
        {
            throw new DomainException("The firm pays for a pricing error into the account of the fund in the base currency.");
        }

        var transaction = PricingErrorPosting(
            account, TransactionType.TransferIn, TransactionSource.PricingErrorPayment(error.PublicId), bookedAt);
        transaction.CashLegs = [TransactionCashLeg.Create(account.TenantId, account.Id, error.FirmPaymentAmount, CurrencyOf(account))];
        transaction.BankReceiptDetail = TransactionBankReceiptDetail.Create(account.TenantId, receipt);
        return transaction;
    }

    private static Transaction PricingErrorPosting(Account account, TransactionType type, TransactionSource source, DateTimeOffset bookedAt)
    {
        var transaction = new Transaction
        {
            TenantId = account.TenantId,
            Type = type,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = PricingErrorMemo,
            Reference = null,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid()
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    private static void EnsureOwed(Account account, PricingErrorCompensationLine line)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(line);
        if (account.Id != line.AccountId || !IsIn(account, line.PricingError) || !line.IsOwed)
        {
            throw new DomainException("A compensation is posted on the account of its line, when something is owed to it.");
        }
    }

    private static bool IsIn(Account account, PricingError error) =>
        account.TenantId == error.TenantId
        && string.Equals(account.Currency.Trim(), error.Currency.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string CurrencyOf(Account account) => Money.Create(0m, account.Currency).Currency;

    private static Transaction Deal(
        TransactionType type, int tenantId, UnitDealing dealing, DateTimeOffset bookedAt, TransactionSource source,
        List<TransactionCashLeg> cashLegs, TransactionSecurityLeg unitLeg)
    {
        if (source.Kind != TransactionSourceKind.DealingInstruction)
        {
            throw new DomainException("Units are issued and cancelled by a dealing instruction.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = type,
            BookedAt = bookedAt.ToUniversalTime(),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            CashLegs = cashLegs,
            SecurityLegs = [unitLeg],
            UnitDealingDetail = TransactionUnitDealingDetail.Create(tenantId, dealing)
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    public static Transaction PostSplit(
        int tenantId,
        int accountId,
        AccountType accountType,
        TransactionType type,
        int instrumentId,
        decimal newQuantity,
        string quoteCurrency,
        DateTimeOffset bookedAt,
        string? memo,
        string? reference,
        TransactionSource source,
        decimal currentQuantity,
        decimal currentCost)
    {
        EnsureSecurityAccount(accountType);
        if (type is not TransactionType.Split and not TransactionType.Bonus and not TransactionType.Scrip)
        {
            throw new DomainException("Type must be Split, Bonus, or Scrip.");
        }

        _ = currentCost;
        if (currentQuantity <= 0)
        {
            throw new DomainException("A holding must already exist.");
        }

        if (newQuantity <= 0)
        {
            throw new DomainException("Quantity must be greater than 0.");
        }

        if (newQuantity == currentQuantity)
        {
            throw new DomainException("New quantity must differ from the current quantity.");
        }

        var currency = Money.Create(0m, quoteCurrency).Currency;
        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = type,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            SecurityLegs =
            [
                TransactionSecurityLeg.Create(tenantId, accountId, instrumentId, newQuantity - currentQuantity, 0m, currency)
            ]
        };
        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>Adjustments R11: the <c>errors.Security</c> message when the holding result is refused.</summary>
    public const string AdjustmentHoldingMessage =
        "The holding cannot have a negative quantity or cost, or a cost without a quantity.";

    /// <summary>Adjustment review R15: an <c>Adjustment</c> is never reversed; the opposite request corrects it.</summary>
    public const string AdjustmentReverseMessage =
        "An adjustment cannot be reversed. Request a new adjustment that corrects it.";

    /// <summary>
    /// Builds an <c>Adjustment</c> on one Account (adjustments §5): an optional signed cash leg, an optional signed
    /// security leg stored as entered, at least one of them, and the adjustment detail.
    /// </summary>
    public static Transaction PostAdjustment(
        int tenantId,
        int accountId,
        AccountType accountType,
        string accountCurrency,
        AdjustmentReason reason,
        string? memo,
        string? reference,
        DateTimeOffset bookedAt,
        TransactionSource source,
        decimal? amount,
        decimal currentCashSum,
        AdjustmentHoldingChange? security)
    {
        if (amount is null && security is null)
        {
            throw new DomainException("At least one of amount and security is required.");
        }

        if (string.IsNullOrWhiteSpace(memo))
        {
            throw new DomainException("Memo is required on an adjustment.");
        }

        var transaction = new Transaction
        {
            TenantId = tenantId,
            Type = TransactionType.Adjustment,
            BookedAt = bookedAt.ToUniversalTime(),
            Memo = NormaliseMemo(memo),
            Reference = NormaliseReference(reference),
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            PublicId = Guid.NewGuid(),
            AdjustmentDetail = TransactionAdjustmentDetail.Create(tenantId, reason)
        };

        if (amount is { } cash)
        {
            if (cash == 0m)
            {
                throw new DomainException("Amount cannot be 0.");
            }

            if (currentCashSum + cash < 0)
            {
                throw new DomainException("Cash balance cannot become negative.");
            }

            var currency = Money.Create(0m, accountCurrency).Currency;
            transaction.CashLegs.Add(TransactionCashLeg.Create(tenantId, accountId, cash, currency));
        }

        if (security is not null)
        {
            EnsureSecurityAccount(accountType);
            if (security.QuantityChange == 0m && security.CostChange == 0m)
            {
                throw new DomainException("At least one of quantityChange and costChange must be non-zero.");
            }

            // R11: never below zero quantity or cost, never cost on a zero quantity (the row is deleted at zero).
            var quantity = security.CurrentQuantity + security.QuantityChange;
            var cost = security.CurrentCost + security.CostChange;
            if (quantity < 0 || cost < 0 || (quantity == 0 && cost != 0))
            {
                throw new DomainException(AdjustmentHoldingMessage);
            }

            var costCurrency = Money.Create(0m, security.QuoteCurrency).Currency;
            transaction.SecurityLegs.Add(TransactionSecurityLeg.Create(
                tenantId, accountId, security.InstrumentId, security.QuantityChange, security.CostChange, costCurrency));
        }

        transaction.AddDomainEvent(new TransactionPosted(transaction));
        return transaction;
    }

    /// <summary>
    /// Ledger-replay R3–R5, ADR 0022: sets the cost of the security leg of this <c>Sell</c>, <c>StockOut</c> or
    /// <c>UnitCancellation</c> on one holding to the cost the holding walk says it should carry. The one member that changes a posted leg.
    /// </summary>
    public void RestateReleasedCost(int accountId, int instrumentId, decimal cost)
    {
        // R3: only a releasing leg whose Transaction is not reversed; a fact and a reversed pair stay as posted.
        if (!HoldingWalk.IsReleasing(Type))
        {
            throw new DomainException("Only the cost of a Sell, a StockOut or a UnitCancellation can be restated.");
        }

        if (ReversedByTransactionId is not null || ReversedBy is not null)
        {
            throw new DomainException("The cost of a reversed transaction cannot be restated.");
        }

        var leg = SecurityLegs.SingleOrDefault(row => row.AccountId == accountId && row.InstrumentId == instrumentId)
                  ?? throw new DomainException("The transaction has no security leg on this holding.");

        // R5: the cost the walk gives is −released, at the scale of the cost column.
        if (cost > 0m)
        {
            throw new DomainException("A released cost cannot be above 0.");
        }

        if (decimal.Round(cost, HoldingWalk.CostDecimalPlaces) != cost)
        {
            throw new DomainException($"A released cost has at most {HoldingWalk.CostDecimalPlaces} decimal places.");
        }

        if (cost == leg.CostAmount)
        {
            throw new DomainException("The released cost is already stored.");
        }

        leg.RestateCost(cost);
    }

    /// <summary>
    /// Builds the Reversal: one opposite leg per original leg, each on that leg's Account.
    /// Balances are keyed by leg Account (and Instrument for holdings). It tests the cash and the quantity of now
    /// (reverse-in-any-order R11, R17); the reverse check of the history runs in the caller.
    /// </summary>
    public Transaction Reverse(
        TransactionSource source,
        DateTimeOffset bookedAt,
        IReadOnlyDictionary<int, decimal> currentCashSumByAccount,
        IReadOnlyDictionary<(int AccountId, int InstrumentId), decimal>? currentQuantity = null)
    {
        if (Type == TransactionType.Reversal)
        {
            throw new DomainException("A reversal cannot be reversed.");
        }

        if (Type == TransactionType.Adjustment)
        {
            throw new DomainException(AdjustmentReverseMessage);
        }

        if (SourceKind == TransactionSourceKind.PricingErrorCompensation)
        {
            throw new DomainException(CompensationReverseMessage);
        }

        if (SourceKind == TransactionSourceKind.FundTax)
        {
            throw new DomainException(FundTaxReverseMessage);
        }

        if (IsUnitDeal)
        {
            throw new DomainException(UnitReverseMessage);
        }

        if (ReversedByTransactionId is not null || ReversedBy is not null)
        {
            throw new DomainException("This transaction has already been reversed.");
        }

        // Roles and fee details are copied; the schedule is not read again (trade-fees R19).
        var cashLegs = CashLegs.Select(leg => leg.ReversalLeg()).ToList();
        foreach (var account in cashLegs.GroupBy(leg => leg.AccountId))
        {
            if (!currentCashSumByAccount.TryGetValue(account.Key, out var currentCashSum))
            {
                throw new DomainException("Cash balance is required for every leg account.");
            }

            if (currentCashSum + account.Sum(leg => leg.Amount) < 0)
            {
                throw new DomainException("Cash balance cannot become negative.");
            }
        }

        List<TransactionSecurityLeg>? reversalLegs = null;
        if (SecurityLegs.Count > 0)
        {
            reversalLegs = new List<TransactionSecurityLeg>(SecurityLegs.Count);
            foreach (var leg in SecurityLegs)
            {
                var current = leg.Quantity;
                if (currentQuantity is not null
                    && !currentQuantity.TryGetValue((leg.AccountId, leg.InstrumentId), out current))
                {
                    throw new DomainException("Holding quantity is required to reverse a security leg.");
                }

                var result = current - leg.Quantity;
                if (Type is TransactionType.Split or TransactionType.Bonus or TransactionType.Scrip)
                {
                    if (result <= 0)
                    {
                        throw new DomainException("Holding quantity must stay greater than zero.");
                    }
                }
                else if (result < 0)
                {
                    throw new DomainException("Holding quantity cannot become negative.");
                }

                reversalLegs.Add(TransactionSecurityLeg.Create(
                    TenantId,
                    leg.AccountId,
                    leg.InstrumentId,
                    -leg.Quantity,
                    -leg.CostAmount,
                    leg.CostCurrency));
            }
        }

        if (cashLegs.Count == 0 && reversalLegs is null)
        {
            throw new DomainException("A transaction has no cash leg to reverse.");
        }

        var reversal = new Transaction
        {
            TenantId = TenantId,
            Type = TransactionType.Reversal,
            BookedAt = bookedAt.ToUniversalTime(),
            PublicId = Guid.NewGuid(),
            OriginalTransactionId = Id,
            SourceKind = source.Kind,
            SourcePublicId = source.PublicId,
            CashLegs = cashLegs,
            SecurityLegs = reversalLegs ?? [],
            FxDetail = FxDetail?.Copy(),
            BankReceiptDetail = BankReceiptDetail?.Copy(),
            PaymentDetail = PaymentDetail?.Copy(),
            FeeDetails = cashLegs.Select(leg => leg.FeeDetail).OfType<TransactionFeeDetail>().ToList(),
            TaxDetails = cashLegs.Select(leg => leg.TaxDetail).OfType<TransactionTaxDetail>().ToList(),
            InterestDetail = InterestDetail?.Copy(),
            CorporateActionDetail = CorporateActionDetail?.Copy(),
            ExecutionDetail = ExecutionDetail?.Copy(),
            MigrationDetail = MigrationDetail?.Copy(),
            InKindTransferDetail = InKindTransferDetail?.Copy(),
            DividendDetail = DividendDetail?.Copy()
        };
        ReversedBy = reversal;
        reversal.AddDomainEvent(new TransactionReversed(reversal));
        return reversal;
    }

    private static string? NormaliseMemo(string? memo)
    {
        if (memo is null)
        {
            return null;
        }

        var trimmed = memo.Trim();
        if (trimmed.Length is < 1 or > 200)
        {
            throw new DomainException("Memo must be 1 to 200 characters.");
        }

        return trimmed;
    }

    private static string? NormaliseReference(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        var trimmed = reference.Trim();
        if (trimmed.Length > 100)
        {
            throw new DomainException("Reference must be at most 100 characters.");
        }

        return trimmed;
    }

    private static decimal RoundMoney(decimal amount) =>
        decimal.Round(amount, 4, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The brokerage on a <c>Buy</c> / <c>Sell</c> (trade-fees R8, R14, R15): the fee in the quote currency and the
    /// negative fee leg in the Account currency, converted with the principal's rate and rounding. Null when there is
    /// no schedule or the fee is 0.
    /// </summary>
    private static BrokerageCharge? BrokerageFee(
        TradeFeeSchedule? schedule,
        decimal gross,
        string quoteCurrency,
        decimal fxRate,
        int quoteDecimalPlaces)
    {
        if (schedule is null)
        {
            return null;
        }

        if (!string.Equals(schedule.QuoteCurrency, quoteCurrency, StringComparison.Ordinal))
        {
            throw new DomainException("The trade fee schedule is for another quote currency.");
        }

        var fee = schedule.FeeFor(gross, quoteDecimalPlaces).Fee;
        var leg = -RoundMoney(fee * fxRate);
        return fee > 0m && leg < 0m ? new BrokerageCharge(schedule.Id, gross, fee, quoteCurrency, leg) : null;
    }

    /// <summary>
    /// The cash a <c>Buy</c> / <c>Sell</c> would book on its Account: principal plus the brokerage leg, with the same
    /// rounding as <see cref="PostBuy"/> and <see cref="PostSell"/>. The rebalance planner uses it (trade-fees R25).
    /// </summary>
    internal static decimal TradeCash(
        bool buy,
        decimal quantity,
        decimal price,
        string quoteCurrency,
        decimal fxRate,
        TradeFeeSchedule? feeSchedule,
        int quoteDecimalPlaces)
    {
        var gross = RoundMoney(quantity * price);
        var principal = buy ? -RoundMoney(gross * fxRate) : RoundMoney(quantity * price * fxRate);
        return principal + (BrokerageFee(feeSchedule, gross, quoteCurrency, fxRate, quoteDecimalPlaces)?.Leg ?? 0m);
    }

    private void AddBrokerageLeg(int accountId, string accountCurrency, BrokerageCharge? brokerage)
    {
        if (brokerage is null)
        {
            return;
        }

        var detail = TransactionFeeDetail.Create(
            TenantId, FeeKind.Brokerage, brokerage.ScheduleId, brokerage.Gross, brokerage.Fee, brokerage.QuoteCurrency);
        CashLegs.Add(TransactionCashLeg.CreateFee(TenantId, accountId, brokerage.Leg, accountCurrency, detail));
        FeeDetails.Add(detail);
    }

    /// <summary>
    /// The trade's fee: from the schedule the server read, or entered by the caller (external-caller-numbers R6),
    /// never both. None when neither is given or the fee rounds to 0.
    /// </summary>
    private static BrokerageCharge? TradeFee(
        TradeFeeSchedule? schedule,
        decimal? enteredFee,
        decimal gross,
        string quoteCurrency,
        decimal fxRate,
        int quoteDecimalPlaces)
    {
        if (enteredFee is null)
        {
            return BrokerageFee(schedule, gross, quoteCurrency, fxRate, quoteDecimalPlaces);
        }

        if (schedule is not null)
        {
            throw new DomainException("A trade fee comes from a trade fee schedule or is entered, not both.");
        }

        if (enteredFee.Value < 0)
        {
            throw new DomainException("Fee cannot be negative.");
        }

        var leg = -RoundMoney(enteredFee.Value * fxRate);
        return enteredFee.Value > 0m && leg < 0m
            ? new BrokerageCharge(null, gross, enteredFee.Value, quoteCurrency, leg)
            : null;
    }

    /// <summary>
    /// Orders R35: the execution detail of a trade. Every Transaction with source <c>OrderFill</c> has exactly one;
    /// no other Transaction has one.
    /// </summary>
    private static TransactionExecutionDetail? ExecutionOf(
        int tenantId,
        TransactionSource source,
        TradeExecution? execution,
        decimal price)
    {
        if (source.Kind == TransactionSourceKind.OrderFill)
        {
            return TransactionExecutionDetail.Create(
                tenantId, execution ?? throw new DomainException("An order fill needs its execution detail."), price);
        }

        return execution is null ? null : throw new DomainException("Only an order fill has an execution detail.");
    }

    /// <summary>
    /// Orders R33: the fee of an order fill is worked out on the order, across its fills, so the amount is given.
    /// The fee detail names the order's schedule, with the fill's own gross as basis amount (trade-fees R18). A fill
    /// under a schedule needs its amount; a fill of an order with no schedule takes none. None when the fee is 0.
    /// </summary>
    private static BrokerageCharge? FillFee(
        TradeFeeSchedule? schedule,
        decimal? fee,
        decimal gross,
        string quoteCurrency,
        decimal fxRate)
    {
        if (schedule is null)
        {
            return fee is null or 0m ? null : throw new DomainException("An order with no trade fee schedule charges no fee.");
        }

        if (!string.Equals(schedule.QuoteCurrency, quoteCurrency, StringComparison.Ordinal))
        {
            throw new DomainException("The trade fee schedule is for another quote currency.");
        }

        if (fee is not { } amount || amount < 0m)
        {
            throw new DomainException("A fill under a trade fee schedule needs its fee, and the fee cannot be negative.");
        }

        var leg = -RoundMoney(amount * fxRate);
        return amount > 0m && leg < 0m ? new BrokerageCharge(schedule.Id, gross, amount, quoteCurrency, leg) : null;
    }

    /// <summary>
    /// External caller numbers I2: a trade's FX detail is for its price currency to its account currency, at the rate
    /// its cash legs use.
    /// </summary>
    private static void EnsureTradeRate(AppliedFxRate? rate, string priceCurrency, string accountCurrency, decimal fxRate)
    {
        if (rate is null)
        {
            return;
        }

        if (!string.Equals(rate.BaseCurrency, priceCurrency, StringComparison.Ordinal)
            || !string.Equals(rate.QuoteCurrency, accountCurrency, StringComparison.Ordinal))
        {
            throw new DomainException("The rate must be for the price currency to the account currency.");
        }

        if (rate.Rate != fxRate)
        {
            throw new DomainException("The rate must be the one the cash legs use.");
        }
    }

    private sealed record BrokerageCharge(int? ScheduleId, decimal Gross, decimal Fee, string QuoteCurrency, decimal Leg);

    private static void EnsurePriced(Money price)
    {
        if (price.Amount <= 0)
        {
            throw new DomainException("Price must be greater than 0.");
        }
    }

    private static void EnsureSecurityAccount(AccountType accountType)
    {
        if (accountType is not AccountType.Brokerage and not AccountType.Other)
        {
            throw new DomainException($"Account type {accountType} is not allowed for holding securities.");
        }
    }

    private static void EnsureCanRelease(decimal quantity, decimal currentQuantity)
    {
        if (currentQuantity <= 0 || quantity > currentQuantity)
        {
            throw new DomainException("Quantity cannot exceed the holding quantity.");
        }
    }

    private static void EnsureSign(TransactionType type, decimal amount)
    {
        var invalid = type switch
        {
            TransactionType.TransferIn or TransactionType.Opening => amount <= 0,
            TransactionType.TransferOut or TransactionType.CloseOut => amount >= 0,
            TransactionType.Interest => amount == 0,
            _ => true
        };

        if (invalid)
        {
            throw new DomainException("Amount sign is not valid for this transaction type.");
        }
    }
}
