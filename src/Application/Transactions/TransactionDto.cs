using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Reports.CustomerPricingErrorNotice;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.CustomerUnitConfirmation;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Transactions;

public sealed class TransactionDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    public required string Type { get; init; }

    /// <summary>The process that wrote the Transaction (transaction-source R10).</summary>
    public TransactionSourceDto? Source { get; init; }

    /// <summary>Cash legs on Accounts the caller can see. Empty when the type has no cash leg.</summary>
    public required IReadOnlyList<TransactionCashDto> Cash { get; init; }

    /// <summary>Serialised in UTC with Z by the webapi JSON options (fixes/utc-instants.md).</summary>
    public required DateTimeOffset BookedAt { get; init; }

    public string? Memo { get; init; }

    public string? Reference { get; init; }

    public Guid? OriginalTransactionId { get; init; }

    public Guid? ReversedByTransactionId { get; init; }

    public required string RowVersion { get; init; }

    /// <summary>Security legs on Accounts the caller can see. Empty when the type has no security leg.</summary>
    public required IReadOnlyList<TransactionSecurityDto> Security { get; init; }

    /// <summary>The rate the Transaction used, when it has an FX detail; otherwise null (FX conversions R22).</summary>
    public TransactionFxDto? Fx { get; init; }

    /// <summary>Why an adjustment was entered, on an <c>Adjustment</c> and its Reversal; otherwise null (adjustments R21).</summary>
    public TransactionAdjustmentDto? Adjustment { get; init; }

    /// <summary>The bank's details, on a deposit and on its Reversal; otherwise null (deposit-matching R36).</summary>
    public TransactionBankReceiptDto? BankReceipt { get; init; }

    /// <summary>The bank's details, on a payout and on its Reversal; otherwise null (withdrawals R41).</summary>
    public TransactionPaymentDto? Payment { get; init; }

    /// <summary>The period an interest posting pays, on the posting and its Reversal; otherwise null (interest-run R34).</summary>
    public TransactionInterestDto? Interest { get; init; }

    /// <summary>The advisory fee charge a <c>Fee</c> Transaction collected for; otherwise null
    /// (advisory-fee-collection R29).</summary>
    public TransactionAdvisoryFeeDto? AdvisoryFee { get; init; }

    /// <summary>The fund charge payment behind a <c>Fee</c> of a fund account and its Reversal; otherwise null (fund-charges
    /// R40).</summary>
    public TransactionFundChargeDto? FundCharge { get; init; }

    /// <summary>The event behind an entitlement posting, on the posting and its Reversal; otherwise null
    /// (corporate-actions R37).</summary>
    public TransactionCorporateActionDto? CorporateAction { get; init; }

    /// <summary>The broker's execution, on the Transaction of an order fill and on its Reversal; otherwise null
    /// (orders R38).</summary>
    public TransactionExecutionDto? Execution { get; init; }

    /// <summary>Where a migrated opening balance came from, on a Transaction a migration batch wrote; otherwise null
    /// (migration-batches R31).</summary>
    public TransactionMigrationDto? Migration { get; init; }

    /// <summary>The transfer behind a <c>StockIn</c> or <c>StockOut</c> an in-kind transfer wrote, and its Reversal;
    /// otherwise null (in-kind-transfers R42).</summary>
    public TransactionInKindTransferDto? InKindTransfer { get; init; }

    /// <summary>Dividends R50: the dividend behind a <c>Dividend</c> and its Reversal; otherwise null.</summary>
    public TransactionDividendDto? Dividend { get; init; }

    /// <summary>Fund-dealing R45: the deal behind a <c>UnitIssue</c> or a <c>UnitCancellation</c>; otherwise null.</summary>
    public TransactionUnitDealingDto? UnitDealing { get; init; }

    /// <summary>Fund-pricing-errors R44: the compensation behind a <c>UnitIssue</c> or a <c>UnitCompensation</c>; otherwise
    /// null.</summary>
    public TransactionPricingErrorCompensationDto? PricingErrorCompensation { get; init; }

    /// <summary>Fund-pricing-errors R44: the pricing error for which the firm paid a <c>TransferIn</c> into the fund; otherwise
    /// null.</summary>
    public TransactionPricingErrorPaymentDto? PricingErrorPayment { get; init; }

    /// <summary>Fund-tax R42: the tax line behind units that were cancelled for tax or issued for a tax credit; otherwise
    /// null.</summary>
    public TransactionFundTaxDto? FundTax { get; init; }

    /// <summary>Fund-tax R42: the quarter whose tax the fund paid Inland Revenue, or was refunded; otherwise null.</summary>
    public TransactionFundTaxPaymentDto? FundTaxPayment { get; init; }

    /// <summary>Backdated entries R31: on a Transaction that caused a ledger replay, the number of legs it restated;
    /// otherwise null.</summary>
    public TransactionLedgerReplayDto? LedgerReplay { get; init; }
}

/// <summary>Backdated entries R31: the legs a ledger replay caused by this Transaction restated.</summary>
public sealed record TransactionLedgerReplayDto(int RestatedLegs);

/// <summary>Backdated entries R31: the cost a restated leg was posted with, and the time of its last restatement.</summary>
public sealed record TransactionRestatedDto(decimal PostedCost, DateTimeOffset RestatedAt);

/// <summary>Dividends R50: the corporate action, the instrument, the entitled quantity and the terms of a dividend,
/// with its reinvestment when there was one. A hand-entered dividend has no corporate action, and may have no amount
/// per share and no ex-date (external-income R26).</summary>
public sealed record TransactionDividendDto(
    Guid? CorporateActionId,
    TransactionDividendInstrumentDto Instrument,
    decimal Quantity,
    decimal? AmountPerShare,
    string Currency,
    string TaxSource,
    decimal ImputationCredit,
    decimal? ReinvestedQuantity,
    decimal? ReinvestmentPrice,
    string? ExDate,
    string? RecordDate,
    string? PaymentDate);

public sealed record TransactionDividendInstrumentDto(Guid Id, string Symbol, string Name);

/// <summary>In-kind-transfers R42: the transfer, the counterparty with the account masked, and the custodian's side.</summary>
public sealed record TransactionInKindTransferDto(
    Guid TransferId,
    string Direction,
    string CounterpartyName,
    string CounterpartyAccount,
    bool ChangesBeneficialOwner,
    string? AcquiredOn,
    string SettlementDate,
    string CustodianReference);

/// <summary>Migration-batches R31: the date the previous provider's statement was taken and the provider.</summary>
public sealed record TransactionMigrationDto(string AsOfDate, string PreviousProvider);

/// <summary>Fund-dealing R45: an application or a redemption that was dealt: the fund, the instruction, and the units at the price of
/// the pricing day. The units of a compensation for a pricing error have no instruction (fund-pricing-errors R44).</summary>
public sealed record TransactionUnitDealingDto(
    Guid ManagedFundId,
    string ManagedFundName,
    Guid? DealingInstructionId,
    string PricingDay,
    decimal UnitPrice,
    decimal Units)
{
    /// <summary>Fund-dealing R40: the Unit Confirmation of the deal; none is looked up for a report.</summary>
    public UnitDocumentsDto Documents { get; init; } = new(null);

    /// <summary>Fund-dealing R40: each deal with the documents of its instruction.</summary>
    public static async Task<IReadOnlyDictionary<int, TransactionUnitDealingDto>> WithDocumentsAsync(
        IApplicationDbContext db, IReadOnlyDictionary<int, TransactionUnitDealingDto> deals, CancellationToken cancellationToken)
    {
        if (deals.Count == 0)
        {
            return deals;
        }

        var documents = await UnitDocuments.ForInstructionsAsync(
            db, deals.Values.Select(deal => deal.DealingInstructionId).OfType<Guid>().ToList(), cancellationToken);
        return deals.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.DealingInstructionId is { } id ? pair.Value with { Documents = documents[id] } : pair.Value);
    }
}

/// <summary>Fund-pricing-errors R44: what a unit holder was given for a pricing error of the fund, and the notice of it.</summary>
public sealed record TransactionPricingErrorCompensationDto(
    Guid ManagedFundId, string ManagedFundName, Guid PricingErrorId, Guid CompensationLineId, CompensationDocumentsDto Documents)
{
    /// <summary>Fund-pricing-errors R43: each compensation with the notice of its line; none is looked up for a report.</summary>
    public static async Task<IReadOnlyDictionary<int, TransactionPricingErrorCompensationDto>> WithDocumentsAsync(
        IApplicationDbContext db, IReadOnlyDictionary<int, TransactionPricingErrorCompensationDto> compensations,
        CancellationToken cancellationToken)
    {
        if (compensations.Count == 0)
        {
            return compensations;
        }

        var documents = await PricingErrorNotices.ForLinesAsync(
            db, compensations.Values.Select(row => row.CompensationLineId).ToList(), cancellationToken);
        return compensations.ToDictionary(pair => pair.Key, pair => pair.Value with { Documents = documents[pair.Value.CompensationLineId] });
    }
}

/// <summary>Fund-pricing-errors R44: the firm's payment into the fund for a pricing error.</summary>
public sealed record TransactionPricingErrorPaymentDto(Guid ManagedFundId, Guid PricingErrorId);

/// <summary>Fund-tax R42: the tax of an Account for a quarter of a managed fund, on the Transaction that moved its units.</summary>
public sealed record TransactionFundTaxDto(
    Guid ManagedFundId, string ManagedFundName, Guid FundTaxQuarterId, Guid FundTaxLineId, int TaxYear, DateOnly From, DateOnly To, string Outcome);

/// <summary>Fund-tax R42: the payment of the tax of a managed fund to Inland Revenue, or its refund, with what it settled of each quarter and
/// the difference of the bank's line (R46).</summary>
public sealed record TransactionFundTaxPaymentDto(
    Guid ManagedFundId, decimal Difference, string? DifferenceReason, IReadOnlyList<TransactionFundTaxPaymentQuarterDto> Quarters);

/// <summary>Fund-tax R42: <c>Amount</c> is above 0 for a tax and below 0 for a refund.</summary>
public sealed record TransactionFundTaxPaymentQuarterDto(Guid FundTaxQuarterId, int TaxYear, int Quarter, decimal Amount);

/// <summary>An order fill's execution detail (orders R35, R38). <see cref="SettledAt"/> is read from the fill.</summary>
public sealed class TransactionExecutionDto
{
    public required Guid OrderId { get; init; }

    public required Guid FillId { get; init; }

    public required decimal Price { get; init; }

    public required string TradeDate { get; init; }

    public required string SettlementDate { get; init; }

    /// <summary>The broker's contract note; null when the broker sent none.</summary>
    public string? BrokerReference { get; init; }

    /// <summary>When the broker said the fill settled; null until then (R43).</summary>
    public DateTimeOffset? SettledAt { get; init; }

    /// <summary>Trade-settlement R34: when the broker took the fill back; null when it did not.</summary>
    public DateTimeOffset? BrokenAt { get; init; }

    /// <summary>Trade-confirmation R25: the confirmation and the cancellation notice of the fill.</summary>
    public TradeDocumentsDto? Documents { get; init; }

    /// <summary>Trade-confirmation R25: the execution detail of each fill's Transaction or Reversal, with the documents
    /// of its fill.</summary>
    public static async Task<IReadOnlyDictionary<int, TransactionExecutionDto>> WithDocumentsAsync(
        IApplicationDbContext db, IReadOnlyDictionary<int, TransactionExecutionDto> executions, CancellationToken cancellationToken)
    {
        var documents = await TradeDocuments.ForFillsAsync(db, executions.Values.Select(row => row.FillId).ToList(), cancellationToken);
        return executions.ToDictionary(
            pair => pair.Key,
            pair => new TransactionExecutionDto
            {
                OrderId = pair.Value.OrderId,
                FillId = pair.Value.FillId,
                Price = pair.Value.Price,
                TradeDate = pair.Value.TradeDate,
                SettlementDate = pair.Value.SettlementDate,
                BrokerReference = pair.Value.BrokerReference,
                SettledAt = pair.Value.SettledAt,
                BrokenAt = pair.Value.BrokenAt,
                Documents = documents[pair.Value.FillId]
            });
    }
}

/// <summary>An entitlement posting's corporate action detail (corporate-actions R27, R37).</summary>
public sealed class TransactionCorporateActionDto
{
    public required Guid Id { get; init; }

    public required string Kind { get; init; }

    public required int RatioNew { get; init; }

    public required int RatioHeld { get; init; }

    public required string ExDate { get; init; }

    public string? RecordDate { get; init; }

    public string? PaymentDate { get; init; }

    public required decimal QuantityBefore { get; init; }

    public required decimal QuantityAfter { get; init; }
}

/// <summary>An interest posting's interest detail (interest-run R26, R34).</summary>
public sealed class TransactionInterestDto
{
    public required string PeriodFrom { get; init; }

    public required string PeriodTo { get; init; }

    public required int Days { get; init; }

    public required decimal AccruedAmount { get; init; }

    public required decimal GrossAmount { get; init; }
}

/// <summary>A <c>Tax</c> leg's tax detail (interest-run R25, R34). <see cref="Amount"/> is the tax, positive.</summary>
public sealed class TransactionTaxDto
{
    public required string Kind { get; init; }

    public required decimal RatePercent { get; init; }

    public required decimal BasisAmount { get; init; }

    public required decimal Amount { get; init; }

    public required string Currency { get; init; }
}

/// <summary>A payout's payment detail (withdrawals R41). <see cref="PayeeAccount"/> is masked.</summary>
public sealed class TransactionPaymentDto
{
    public required string ValueDate { get; init; }

    public string? Reference { get; init; }

    public string? PayeeName { get; init; }

    public string? PayeeAccount { get; init; }
}

/// <summary>A deposit's bank receipt detail (deposit-matching R36). <see cref="PayerAccount"/> is masked.</summary>
public sealed class TransactionBankReceiptDto
{
    public required string ValueDate { get; init; }

    public string? Reference { get; init; }

    public string? PayerName { get; init; }

    public string? PayerAccount { get; init; }
}

/// <summary><see cref="Reason"/> is the <c>AdjustmentReason</c> name (adjustments R21).</summary>
public sealed class TransactionAdjustmentDto
{
    public required string Reason { get; init; }
}

/// <summary>
/// The source on the transaction item: <see cref="Kind"/> is the enum name (<c>Manual</c>, <c>Seed</c>,
/// <c>Rebalance</c>); <see cref="Id"/> is the source PublicId, or null (transaction-source R10).
/// </summary>
public sealed class TransactionSourceDto
{
    public required string Kind { get; init; }

    public Guid? Id { get; init; }
}

public sealed class TransactionCashDto
{
    public required Guid AccountId { get; init; }

    public required string AccountName { get; init; }

    /// <summary>Null on a leg of a fund account (managed-funds R15).</summary>
    public required Guid? CustomerId { get; init; }

    public required string? CustomerName { get; init; }

    /// <summary>The managed fund that owns the leg's account; null on an Account of a Customer.</summary>
    public Guid? ManagedFundId { get; init; }

    public string? ManagedFundName { get; init; }

    /// <summary><c>Principal</c>, <c>Fee</c> (trade-fees §8.1) or <c>Tax</c> (interest-run R34).</summary>
    public required string Role { get; init; }

    /// <summary>In the Account currency.</summary>
    public required decimal Amount { get; init; }

    public required string Currency { get; init; }

    /// <summary>The fee detail on a <c>Fee</c> leg; null on a <c>Principal</c> leg (trade-fees §8.1).</summary>
    public TransactionFeeDto? Fee { get; init; }

    /// <summary>The tax detail on a <c>Tax</c> leg; null on any other leg (interest-run R34).</summary>
    public TransactionTaxDto? Tax { get; init; }
}

/// <summary>Advisory-fee-collection R29: the charge behind a <c>Fee</c> Transaction of kind <c>Advisory</c>.</summary>
public sealed class TransactionAdvisoryFeeDto
{
    public required Guid ChargeId { get; init; }

    public required string PeriodFrom { get; init; }

    public required string PeriodTo { get; init; }

    public required int Days { get; init; }

    public required decimal ChargeAmount { get; init; }
}

/// <summary>Fund-charges R40: the payment behind a <c>Fee</c> Transaction of kind <c>Management</c> or
/// <c>FundExpense</c>.</summary>
public sealed record TransactionFundChargeDto(
    Guid ManagedFundId,
    string ManagedFundName,
    Guid FundChargePaymentId,
    string Kind,
    string? FundExpenseName,
    string PeriodFrom,
    string PeriodTo);

/// <summary>A <c>Fee</c> leg's fee detail. <see cref="Amount"/> is in the quote currency (trade-fees R18).</summary>
public sealed class TransactionFeeDto
{
    public required string Kind { get; init; }

    public Guid? ScheduleId { get; init; }

    /// <summary>Advisory-fee-collection R29: the advisory fee charge an <c>Advisory</c> fee collected for; null on any
    /// other kind.</summary>
    public Guid? ChargeId { get; init; }

    public required decimal BasisAmount { get; init; }

    public required decimal Amount { get; init; }

    public required string Currency { get; init; }
}

public sealed class TransactionSecurityDto
{
    public required Guid AccountId { get; init; }

    public required string AccountName { get; init; }

    /// <summary>Null on a leg of a fund account (managed-funds R15).</summary>
    public required Guid? CustomerId { get; init; }

    public required string? CustomerName { get; init; }

    /// <summary>The managed fund that owns the leg's account; null on an Account of a Customer.</summary>
    public Guid? ManagedFundId { get; init; }

    public string? ManagedFundName { get; init; }

    public required Guid InstrumentId { get; init; }

    public required string Symbol { get; init; }

    public required string InstrumentName { get; init; }

    public required decimal Quantity { get; init; }

    public required decimal Cost { get; init; }

    public required string CostCurrency { get; init; }

    /// <summary>Backdated entries R31: on a leg a ledger replay restated, the posted cost and the last restatement;
    /// otherwise null. <see cref="Cost"/> is the cost the leg stores now.</summary>
    public TransactionRestatedDto? Restated { get; init; }
}

public sealed class TransactionFxDto
{
    public required string BaseCurrency { get; init; }

    public required string QuoteCurrency { get; init; }

    public required decimal Rate { get; init; }

    public required string RateAsOfDate { get; init; }
}

internal static class TransactionSourceMapping
{
    public static TransactionSourceDto ToDto(TransactionSource source) => new()
    {
        Kind = source.Kind.ToString(),
        Id = source.PublicId
    };
}
