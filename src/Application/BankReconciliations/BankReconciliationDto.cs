using System.Text.Json.Serialization;
using MyWealthV2.Application.ClientMoneyAccounts;

namespace MyWealthV2.Application.BankReconciliations;

/// <summary>The client money account, or the fund bank account, of a run or an overview entry (bank-reconciliation R19;
/// managed-funds R33).</summary>
public sealed record BankReconciliationAccountDto(
    Guid Id,
    string Currency,
    string BankName,
    string AccountName,
    string AccountNumber,
    bool IsActive);

public sealed record BankReconciliationPersonDto(Guid Id, string Name);

public sealed record BankReconciliationTotalDto(int Count, decimal Amount);

public sealed record BankReconciliationTotalsDto(
    BankReconciliationTotalDto Breaks,
    BankReconciliationTotalDto Timing,
    BankReconciliationTotalDto Known);

public sealed record BankReconciliationPaymentsDto(int Count, decimal Amount);

/// <summary>A run without its items, feed and payments in flight (R20): a list item and the overview's latest.</summary>
public class BankReconciliationListItemDto
{
    public required Guid Id { get; init; }

    /// <summary>Null on a run of a fund bank account (managed-funds R33).</summary>
    public required BankReconciliationAccountDto? ClientMoneyAccount { get; init; }

    /// <summary>Null on a run of a client money account.</summary>
    public required BankReconciliationAccountDto? FundBankAccount { get; init; }

    /// <summary>The fund of the run; null in the Customers' pool.</summary>
    public required Guid? ManagedFundId { get; init; }

    public required string? ManagedFundName { get; init; }

    /// <summary>The bank account the run is of, of either kind.</summary>
    [JsonIgnore]
    public BankReconciliationAccountDto BankAccount => ClientMoneyAccount ?? FundBankAccount!;

    public required string Trigger { get; init; }

    public required DateTimeOffset RanAt { get; init; }

    public required BankReconciliationPersonDto? RanBy { get; init; }

    public required string Status { get; init; }

    public required decimal? BankBalance { get; init; }

    public required DateTimeOffset? BalanceAt { get; init; }

    public required decimal? OpeningBalance { get; init; }

    public required decimal? StatementLinesTotal { get; init; }

    public required decimal CustodialCash { get; init; }

    public required decimal? Difference { get; init; }

    public required BankReconciliationTotalsDto Totals { get; init; }

    public required decimal ReservedCash { get; init; }
}

/// <summary>A run with its items (R21, §8.1).</summary>
public sealed class BankReconciliationDto : BankReconciliationListItemDto
{
    public required BankReconciliationPaymentsDto PaymentsInFlight { get; init; }

    /// <summary>Trade-settlement R25: the open trade settlements of the account, recorded without an item.</summary>
    public required BankReconciliationPaymentsDto OpenSettlements { get; init; }

    /// <summary>Fund-dealing R35: the dealing settlements of the account that are not completed, recorded without an item.</summary>
    public required BankReconciliationPaymentsDto OpenDealingSettlements { get; init; }

    public required ClientMoneyAccountFeedDto Feed { get; init; }

    public required IReadOnlyList<BankReconciliationItemDto> Items { get; init; }
}

/// <summary>A line as it was at the run (R21).</summary>
public sealed record BankReconciliationLineDto(
    Guid Id,
    string Direction,
    string ValueDate,
    string Status,
    string? UnmatchedReason,
    string? Note);

/// <summary>An item; the last two name the other bank account of the same pool, in the field of its kind (managed-funds R32,
/// R33).</summary>
public sealed record BankReconciliationItemDto(
    string Kind,
    string Class,
    decimal Amount,
    int Count,
    BankReconciliationLineDto? StatementLine,
    Guid? ClientMoneyAccountId,
    Guid? FundBankAccountId);

/// <summary>One entry of the overview (R19), of a client money account or of a fund bank account (managed-funds R33).</summary>
public sealed record BankReconciliationOverviewDto(
    BankReconciliationAccountDto? ClientMoneyAccount,
    BankReconciliationAccountDto? FundBankAccount,
    Guid? ManagedFundId,
    string? ManagedFundName,
    ClientMoneyAccountFeedDto? BankFeed,
    BankReconciliationListItemDto? Latest);
