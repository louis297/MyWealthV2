using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Accounts;

public sealed class AccountDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    /// <summary>Null on a fund account (managed-funds R15).</summary>
    public required Guid? CustomerId { get; init; }

    /// <summary>The Customer's name as stored at the read; never stored on the Account (accounts-list-filters R2–R4). Null
    /// on a fund account.</summary>
    public required string? CustomerName { get; init; }

    /// <summary>The managed fund that owns a fund account; null on an Account of a Customer (managed-funds R15).</summary>
    public required Guid? ManagedFundId { get; init; }

    public required string? ManagedFundName { get; init; }

    public required string Name { get; init; }

    public required string Type { get; init; }

    public required string CustodyMode { get; init; }

    public required string Currency { get; init; }

    /// <summary>The deposit reference of a Custodial account; null on an External one (client-money-accounts R14).</summary>
    public required string? DepositReference { get; init; }

    public required decimal CashBalance { get; init; }

    /// <summary>The cash held back for the Account's open withdrawals, live buy orders and waiting applications; 0 on an
    /// External account (withdrawals R35, orders R39, fund-dealing R9).</summary>
    public required decimal ReservedCash { get; init; }

    /// <summary>Cash balance minus reserved cash minus the unpaid advisory fee; may be below 0 (withdrawals R35,
    /// advisory-fee-collection R16).</summary>
    public required decimal AvailableCash { get; init; }

    /// <summary>Fund-dealing R45: the units of each fund that the Account's waiting redemptions hold back; empty when nothing
    /// is reserved.</summary>
    public IReadOnlyList<ReservedUnitsDto> ReservedUnits { get; init; } = [];

    /// <summary>The net cash of the Account's posted sell fills that have not settled; 0 on an External account
    /// (orders R44).</summary>
    public required decimal UnsettledCash { get; init; }

    /// <summary>Available cash minus unsettled cash, never below 0; the cash balance on an External account
    /// (orders R44).</summary>
    public required decimal WithdrawableCash { get; init; }

    public required string Status { get; init; }

    public required bool IsActive { get; init; }

    public required string RowVersion { get; init; }

    /// <summary>The Account's latest account closure, or null when it has none (account-closure R27).</summary>
    public AccountClosureSummaryDto? Closure { get; init; }

    /// <summary>The sum of the account's daily accrual rows not yet posted, 8 decimals; 0 on an External account (interest-run R35).</summary>
    public decimal AccruedInterest { get; init; }

    /// <summary>The last UTC day the account was accrued through, or null (interest-run R35).</summary>
    public DateOnly? InterestAccruedThrough { get; init; }

    /// <summary>Valuation-run R20: the last day a stored valuation exists for; null before the first and on an External
    /// account.</summary>
    public DateOnly? ValuedThrough { get; init; }

    /// <summary>Advisory-fee-accrual R25, advisory-fee-collection R26: the sum of the account's advisory fee accrual rows
    /// that no charge has billed and that may still be billed, 8 decimals; 0 on an External account.</summary>
    public decimal AccruedAdvisoryFee { get; init; }

    /// <summary>Advisory-fee-collection R15, R26: the sum of the unpaid parts of the account's advisory fee charges; 0 on
    /// an External account.</summary>
    public decimal UnpaidAdvisoryFee { get; init; }

    /// <summary>Advisory-fee-accrual R17, R25: the last UTC day the advisory fee was accrued through, or null.</summary>
    public DateOnly? AdvisoryFeeAccruedThrough { get; init; }

    /// <summary>Dividends R17, R52: the standing reinvestment election; <c>false</c> on an External account.</summary>
    public bool ReinvestDividends { get; init; }

    /// <summary>Dividends R52: the number of <c>Pending</c> dividend entitlements of the account.</summary>
    public int PendingDividends { get; init; }

    internal static AccountDto From(
        OwnedAccount owned,
        Tenant tenant,
        decimal cashBalance,
        decimal reservedCash,
        AccountClosureSummaryDto? closure = null,
        decimal accruedInterest = 0m,
        decimal unsettledCash = 0m,
        int pendingDividends = 0,
        decimal accruedAdvisoryFee = 0m,
        decimal unpaidAdvisoryFee = 0m,
        IEnumerable<ReservedUnitsDto>? reservedUnits = null) => new()
    {
        Id = owned.Account.PublicId,
        TenantId = tenant.PublicId,
        CustomerId = owned.Customer?.PublicId,
        CustomerName = owned.Customer?.Name,
        ManagedFundId = owned.Fund?.PublicId,
        ManagedFundName = owned.Fund?.Name,
        Name = owned.Account.Name,
        Type = owned.Account.Type.ToString(),
        CustodyMode = owned.Account.CustodyMode.ToString(),
        Currency = owned.Account.Currency,
        DepositReference = owned.Account.DepositReference?.Value,
        CashBalance = cashBalance,
        ReservedCash = reservedCash,
        ReservedUnits = reservedUnits?.ToList() ?? [],
        AvailableCash = Domain.Custody.AvailableCash.Of(cashBalance, reservedCash, unpaidAdvisoryFee),
        UnsettledCash = unsettledCash,
        WithdrawableCash = owned.Account.CustodyMode == Domain.Enums.CustodyMode.Custodial
            ? Domain.Custody.AvailableCash.Withdrawable(cashBalance, reservedCash, unpaidAdvisoryFee, unsettledCash)
            : cashBalance,
        Status = owned.Account.Status.ToString(),
        IsActive = owned.Account.IsActive,
        RowVersion = Convert.ToBase64String(owned.Account.RowVersion ?? []),
        Closure = closure,
        AccruedInterest = accruedInterest,
        InterestAccruedThrough = owned.Account.InterestAccruedThrough,
        ValuedThrough = owned.Account.ValuedThrough,
        AccruedAdvisoryFee = accruedAdvisoryFee,
        AdvisoryFeeAccruedThrough = owned.Account.AdvisoryFeeAccruedThrough,
        UnpaidAdvisoryFee = unpaidAdvisoryFee,
        ReinvestDividends = owned.Account.ReinvestDividends,
        PendingDividends = pendingDividends
    };
}
