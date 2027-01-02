using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Transactions;

/// <summary>Reads the legs on visible Accounts as item DTOs, each with its leg account and the owner of it: a Customer, or a managed
/// fund (managed-funds R15).</summary>
internal static class TransactionLegReader
{
    public static async Task<TransactionLegs> LoadAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> transactionIds,
        IQueryable<int> visibleAccountIds,
        CancellationToken cancellationToken)
    {
        var cashRows = await (
            from leg in db.TransactionCashLegs.AsNoTracking()
            join owned in OwnedAccount.Query(db).AsNoTracking() on leg.AccountId equals owned.Account.Id
            where transactionIds.Contains(leg.TransactionId) && visibleAccountIds.Contains(leg.AccountId)
            orderby leg.Id
            select new
            {
                leg.Id,
                leg.TransactionId,
                AccountId = owned.Account.PublicId,
                AccountName = owned.Account.Name,
                CustomerId = owned.Customer == null ? (Guid?)null : owned.Customer.PublicId,
                CustomerName = owned.Customer == null ? null : owned.Customer.Name,
                ManagedFundId = owned.Fund == null ? (Guid?)null : owned.Fund.PublicId,
                ManagedFundName = owned.Fund == null ? null : owned.Fund.Name,
                leg.Role,
                leg.Amount,
                leg.Currency
            }).ToListAsync(cancellationToken);

        var feeRows = await (
            from detail in db.TransactionFeeDetails.AsNoTracking()
            join schedule in db.TradeFeeSchedules.AsNoTracking() on detail.TradeFeeScheduleId equals schedule.Id into schedules
            from schedule in schedules.DefaultIfEmpty()
            join charge in db.AdvisoryFeeCharges.AsNoTracking() on detail.AdvisoryFeeChargeId equals charge.Id into charges
            from charge in charges.DefaultIfEmpty()
            where transactionIds.Contains(detail.TransactionId)
            select new
            {
                detail.CashLegId,
                detail.TransactionId,
                detail.Kind,
                ScheduleId = schedule == null ? (Guid?)null : schedule.PublicId,
                ChargeId = charge == null ? (Guid?)null : charge.PublicId,
                ChargePeriodFrom = charge == null ? (DateOnly?)null : charge.PeriodFrom,
                ChargePeriodTo = charge == null ? (DateOnly?)null : charge.PeriodTo,
                ChargeDays = charge == null ? 0 : charge.Days,
                ChargeAmount = charge == null ? 0m : charge.Amount,
                detail.BasisAmount,
                detail.FeeAmount,
                detail.Currency
            }).ToDictionaryAsync(row => row.CashLegId, cancellationToken);

        // Fund-charges R40: the Reversal has a fee detail of its own, which names the same payment.
        var chargeRows = await (
                from detail in db.TransactionFeeDetails.AsNoTracking()
                join payment in db.FundChargePayments.AsNoTracking() on detail.FundChargePaymentId equals payment.Id
                join fund in db.ManagedFunds.AsNoTracking() on payment.ManagedFundId equals fund.Id
                join expense in db.FundExpenses.AsNoTracking() on payment.FundExpenseId equals expense.Id into expenses
                from expense in expenses.DefaultIfEmpty()
                where transactionIds.Contains(detail.TransactionId)
                select new
                {
                    detail.TransactionId,
                    FundId = fund.PublicId,
                    FundName = fund.Name,
                    payment.PublicId,
                    payment.Kind,
                    ExpenseName = expense == null ? null : expense.Name,
                    payment.PeriodFrom,
                    payment.PeriodTo
                })
            .ToListAsync(cancellationToken);

        var taxRows = await db.TransactionTaxDetails.AsNoTracking()
            .Where(detail => transactionIds.Contains(detail.TransactionId))
            .Select(detail => new
            {
                detail.CashLegId,
                detail.Kind,
                detail.RatePercent,
                detail.BasisAmount,
                detail.TaxAmount,
                detail.Currency
            }).ToDictionaryAsync(row => row.CashLegId, cancellationToken);

        var migrationRows = await db.Transactions.AsNoTracking()
            .Where(transaction => transactionIds.Contains(transaction.Id) && transaction.MigrationDetail != null)
            .Select(transaction => new
            {
                transaction.Id,
                transaction.MigrationDetail!.AsOfDate,
                transaction.MigrationDetail.PreviousProvider
            }).ToListAsync(cancellationToken);

        var inKindRows = await (
                from transaction in db.Transactions.AsNoTracking()
                where transactionIds.Contains(transaction.Id) && transaction.InKindTransferDetail != null
                join transfer in db.InKindTransfers.AsNoTracking()
                    on transaction.InKindTransferDetail!.TransferPublicId equals transfer.PublicId into transfers
                from transfer in transfers.DefaultIfEmpty()
                select new
                {
                    transaction.Id,
                    Detail = transaction.InKindTransferDetail!,
                    Direction = transfer == null ? (MyWealthV2.Domain.Enums.TransferDirection?)null : transfer.Direction
                })
            .ToListAsync(cancellationToken);

        var interestRows = await db.TransactionInterestDetails.AsNoTracking()
            .Where(detail => transactionIds.Contains(detail.TransactionId))
            .ToListAsync(cancellationToken);

        var corporateActionRows = await (
            from detail in db.TransactionCorporateActionDetails.AsNoTracking()
            join transaction in db.Transactions.AsNoTracking() on detail.TransactionId equals transaction.Id
            join original in db.Transactions.AsNoTracking() on transaction.OriginalTransactionId equals original.Id into originals
            from original in originals.DefaultIfEmpty()
            where transactionIds.Contains(detail.TransactionId)
            select new
            {
                detail,
                ActionId = transaction.SourceKind == Domain.Enums.TransactionSourceKind.CorporateAction
                    ? transaction.SourcePublicId
                    : original == null ? null : original.SourcePublicId
            }).ToListAsync(cancellationToken);

        // Dividends R50: the dividend of a Dividend, and of the Transaction a Reversal undoes.
        var dividendRows = await (
            from detail in db.TransactionDividendDetails.AsNoTracking()
            join transaction in db.Transactions.AsNoTracking() on detail.TransactionId equals transaction.Id
            join original in db.Transactions.AsNoTracking() on transaction.OriginalTransactionId equals original.Id into originals
            from original in originals.DefaultIfEmpty()
            join instrument in db.Instruments.AsNoTracking() on detail.InstrumentId equals instrument.Id
            where transactionIds.Contains(detail.TransactionId)
            select new
            {
                detail,
                ActionId = transaction.SourceKind == Domain.Enums.TransactionSourceKind.CorporateAction
                    ? transaction.SourcePublicId
                    : original != null && original.SourceKind == Domain.Enums.TransactionSourceKind.CorporateAction
                        ? original.SourcePublicId
                        : null,
                Instrument = new TransactionDividendInstrumentDto(instrument.PublicId, instrument.Symbol, instrument.Name)
            }).ToListAsync(cancellationToken);

        // Fund-dealing R45: the deal of a UnitIssue or a UnitCancellation; its instruction is the source,
        // unless it is a compensation (fund-pricing-errors R44).
        var unitDealings = await (
                from transaction in db.Transactions.AsNoTracking()
                where transactionIds.Contains(transaction.Id) && transaction.UnitDealingDetail != null
                join fund in db.ManagedFunds.AsNoTracking() on transaction.UnitDealingDetail!.ManagedFundId equals fund.Id
                select new
                {
                    transaction.Id,
                    FundId = fund.PublicId,
                    fund.Name,
                    InstructionId = transaction.SourceKind == TransactionSourceKind.DealingInstruction ? transaction.SourcePublicId : null,
                    transaction.UnitDealingDetail!.PricingDay,
                    transaction.UnitDealingDetail.UnitPrice,
                    transaction.UnitDealingDetail.Units
                })
            .ToDictionaryAsync(
                row => row.Id,
                row => new TransactionUnitDealingDto(
                    row.FundId, row.Name, row.InstructionId, row.PricingDay.ToString("yyyy-MM-dd"), row.UnitPrice, row.Units),
                cancellationToken);

        // Fund-pricing-errors R44: the compensation line is the source of the units and of the money.
        var compensations = await (
                from transaction in db.Transactions.AsNoTracking()
                where transactionIds.Contains(transaction.Id) && transaction.SourceKind == TransactionSourceKind.PricingErrorCompensation
                join line in db.PricingErrorCompensationLines.AsNoTracking() on transaction.SourcePublicId equals line.PublicId
                join error in db.PricingErrors.AsNoTracking() on line.PricingErrorId equals error.Id
                join fund in db.ManagedFunds.AsNoTracking() on error.ManagedFundId equals fund.Id
                select new { transaction.Id, FundId = fund.PublicId, fund.Name, ErrorId = error.PublicId, LineId = line.PublicId })
            .ToDictionaryAsync(
                row => row.Id,
                row => new TransactionPricingErrorCompensationDto(
                    row.FundId, row.Name, row.ErrorId, row.LineId, new CompensationDocumentsDto(null)),
                cancellationToken);
        var errorPayments = await (
                from transaction in db.Transactions.AsNoTracking()
                where transactionIds.Contains(transaction.Id) && transaction.SourceKind == TransactionSourceKind.PricingErrorPayment
                join error in db.PricingErrors.AsNoTracking() on transaction.SourcePublicId equals error.PublicId
                join fund in db.ManagedFunds.AsNoTracking() on error.ManagedFundId equals fund.Id
                select new { transaction.Id, FundId = fund.PublicId, ErrorId = error.PublicId })
            .ToDictionaryAsync(row => row.Id, row => new TransactionPricingErrorPaymentDto(row.FundId, row.ErrorId), cancellationToken);

        // Fund-tax R42: the tax line is the source of the units, and the payment that of the money.
        var taxes = await (
                from transaction in db.Transactions.AsNoTracking()
                where transactionIds.Contains(transaction.Id) && transaction.SourceKind == TransactionSourceKind.FundTax
                join line in db.FundTaxLines.AsNoTracking() on transaction.SourcePublicId equals line.PublicId
                join quarter in db.FundTaxQuarters.AsNoTracking() on line.FundTaxQuarterId equals quarter.Id
                join fund in db.ManagedFunds.AsNoTracking() on quarter.ManagedFundId equals fund.Id
                select new
                {
                    transaction.Id,
                    FundId = fund.PublicId,
                    fund.Name,
                    QuarterId = quarter.PublicId,
                    LineId = line.PublicId,
                    quarter.TaxYear,
                    quarter.From,
                    quarter.To,
                    line.Outcome
                })
            .ToDictionaryAsync(
                row => row.Id,
                row => new TransactionFundTaxDto(
                    row.FundId, row.Name, row.QuarterId, row.LineId, row.TaxYear, row.From, row.To, row.Outcome.ToString()!),
                cancellationToken);
        var taxPayments = (await (
                    from transaction in db.Transactions.AsNoTracking()
                    where transactionIds.Contains(transaction.Id) && transaction.SourceKind == TransactionSourceKind.FundTaxPayment
                    join payment in db.FundTaxPayments.AsNoTracking() on transaction.SourcePublicId equals payment.PublicId
                    join fund in db.ManagedFunds.AsNoTracking() on payment.ManagedFundId equals fund.Id
                    join part in db.FundTaxPaymentParts.AsNoTracking() on payment.Id equals part.FundTaxPaymentId
                    join quarter in db.FundTaxQuarters.AsNoTracking() on part.FundTaxQuarterId equals quarter.Id
                    orderby quarter.To
                    select new
                    {
                        transaction.Id,
                        FundId = fund.PublicId,
                        payment.Difference,
                        payment.DifferenceReason,
                        Quarter = new TransactionFundTaxPaymentQuarterDto(quarter.PublicId, quarter.TaxYear, quarter.Quarter, part.Amount)
                    })
                .ToListAsync(cancellationToken))
            .GroupBy(row => row.Id)
            .ToDictionary(
                group => group.Key,
                group => new TransactionFundTaxPaymentDto(
                    group.First().FundId, group.First().Difference, group.First().DifferenceReason, [.. group.Select(row => row.Quarter)]));

        // Orders R38: the execution of a fill; the order is the source of the fill or of the Transaction a Reversal
        // undoes, and whether it settled is on the fill.
        var executionRows = await (
            from detail in db.TransactionExecutionDetails.AsNoTracking()
            join transaction in db.Transactions.AsNoTracking() on detail.TransactionId equals transaction.Id
            join original in db.Transactions.AsNoTracking() on transaction.OriginalTransactionId equals original.Id into originals
            from original in originals.DefaultIfEmpty()
            join fill in db.OrderFills.AsNoTracking() on detail.FillPublicId equals fill.PublicId into fills
            from fill in fills.DefaultIfEmpty()
            where transactionIds.Contains(detail.TransactionId)
            select new
            {
                detail,
                OrderId = transaction.SourceKind == Domain.Enums.TransactionSourceKind.OrderFill
                    ? transaction.SourcePublicId
                    : original == null ? null : original.SourcePublicId,
                SettledAt = fill == null ? null : fill.SettledAt,
                BrokenAt = fill == null ? null : fill.BrokenAt
            }).ToListAsync(cancellationToken);

        var securityRows = await (
            from leg in db.TransactionSecurityLegs.AsNoTracking()
            join owned in OwnedAccount.Query(db).AsNoTracking() on leg.AccountId equals owned.Account.Id
            join instrument in db.Instruments.AsNoTracking() on leg.InstrumentId equals instrument.Id
            where transactionIds.Contains(leg.TransactionId) && visibleAccountIds.Contains(leg.AccountId)
            orderby leg.Id
            select new
            {
                leg.TransactionId,
                AccountKey = leg.AccountId,
                InstrumentKey = leg.InstrumentId,
                AccountId = owned.Account.PublicId,
                AccountName = owned.Account.Name,
                CustomerId = owned.Customer == null ? (Guid?)null : owned.Customer.PublicId,
                CustomerName = owned.Customer == null ? null : owned.Customer.Name,
                ManagedFundId = owned.Fund == null ? (Guid?)null : owned.Fund.PublicId,
                ManagedFundName = owned.Fund == null ? null : owned.Fund.Name,
                InstrumentId = instrument.PublicId,
                instrument.Symbol,
                InstrumentName = instrument.Name,
                leg.Quantity,
                leg.CostAmount,
                leg.CostCurrency
            }).ToListAsync(cancellationToken);

        // Backdated entries R31: a leg a ledger replay restated has the cost it was posted with (the cost before of its
        // first record) and the time of its last restatement. A Transaction has at most one security leg on a holding.
        var restatedRows = await (
                from replayLeg in db.LedgerReplayLegs.AsNoTracking()
                join replay in db.LedgerReplays.AsNoTracking() on replayLeg.LedgerReplayId equals replay.Id
                where transactionIds.Contains(replayLeg.TransactionId)
                select new { replayLeg.TransactionId, replay.AccountId, replay.InstrumentId, replay.ReplayedAt, replay.Id, replayLeg.CostBefore })
            .ToListAsync(cancellationToken);
        var restated = restatedRows
            .GroupBy(row => (row.TransactionId, row.AccountId, row.InstrumentId))
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var ordered = group.OrderBy(row => row.ReplayedAt).ThenBy(row => row.Id).ToList();
                    return new TransactionRestatedDto(ordered[0].CostBefore, ordered[^1].ReplayedAt);
                });

        // Backdated entries R31: the legs that the ledger replays a Transaction caused restated.
        var ledgerReplays = (await db.LedgerReplays.AsNoTracking()
                .Where(replay => replay.CauseTransactionId != null && transactionIds.Contains(replay.CauseTransactionId.Value))
                .Select(replay => new { CauseTransactionId = replay.CauseTransactionId!.Value, replay.RestatedLegs })
                .ToListAsync(cancellationToken))
            .GroupBy(row => row.CauseTransactionId)
            .ToDictionary(group => group.Key, group => new TransactionLedgerReplayDto(group.Sum(row => row.RestatedLegs)));

        var fxRows = await db.Transactions.AsNoTracking()
            .Where(transaction => transactionIds.Contains(transaction.Id) && transaction.FxDetail != null)
            .Select(transaction => new
            {
                transaction.Id,
                transaction.FxDetail!.BaseCurrency,
                transaction.FxDetail.QuoteCurrency,
                transaction.FxDetail.Rate,
                transaction.FxDetail.RateAsOfDate
            }).ToListAsync(cancellationToken);

        var adjustmentRows = await db.Transactions.AsNoTracking()
            .Where(transaction => transactionIds.Contains(transaction.Id) && transaction.AdjustmentDetail != null)
            .Select(transaction => new { transaction.Id, transaction.AdjustmentDetail!.Reason })
            .ToListAsync(cancellationToken);

        var receiptRows = await db.Transactions.AsNoTracking()
            .Where(transaction => transactionIds.Contains(transaction.Id) && transaction.BankReceiptDetail != null)
            .Select(transaction => new
            {
                transaction.Id,
                transaction.BankReceiptDetail!.ValueDate,
                transaction.BankReceiptDetail.Reference,
                transaction.BankReceiptDetail.PayerName,
                transaction.BankReceiptDetail.PayerAccount
            }).ToListAsync(cancellationToken);

        var paymentRows = await db.Transactions.AsNoTracking()
            .Where(transaction => transactionIds.Contains(transaction.Id) && transaction.PaymentDetail != null)
            .Select(transaction => new
            {
                transaction.Id,
                transaction.PaymentDetail!.ValueDate,
                transaction.PaymentDetail.Reference,
                transaction.PaymentDetail.PayeeName,
                transaction.PaymentDetail.PayeeAccount
            }).ToListAsync(cancellationToken);

        return new TransactionLegs(
            cashRows.ToLookup(row => row.TransactionId, row => new TransactionCashDto
            {
                AccountId = row.AccountId,
                AccountName = row.AccountName,
                CustomerId = row.CustomerId,
                CustomerName = row.CustomerName,
                ManagedFundId = row.ManagedFundId,
                ManagedFundName = row.ManagedFundName,
                Role = row.Role.ToString(),
                Amount = row.Amount,
                Currency = row.Currency.Trim(),
                Fee = feeRows.TryGetValue(row.Id, out var fee)
                    ? new TransactionFeeDto
                    {
                        Kind = fee.Kind.ToString(),
                        ScheduleId = fee.ScheduleId,
                        ChargeId = fee.ChargeId,
                        BasisAmount = fee.BasisAmount,
                        Amount = fee.FeeAmount,
                        Currency = fee.Currency.Trim()
                    }
                    : null,
                Tax = taxRows.TryGetValue(row.Id, out var tax)
                    ? new TransactionTaxDto
                    {
                        Kind = tax.Kind.ToString(),
                        RatePercent = tax.RatePercent,
                        BasisAmount = tax.BasisAmount,
                        Amount = tax.TaxAmount,
                        Currency = tax.Currency.Trim()
                    }
                    : null
            }),
            securityRows.ToLookup(row => row.TransactionId, row => new TransactionSecurityDto
            {
                AccountId = row.AccountId,
                AccountName = row.AccountName,
                CustomerId = row.CustomerId,
                CustomerName = row.CustomerName,
                ManagedFundId = row.ManagedFundId,
                ManagedFundName = row.ManagedFundName,
                InstrumentId = row.InstrumentId,
                Symbol = row.Symbol,
                InstrumentName = row.InstrumentName,
                Quantity = row.Quantity,
                Cost = row.CostAmount,
                CostCurrency = row.CostCurrency.Trim(),
                Restated = restated.GetValueOrDefault((row.TransactionId, row.AccountKey, row.InstrumentKey))
            }),
            fxRows.ToDictionary(row => row.Id, row => new TransactionFxDto
            {
                BaseCurrency = row.BaseCurrency.Trim(),
                QuoteCurrency = row.QuoteCurrency.Trim(),
                Rate = row.Rate,
                RateAsOfDate = row.RateAsOfDate.ToString("yyyy-MM-dd")
            }),
            adjustmentRows.ToDictionary(
                row => row.Id,
                row => new TransactionAdjustmentDto { Reason = row.Reason.ToString() }),
            receiptRows.ToDictionary(
                row => row.Id,
                row => new TransactionBankReceiptDto
                {
                    ValueDate = row.ValueDate.ToString("yyyy-MM-dd"),
                    Reference = row.Reference,
                    PayerName = row.PayerName,
                    PayerAccount = row.PayerAccount
                }),
            paymentRows.ToDictionary(
                row => row.Id,
                row => new TransactionPaymentDto
                {
                    ValueDate = row.ValueDate.ToString("yyyy-MM-dd"),
                    Reference = row.Reference,
                    PayeeName = row.PayeeName,
                    PayeeAccount = row.PayeeAccount
                }),
            // Advisory-fee-collection R29: the charge behind a Fee of kind Advisory, on the Transaction and its Reversal.
            feeRows.Values
                .Where(row => row.Kind == FeeKind.Advisory && row.ChargeId is not null)
                .GroupBy(row => row.TransactionId)
                .ToDictionary(
                    group => group.Key,
                    group => new TransactionAdvisoryFeeDto
                    {
                        ChargeId = group.First().ChargeId!.Value,
                        PeriodFrom = group.First().ChargePeriodFrom!.Value.ToString("yyyy-MM-dd"),
                        PeriodTo = group.First().ChargePeriodTo!.Value.ToString("yyyy-MM-dd"),
                        Days = group.First().ChargeDays,
                        ChargeAmount = group.First().ChargeAmount
                    }),
            chargeRows.ToDictionary(
                row => row.TransactionId,
                row => new TransactionFundChargeDto(
                    row.FundId, row.FundName, row.PublicId, row.Kind.ToString(), row.ExpenseName,
                    row.PeriodFrom.ToString("yyyy-MM-dd"), row.PeriodTo.ToString("yyyy-MM-dd"))),
            interestRows.ToDictionary(
                row => row.TransactionId,
                row => new TransactionInterestDto
                {
                    PeriodFrom = row.PeriodFrom.ToString("yyyy-MM-dd"),
                    PeriodTo = row.PeriodTo.ToString("yyyy-MM-dd"),
                    Days = row.Days,
                    AccruedAmount = row.AccruedAmount,
                    GrossAmount = row.GrossAmount
                }),
            corporateActionRows.ToDictionary(
                row => row.detail.TransactionId,
                row => new TransactionCorporateActionDto
                {
                    Id = row.ActionId ?? Guid.Empty,
                    Kind = row.detail.Kind.ToString(),
                    RatioNew = row.detail.RatioNew,
                    RatioHeld = row.detail.RatioHeld,
                    ExDate = row.detail.ExDate.ToString("yyyy-MM-dd"),
                    RecordDate = row.detail.RecordDate?.ToString("yyyy-MM-dd"),
                    PaymentDate = row.detail.PaymentDate?.ToString("yyyy-MM-dd"),
                    QuantityBefore = row.detail.QuantityBefore,
                    QuantityAfter = row.detail.QuantityAfter
                }),
            executionRows.ToDictionary(
                row => row.detail.TransactionId,
                row => new TransactionExecutionDto
                {
                    OrderId = row.OrderId ?? Guid.Empty,
                    FillId = row.detail.FillPublicId,
                    Price = row.detail.Price,
                    TradeDate = row.detail.TradeDate.ToString("yyyy-MM-dd"),
                    SettlementDate = row.detail.SettlementDate.ToString("yyyy-MM-dd"),
                    BrokerReference = row.detail.BrokerReference,
                    SettledAt = row.SettledAt,
                    BrokenAt = row.BrokenAt
                }),
            migrationRows.ToDictionary(
                row => row.Id,
                row => new TransactionMigrationDto(row.AsOfDate.ToString("yyyy-MM-dd"), row.PreviousProvider)),
            inKindRows.ToDictionary(
                row => row.Id,
                row => new TransactionInKindTransferDto(
                    row.Detail.TransferPublicId,
                    (row.Direction ?? MyWealthV2.Domain.Enums.TransferDirection.In).ToString(),
                    row.Detail.CounterpartyName,
                    row.Detail.CounterpartyAccountMasked,
                    row.Detail.ChangesBeneficialOwner,
                    row.Detail.AcquiredOn?.ToString("yyyy-MM-dd"),
                    row.Detail.SettlementDate.ToString("yyyy-MM-dd"),
                    row.Detail.CustodianReference)),
            dividendRows.ToDictionary(
                row => row.detail.TransactionId,
                row => new TransactionDividendDto(
                    row.ActionId,
                    row.Instrument,
                    row.detail.Quantity,
                    row.detail.AmountPerShare,
                    row.detail.Currency.Trim(),
                    row.detail.TaxSource.ToString(),
                    row.detail.ImputationCredit,
                    row.detail.ReinvestedQuantity,
                    row.detail.ReinvestmentPrice,
                    row.detail.ExDate?.ToString("yyyy-MM-dd"),
                    row.detail.RecordDate?.ToString("yyyy-MM-dd"),
                    row.detail.PaymentDate?.ToString("yyyy-MM-dd"))),
            ledgerReplays,
            unitDealings,
            compensations,
            errorPayments,
            taxes,
            taxPayments);
    }
}

internal sealed record TransactionLegs(
    ILookup<int, TransactionCashDto> Cash,
    ILookup<int, TransactionSecurityDto> Security,
    IReadOnlyDictionary<int, TransactionFxDto> Fx,
    IReadOnlyDictionary<int, TransactionAdjustmentDto> Adjustment,
    IReadOnlyDictionary<int, TransactionBankReceiptDto> BankReceipt,
    IReadOnlyDictionary<int, TransactionPaymentDto> Payment,
    IReadOnlyDictionary<int, TransactionAdvisoryFeeDto> AdvisoryFee,
    IReadOnlyDictionary<int, TransactionFundChargeDto> FundCharge,
    IReadOnlyDictionary<int, TransactionInterestDto> Interest,
    IReadOnlyDictionary<int, TransactionCorporateActionDto> CorporateAction,
    IReadOnlyDictionary<int, TransactionExecutionDto> Execution,
    IReadOnlyDictionary<int, TransactionMigrationDto> Migration,
    IReadOnlyDictionary<int, TransactionInKindTransferDto> InKindTransfer,
    IReadOnlyDictionary<int, TransactionDividendDto> Dividend,
    IReadOnlyDictionary<int, TransactionLedgerReplayDto> LedgerReplay,
    IReadOnlyDictionary<int, TransactionUnitDealingDto> UnitDealing,
    IReadOnlyDictionary<int, TransactionPricingErrorCompensationDto> PricingErrorCompensation,
    IReadOnlyDictionary<int, TransactionPricingErrorPaymentDto> PricingErrorPayment,
    IReadOnlyDictionary<int, TransactionFundTaxDto> FundTax,
    IReadOnlyDictionary<int, TransactionFundTaxPaymentDto> FundTaxPayment);
