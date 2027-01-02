namespace MyWealthV2.Application.StatementLines;

/// <summary>A bank statement line as a TenantAdmin reads it (docs/features/deposit-matching.md §8.1).</summary>
public sealed class StatementLineDto
{
    public required Guid Id { get; init; }

    /// <summary>The client money account the line is on; null on a line of a fund bank account (managed-funds R33).</summary>
    public required Guid? ClientMoneyAccountId { get; init; }

    /// <summary>The fund bank account the line is on; null on a line of a client money account.</summary>
    public required Guid? FundBankAccountId { get; init; }

    /// <summary>The fund of the line's bank account, which owns the Account of its match too (managed-funds R15, R20).</summary>
    public required Guid? ManagedFundId { get; init; }

    public required string? ManagedFundName { get; init; }

    public required string Currency { get; init; }

    public required string Direction { get; init; }

    /// <summary><c>Transfer</c> or <c>Interest</c> (interest-run R39).</summary>
    public string Kind { get; init; } = "Transfer";

    public required decimal Amount { get; init; }

    public required string ValueDate { get; init; }

    public string? PayerName { get; init; }

    public string? PayerAccount { get; init; }

    public string? Reference { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public required string Status { get; init; }

    public string? UnmatchedReason { get; init; }

    public StatementLineMatchDto? Match { get; init; }

    public StatementLineLastActionDto? LastAction { get; init; }

    /// <summary>The PublicId of the line this line returns, else null (withdrawals R44).</summary>
    public Guid? RelatedLineId { get; init; }

    /// <summary>The withdrawal of a payout line and of a returned payout line, else null (withdrawals R44).</summary>
    public Guid? WithdrawalId { get; init; }

    public string? ReturnReason { get; init; }

    /// <summary>Trade-settlement R21: the trade settlement whose cash this line is, else null.</summary>
    public Guid? TradeSettlementId { get; init; }

    /// <summary>The dealing settlement whose money the line carries, or null (fund-dealing R45).</summary>
    public Guid? DealingSettlementId { get; init; }

    /// <summary>The managed fund of <see cref="DealingSettlementId"/>, or null (fund-dealing R45). A line on the bank account of the
    /// Customers names no fund of its own, and a dealing settlement is read under its fund.</summary>
    public Guid? DealingSettlementFundId { get; init; }

    /// <summary>The fund charge payment that the line paid or brought back, or null (fund-charges R40).</summary>
    public Guid? FundChargePaymentId { get; init; }

    /// <summary>The pricing error for which the line is the firm's payment, or null (fund-pricing-errors R44).</summary>
    public Guid? PricingErrorId { get; init; }

    /// <summary>The fund tax quarters that the line settled some of, the earliest first; empty on every other line (fund-tax R42).</summary>
    public IReadOnlyList<Guid> FundTaxQuarterIds { get; init; } = [];

    /// <summary>Migration-batches R30: the batch the line funds, else null.</summary>
    public Guid? MigrationBatchId { get; init; }

    /// <summary>Dividends R53: the dividend the line is the receipt of, else null.</summary>
    public Guid? CorporateActionId { get; init; }

    /// <summary>The newest return payment of a receipt marked for return, else null (bank-returns R11).</summary>
    public StatementLineReturnPaymentDto? ReturnPayment { get; init; }

    public required string RowVersion { get; init; }
}

/// <summary>A match. The account, customer and transaction are null on a match with no Transaction: the debit of a
/// receipt return, or the recall of a receipt never credited (bank-returns R10, R11).</summary>
public sealed class StatementLineMatchDto
{
    public Guid? AccountId { get; init; }

    /// <summary>Also null on a match to a fund account, which has no Customer (managed-funds R15).</summary>
    public Guid? CustomerId { get; init; }

    public Guid? TransactionId { get; init; }

    public required string Method { get; init; }

    public required DateTimeOffset At { get; init; }
}

public sealed class StatementLineLastActionDto
{
    public required string Action { get; init; }

    public string? Note { get; init; }

    /// <summary>The person, or null when the platform acted (interest-run R40).</summary>
    public StatementLinePersonDto? By { get; init; }

    public required DateTimeOffset At { get; init; }
}

public sealed record StatementLinePersonDto(Guid Id, string Name);

/// <summary>The return payment of a receipt (bank-returns R11).</summary>
public sealed class StatementLineReturnPaymentDto
{
    public required string Status { get; init; }

    public required int Attempts { get; init; }

    public string? LastFailure { get; init; }
}
