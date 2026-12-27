using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The platform's record of one payment between the Customers' pool and the pool of one managed fund: the money of the
/// applications, or of the redemptions, that were dealt for one pricing day (docs/features/fund-dealing.md R23 to R29), or of the
/// pricing errors that were applied on it (docs/features/fund-pricing-errors.md R32). It writes no Transaction. The debit line of one bank account pays it and the credit line of the other receives it, in either
/// order.
/// </summary>
public class DealingSettlement : BaseAuditableEntity
{
    public const string ReferencePrefix = "DS-";

    private DealingSettlement()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly PricingDay { get; private set; }

    public DealingDirection Direction { get; private set; }

    /// <summary>The base currency of the fund.</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>The sum of the amounts of its instructions, or of its compensation lines; above 0.</summary>
    public decimal Amount { get; private set; }

    /// <summary>The bank account of the Customers' pool; none only while a side has no active bank account.</summary>
    public int? ClientMoneyAccountId { get; private set; }

    /// <summary>The bank account of the fund's pool; see <see cref="ClientMoneyAccountId"/>.</summary>
    public int? FundBankAccountId { get; private set; }

    /// <summary>R23: what its payment carries and its receipt is found by.</summary>
    public string Reference { get; private set; } = string.Empty;

    public DealingSettlementStatus Status { get; private set; }

    public DealingSettlementFailure? Failure { get; private set; }

    /// <summary>R27: when the debit line of the paying bank account was matched.</summary>
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>R28: when the credit line of the receiving bank account was matched.</summary>
    public DateTimeOffset? ReceivedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R28: paid and received.</summary>
    public bool IsCompleted => Status == DealingSettlementStatus.Completed;

    /// <summary>R24, R25: the bank account the payment is made from.</summary>
    public int? PayingAccountId => Direction == DealingDirection.Applications ? ClientMoneyAccountId : FundBankAccountId;

    /// <summary>R28: the bank account the money arrives in.</summary>
    public int? ReceivingAccountId => Direction == DealingDirection.Applications ? FundBankAccountId : ClientMoneyAccountId;

    /// <summary>R23, R24: the money of the applications of <paramref name="pricingDay"/>, to be paid at once.</summary>
    public static DealingSettlement ForApplications(
        ManagedFund fund, DateOnly pricingDay, decimal amount, ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank) =>
        New(DealingDirection.Applications, DealingSettlementStatus.AwaitingPayment, fund, pricingDay, amount, clientMoney, fundBank);

    /// <summary>R23, R25: the money of the redemptions of <paramref name="pricingDay"/>. It awaits the fund's cash until
    /// <see cref="StartPayment"/>.</summary>
    public static DealingSettlement ForRedemptions(
        ManagedFund fund, DateOnly pricingDay, decimal amount, ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank) =>
        New(DealingDirection.Redemptions, DealingSettlementStatus.AwaitingCash, fund, pricingDay, amount, clientMoney, fundBank);

    /// <summary>Fund-pricing-errors R32: the money that the pricing errors applied on <paramref name="pricingDay"/> owe to former
    /// unit holders. The fund pays it, as it pays <see cref="ForRedemptions"/>.</summary>
    public static DealingSettlement ForCompensation(
        ManagedFund fund, DateOnly pricingDay, decimal amount, ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank) =>
        New(DealingDirection.Compensation, DealingSettlementStatus.AwaitingCash, fund, pricingDay, amount, clientMoney, fundBank);

    /// <summary>R25: a payment is stored with it, from <see cref="DealingSettlementStatus.AwaitingCash"/> or after a failure,
    /// between the bank accounts that are active now.</summary>
    public void StartPayment(ClientMoneyAccount clientMoney, ClientMoneyAccount fundBank)
    {
        ArgumentNullException.ThrowIfNull(clientMoney);
        ArgumentNullException.ThrowIfNull(fundBank);
        EnsureCanBePaid();
        SetBankAccounts(clientMoney, fundBank);
        Status = DealingSettlementStatus.AwaitingPayment;
        Failure = null;
    }

    /// <summary>R25: throws <see cref="DealingSettlementStatusException"/> unless a payment can be stored with it. One whose
    /// money has arrived is not paid a second time.</summary>
    public void EnsureCanBePaid()
    {
        if (Status is not (DealingSettlementStatus.AwaitingCash or DealingSettlementStatus.PaymentFailed) || ReceivedAt is not null)
        {
            throw new DealingSettlementStatusException($"This settlement is {Status} and cannot be paid again.");
        }
    }

    /// <summary>R27: the debit line of its payment was matched.</summary>
    public void MarkPaid(DateTimeOffset at)
    {
        EnsureStatus(DealingSettlementStatus.AwaitingPayment, "be paid");
        PaidAt = at;
        Status = ReceivedAt is null ? DealingSettlementStatus.AwaitingReceipt : DealingSettlementStatus.Completed;
    }

    /// <summary>R28: the credit line with its reference was matched; it may come before the debit line.</summary>
    public void MarkReceived(DateTimeOffset at)
    {
        if (ReceivedAt is not null)
        {
            throw new DealingSettlementStatusException("The money of this settlement was received already.");
        }

        ReceivedAt = at;
        if (PaidAt is not null)
        {
            Status = DealingSettlementStatus.Completed;
        }
    }

    /// <summary>R26: the bank refused its payment.</summary>
    public void RejectPayment()
    {
        EnsureStatus(DealingSettlementStatus.AwaitingPayment, "have its payment refused");
        Fail(DealingSettlementFailure.PaymentRejected);
    }

    /// <summary>R29: its payment came back before it was received.</summary>
    public void ReturnPayment()
    {
        EnsureStatus(DealingSettlementStatus.AwaitingReceipt, "have its payment returned");
        PaidAt = null;
        Fail(DealingSettlementFailure.PaymentReturned);
    }

    private static DealingSettlement New(
        DealingDirection direction, DealingSettlementStatus status, ManagedFund fund, DateOnly pricingDay, decimal amount,
        ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank)
    {
        ArgumentNullException.ThrowIfNull(fund);
        if (amount <= 0m)
        {
            throw new DomainException("A dealing settlement moves more than 0.");
        }

        var publicId = Guid.NewGuid();
        var settlement = new DealingSettlement
        {
            PublicId = publicId,
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            PricingDay = pricingDay,
            Direction = direction,
            Currency = fund.BaseCurrency.Trim(),
            Amount = amount,
            Reference = ReferencePrefix + publicId.ToString("N")[..12].ToUpperInvariant(),
            Status = status
        };
        settlement.SetBankAccounts(clientMoney, fundBank);
        if (clientMoney is null || fundBank is null)
        {
            settlement.Fail(DealingSettlementFailure.NoBankAccount);
        }

        return settlement;
    }

    private void SetBankAccounts(ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank)
    {
        if (!IsOf(clientMoney, null) || !IsOf(fundBank, ManagedFundId))
        {
            throw new DomainException(
                "A dealing settlement is between a client money account and a fund bank account of its fund, in the fund's base currency.");
        }

        ClientMoneyAccountId = clientMoney?.Id;
        FundBankAccountId = fundBank?.Id;
    }

    private bool IsOf(ClientMoneyAccount? bank, int? managedFundId) =>
        bank is null
        || (bank.TenantId == TenantId && bank.ManagedFundId == managedFundId
            && string.Equals(bank.Currency.Trim(), Currency, StringComparison.OrdinalIgnoreCase));

    private void Fail(DealingSettlementFailure failure)
    {
        Status = DealingSettlementStatus.PaymentFailed;
        Failure = failure;
    }

    private void EnsureStatus(DealingSettlementStatus from, string change)
    {
        if (Status != from)
        {
            throw new DealingSettlementStatusException($"This settlement is {Status} and cannot {change}.");
        }
    }
}
