using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The platform's record of one payment between the Customers' pool and the pool of one managed fund: the money of the
/// applications, or of the redemptions, that were dealt for one pricing day (docs/features/fund-dealing.md R23 to R29). It
/// writes no Transaction. The debit line of one bank account pays it and the credit line of the other receives it, in either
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

    /// <summary>The sum of the amounts of its instructions; above 0.</summary>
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
    public int? PayingAccountId => null;

    /// <summary>R28: the bank account the money arrives in.</summary>
    public int? ReceivingAccountId => null;

    /// <summary>R23, R24: the money of the applications of <paramref name="pricingDay"/>, to be paid at once.</summary>
    public static DealingSettlement ForApplications(
        ManagedFund fund, DateOnly pricingDay, decimal amount, ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank) =>
        throw new NotImplementedException();

    /// <summary>R23, R25: the money of the redemptions of <paramref name="pricingDay"/>. It awaits the fund's cash until
    /// <see cref="StartPayment"/>.</summary>
    public static DealingSettlement ForRedemptions(
        ManagedFund fund, DateOnly pricingDay, decimal amount, ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank) =>
        throw new NotImplementedException();

    /// <summary>R25: a payment is stored with it, from <see cref="DealingSettlementStatus.AwaitingCash"/> or after a failure,
    /// between the bank accounts that are active now.</summary>
    public void StartPayment(ClientMoneyAccount clientMoney, ClientMoneyAccount fundBank) => throw new NotImplementedException();

    /// <summary>R27: the debit line of its payment was matched.</summary>
    public void MarkPaid(DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R28: the credit line with its reference was matched; it may come before the debit line.</summary>
    public void MarkReceived(DateTimeOffset at) => throw new NotImplementedException();

    /// <summary>R26: the bank refused its payment.</summary>
    public void RejectPayment() => throw new NotImplementedException();

    /// <summary>R29: its payment came back before it was received.</summary>
    public void ReturnPayment() => throw new NotImplementedException();
}
