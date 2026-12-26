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
    public static FundChargePayment ForManagementFee(ManagedFund fund, FundChargePeriod period, decimal amount, int valuationRunId)
    {
        var payment = New(fund, FundChargeKind.ManagementFee, period, amount);
        payment.AverageBase = FundChargeRules.AverageBase(
            period.BaseTotal ?? throw new DomainException("The payment of a management fee has the bases of its days."), period.Days);
        payment.ValuationRunId = valuationRunId;
        return payment;
    }

    /// <summary>R23, R25: what <paramref name="expense"/> has accrued and not been paid, asked for by
    /// <paramref name="requestedByUserId"/>.</summary>
    public static FundChargePayment ForExpense(
        ManagedFund fund, FundExpense expense, FundChargePeriod period, decimal amount, int requestedByUserId)
    {
        ArgumentNullException.ThrowIfNull(expense);
        var payment = New(fund, FundChargeKind.Expense, period, amount);
        if (expense.TenantId != fund.TenantId || expense.ManagedFundId != fund.Id)
        {
            throw new DomainException("A fund pays its own expenses only.");
        }

        payment.FundExpenseId = expense.Id;
        payment.RequestedByUserId = requestedByUserId;
        return payment;
    }

    /// <summary>R26: an outgoing payment is stored with it, between the bank accounts that are active now.</summary>
    public void StartPayment(ClientMoneyAccount fundBank, FirmBankAccount firmBank)
    {
        ArgumentNullException.ThrowIfNull(fundBank);
        ArgumentNullException.ThrowIfNull(firmBank);
        EnsureCanBePaid();
        SetBankAccounts(fundBank, firmBank);
        Status = FundChargePaymentStatus.AwaitingPayment;
        Failure = null;
    }

    /// <summary>R26: the fund's account cannot pay it; a person has it paid later.</summary>
    public void WaitForCash(ClientMoneyAccount fundBank, FirmBankAccount firmBank)
    {
        ArgumentNullException.ThrowIfNull(fundBank);
        ArgumentNullException.ThrowIfNull(firmBank);
        EnsureCanBePaid();
        SetBankAccounts(fundBank, firmBank);
        Status = FundChargePaymentStatus.AwaitingCash;
        Failure = null;
    }

    /// <summary>R26: the fund has no account or no active bank account in its base currency, or the firm has none.</summary>
    public void FailNoBankAccount(ClientMoneyAccount? fundBank, FirmBankAccount? firmBank)
    {
        EnsureCanBePaid();
        SetBankAccounts(fundBank, firmBank);
        Fail(FundChargePaymentFailure.NoBankAccount);
    }

    /// <summary>R26: throws <see cref="FundChargePaymentStatusException"/> unless a payment can be stored with it.</summary>
    public void EnsureCanBePaid()
    {
        if (Status is not (FundChargePaymentStatus.AwaitingCash or FundChargePaymentStatus.PaymentFailed))
        {
            throw new FundChargePaymentStatusException($"This payment is {Status} and cannot be paid again.");
        }
    }

    /// <summary>R28: the debit line arrived, and <paramref name="transactionId"/> is the <c>Fee</c> it posted.</summary>
    public void MarkPaid(DateTimeOffset at, int transactionId)
    {
        EnsureStatus(FundChargePaymentStatus.AwaitingPayment, "be paid");
        Status = FundChargePaymentStatus.Paid;
        PaidAt = at;
        FeeTransactionId = transactionId;
    }

    /// <summary>R27: the bank refused its outgoing payment.</summary>
    public void RejectPayment()
    {
        EnsureStatus(FundChargePaymentStatus.AwaitingPayment, "be refused by the bank");
        Fail(FundChargePaymentFailure.PaymentRejected);
    }

    /// <summary>R29: the money came back, and its <c>Fee</c> is reversed.</summary>
    public void ReturnPayment()
    {
        EnsureStatus(FundChargePaymentStatus.Paid, "come back");
        PaidAt = null;
        FeeTransactionId = null;
        Fail(FundChargePaymentFailure.PaymentReturned);
    }

    private static FundChargePayment New(ManagedFund fund, FundChargeKind kind, FundChargePeriod period, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(period);
        if (amount <= 0m)
        {
            throw new DomainException("A fund charge payment pays more than 0.");
        }

        var publicId = Guid.NewGuid();
        return new FundChargePayment
        {
            PublicId = publicId,
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            Kind = kind,
            PeriodFrom = period.From,
            PeriodTo = period.To,
            Days = period.Days,
            AccruedAmount = period.Accrued,
            Currency = fund.BaseCurrency.Trim(),
            Amount = amount,
            Reference = ReferencePrefix + publicId.ToString("N")[..12].ToUpperInvariant(),
            Status = FundChargePaymentStatus.AwaitingCash
        };
    }

    private void SetBankAccounts(ClientMoneyAccount? fundBank, FirmBankAccount? firmBank)
    {
        if ((fundBank is not null && (fundBank.TenantId != TenantId || fundBank.ManagedFundId != ManagedFundId || !IsMine(fundBank.Currency)))
            || (firmBank is not null && (firmBank.TenantId != TenantId || !IsMine(firmBank.Currency))))
        {
            throw new DomainException(
                "A fund charge is paid from a bank account of its fund to a bank account of its firm, in the fund's base currency.");
        }

        FundBankAccountId = fundBank?.Id;
        FirmBankAccountId = firmBank?.Id;
    }

    private bool IsMine(string currency) => string.Equals(currency.Trim(), Currency, StringComparison.OrdinalIgnoreCase);

    private void Fail(FundChargePaymentFailure failure)
    {
        Status = FundChargePaymentStatus.PaymentFailed;
        Failure = failure;
    }

    private void EnsureStatus(FundChargePaymentStatus from, string change)
    {
        if (Status != from)
        {
            throw new FundChargePaymentStatusException($"This payment is {Status} and cannot {change}.");
        }
    }
}
