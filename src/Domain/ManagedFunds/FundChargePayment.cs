using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The platform's record of one payment of one fund charge from a managed fund to the firm (docs/features/fund-charges.md
/// R23 to R29). It is no Transaction: the fund account gets a <c>Fee</c> when the debit line of the fund bank account
/// arrives, and that is its end, since the firm bank account is not read.
/// </summary>
public class FundChargePayment : BaseAuditableEntity
{
    public const string ReferencePrefix = "FC-";

    private FundChargePayment()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public FundChargeKind Kind { get; private set; }

    public int? FundExpenseId { get; private set; }

    /// <summary>The day of the earliest accrual row it covers.</summary>
    public DateOnly PeriodFrom { get; private set; }

    /// <summary>The last day it pays through.</summary>
    public DateOnly PeriodTo { get; private set; }

    /// <summary>The number of accrual rows it covers.</summary>
    public int Days { get; private set; }

    /// <summary>What those rows accrued, to 8 decimals.</summary>
    public decimal AccruedAmount { get; private set; }

    /// <summary>The average of the bases of those rows, to 4 decimals; a management fee only.</summary>
    public decimal? AverageBase { get; private set; }

    /// <summary>The base currency of the fund.</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>What is paid; above 0. No route changes it.</summary>
    public decimal Amount { get; private set; }

    /// <summary>The bank account that pays; none only with <see cref="FundChargePaymentFailure.NoBankAccount"/>.</summary>
    public int? FundBankAccountId { get; private set; }

    /// <summary>The bank account that is paid; see <see cref="FundBankAccountId"/>.</summary>
    public int? FirmBankAccountId { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public FundChargePaymentStatus Status { get; private set; }

    public FundChargePaymentFailure? Failure { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>The <c>Fee</c> Transaction that is not reversed.</summary>
    public int? FeeTransactionId { get; private set; }

    /// <summary>R25: the person who asked for the payment of an expense.</summary>
    public int? RequestedByUserId { get; private set; }

    /// <summary>R24: the run that stored the payment of a management fee.</summary>
    public int? ValuationRunId { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R23, R24: the management fee of the calendar months that <paramref name="period"/> ends. It awaits the fund's
    /// cash until <see cref="StartPayment"/>.</summary>
    public static FundChargePayment ForManagementFee(ManagedFund fund, FundChargePeriod period, decimal amount, int valuationRunId) =>
        throw new NotImplementedException();

    /// <summary>R23, R25: what <paramref name="expense"/> has accrued and not been paid, asked for by
    /// <paramref name="requestedByUserId"/>.</summary>
    public static FundChargePayment ForExpense(
        ManagedFund fund, FundExpense expense, FundChargePeriod period, decimal amount, int requestedByUserId) =>
        throw new NotImplementedException();

    /// <summary>R26: an outgoing payment is stored with it, between the bank accounts that are active now.</summary>
    public void StartPayment(ClientMoneyAccount fundBank, FirmBankAccount firmBank) => throw new NotImplementedException();

    /// <summary>R26: the fund's account cannot pay it; a person has it paid later.</summary>
    public void WaitForCash(ClientMoneyAccount fundBank, FirmBankAccount firmBank) => throw new NotImplementedException();

    /// <summary>R26: the fund has no account or no active bank account in its base currency, or the firm has none.</summary>
    public void FailNoBankAccount(ClientMoneyAccount? fundBank, FirmBankAccount? firmBank) => throw new NotImplementedException();

    /// <summary>R26: throws <see cref="FundChargePaymentStatusException"/> unless a payment can be stored with it.</summary>
    public void EnsureCanBePaid() => throw new NotImplementedException();

    /// <summary>R28: the debit line arrived, and <paramref name="transactionId"/> is the <c>Fee</c> it posted.</summary>
    public void MarkPaid(DateTimeOffset at, int transactionId) => throw new NotImplementedException();

    /// <summary>R27: the bank refused its outgoing payment.</summary>
    public void RejectPayment() => throw new NotImplementedException();

    /// <summary>R29: the money came back, and its <c>Fee</c> is reversed.</summary>
    public void ReturnPayment() => throw new NotImplementedException();
}
