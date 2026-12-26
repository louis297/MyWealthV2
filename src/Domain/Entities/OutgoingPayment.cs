using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// One payment the platform asks a bank to make from a client money account (docs/features/withdrawals.md R31). The
/// instruction's PublicId is the idempotency key the bank sees on every attempt (ADR 0021 rule 13). It pays a
/// withdrawal, or sends a receipt back to its payer (docs/features/bank-returns.md R5).
/// </summary>
public class OutgoingPayment : BaseAuditableEntity
{
    public const int BankPaymentIdMaxLength = 100;

    private OutgoingPayment()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ClientMoneyAccountId { get; private set; }

    public string Connection { get; private set; } = string.Empty;

    public Guid InstructionPublicId { get; private set; }

    public OutgoingPaymentKind Kind { get; private set; }

    /// <summary>The withdrawal it pays; set only on a <see cref="OutgoingPaymentKind.Withdrawal"/>.</summary>
    public int? WithdrawalId { get; private set; }

    /// <summary>The statement line it sends back; set only on a <see cref="OutgoingPaymentKind.ReceiptReturn"/>.</summary>
    public int? ReturnOfLineId { get; private set; }

    /// <summary>The trade settlement whose net it pays to the broker; set only on a
    /// <see cref="OutgoingPaymentKind.TradeSettlement"/> (trade-settlement R12).</summary>
    public int? TradeSettlementId { get; private set; }

    /// <summary>The dealing settlement whose money it moves; set only on a
    /// <see cref="OutgoingPaymentKind.DealingSettlement"/> (fund-dealing R24, R25).</summary>
    public int? DealingSettlementId { get; private set; }

    /// <summary>The fund charge payment whose money it moves to the firm; set only on a
    /// <see cref="OutgoingPaymentKind.FundCharge"/> (fund-charges R26).</summary>
    public int? FundChargePaymentId { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public OutgoingPaymentStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    public BankFeedFailure? LastFailure { get; private set; }

    public string? BankPaymentId { get; private set; }

    public DateTimeOffset? AcceptedAt { get; private set; }

    public PaymentRejectReason? RejectReason { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R29: the payment of an approved withdrawal, <c>Pending</c>, from the client money account.</summary>
    public static OutgoingPayment ForWithdrawal(Withdrawal withdrawal, ClientMoneyAccount clientMoney)
    {
        if (withdrawal.Id == 0)
        {
            throw new DomainException("The withdrawal must be saved first.");
        }

        if (clientMoney.TenantId != withdrawal.TenantId
            || !string.Equals(clientMoney.Currency.Trim(), withdrawal.Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("The client money account must be the withdrawal's tenant's, in its currency.");
        }

        return new OutgoingPayment
        {
            TenantId = withdrawal.TenantId,
            ClientMoneyAccountId = clientMoney.Id,
            Connection = clientMoney.BankConnection,
            Kind = OutgoingPaymentKind.Withdrawal,
            InstructionPublicId = withdrawal.PublicId,
            WithdrawalId = withdrawal.Id,
            Amount = withdrawal.Amount,
            Currency = withdrawal.Currency,
            Reference = withdrawal.Reference,
            Status = OutgoingPaymentStatus.Pending,
            PublicId = Guid.NewGuid()
        };
    }

    /// <summary>Bank-returns R5: the return of a receipt to its payer, <c>Pending</c>, from the line's client money
    /// account, with its own PublicId as the instruction id, no payee and no reference.</summary>
    public static OutgoingPayment ForReceiptReturn(BankStatementLine line, ClientMoneyAccount clientMoney)
    {
        if (line.Id == 0)
        {
            throw new DomainException("The statement line must be saved first.");
        }

        if (line.Direction != BankLineDirection.Credit)
        {
            throw new DomainException("Only a receipt can be sent back to its payer.");
        }

        if (clientMoney.Id != line.ClientMoneyAccountId || clientMoney.TenantId != line.TenantId)
        {
            throw new DomainException("The client money account must be the line's.");
        }

        var publicId = Guid.NewGuid();
        return new OutgoingPayment
        {
            TenantId = line.TenantId,
            ClientMoneyAccountId = clientMoney.Id,
            Connection = clientMoney.BankConnection,
            Kind = OutgoingPaymentKind.ReceiptReturn,
            InstructionPublicId = publicId,
            ReturnOfLineId = line.Id,
            Amount = line.Amount,
            Currency = line.Currency,
            Reference = null,
            Status = OutgoingPaymentStatus.Pending,
            PublicId = publicId
        };
    }

    /// <summary>Trade-settlement R12: the firm's net of an agreed trade settlement, <c>Pending</c>, from its client
    /// money account, with its own PublicId as the instruction id and the broker settlement id as reference when it is
    /// a valid payment reference. No person approves it.</summary>
    public static OutgoingPayment ForTradeSettlement(TradeSettlement settlement, ClientMoneyAccount clientMoney)
    {
        if (settlement.Id == 0)
        {
            throw new DomainException("The trade settlement must be saved first.");
        }

        if (settlement.Status != TradeSettlementStatus.AwaitingPayment || settlement.NetAmount >= 0m)
        {
            throw new DomainException("Only a trade settlement the firm owes the broker is paid.");
        }

        if (clientMoney.Id != settlement.ClientMoneyAccountId || clientMoney.TenantId != settlement.TenantId)
        {
            throw new DomainException("The client money account must be the settlement's.");
        }

        var publicId = Guid.NewGuid();
        return new OutgoingPayment
        {
            TenantId = settlement.TenantId,
            ClientMoneyAccountId = clientMoney.Id,
            Connection = clientMoney.BankConnection,
            Kind = OutgoingPaymentKind.TradeSettlement,
            InstructionPublicId = publicId,
            TradeSettlementId = settlement.Id,
            Amount = -settlement.NetAmount,
            Currency = settlement.Currency,
            Reference = Withdrawal.IsValidReference(settlement.BrokerSettlementId) ? settlement.BrokerSettlementId.Trim() : null,
            Status = OutgoingPaymentStatus.Pending,
            PublicId = publicId
        };
    }

    /// <summary>Fund-dealing R24, R25: the money of a dealing settlement, <c>Pending</c>, from the bank account that pays it,
    /// with its own PublicId as the instruction id and the settlement's reference. No person approves it.</summary>
    public static OutgoingPayment ForDealingSettlement(DealingSettlement settlement, ClientMoneyAccount payingAccount)
    {
        if (settlement.Id == 0)
        {
            throw new DomainException("The dealing settlement must be saved first.");
        }

        if (settlement.Status != DealingSettlementStatus.AwaitingPayment)
        {
            throw new DomainException("Only a dealing settlement that awaits its payment is paid.");
        }

        if (payingAccount.Id != settlement.PayingAccountId || payingAccount.TenantId != settlement.TenantId)
        {
            throw new DomainException("The bank account must be the one that pays the settlement.");
        }

        var publicId = Guid.NewGuid();
        return new OutgoingPayment
        {
            TenantId = settlement.TenantId,
            ClientMoneyAccountId = payingAccount.Id,
            Connection = payingAccount.BankConnection,
            Kind = OutgoingPaymentKind.DealingSettlement,
            InstructionPublicId = publicId,
            DealingSettlementId = settlement.Id,
            Amount = settlement.Amount,
            Currency = settlement.Currency,
            Reference = settlement.Reference,
            Status = OutgoingPaymentStatus.Pending,
            PublicId = publicId
        };
    }

    /// <summary>Fund-charges R26: the money of a fund charge payment, <c>Pending</c>, from the fund bank account that pays it, with
    /// its own PublicId as the instruction id and the payment's reference. The payee is the firm bank account.</summary>
    public static OutgoingPayment ForFundCharge(FundChargePayment payment, ClientMoneyAccount payingAccount)
    {
        if (payment.Id == 0)
        {
            throw new DomainException("The fund charge payment must be saved first.");
        }

        if (payment.Status != FundChargePaymentStatus.AwaitingPayment)
        {
            throw new DomainException("Only a fund charge payment that awaits its payment is paid.");
        }

        if (payingAccount.Id != payment.FundBankAccountId || payingAccount.TenantId != payment.TenantId)
        {
            throw new DomainException("The bank account must be the one that pays the fund charge.");
        }

        var publicId = Guid.NewGuid();
        return new OutgoingPayment
        {
            TenantId = payment.TenantId,
            ClientMoneyAccountId = payingAccount.Id,
            Connection = payingAccount.BankConnection,
            Kind = OutgoingPaymentKind.FundCharge,
            InstructionPublicId = publicId,
            FundChargePaymentId = payment.Id,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Reference = payment.Reference,
            Status = OutgoingPaymentStatus.Pending,
            PublicId = publicId
        };
    }

    /// <summary>R32: an attempt is recorded and committed before the call.</summary>
    public void RecordAttempt(DateTimeOffset at)
    {
        EnsureStatus(OutgoingPaymentStatus.Pending);
        Attempts++;
        LastAttemptAt = at;
    }

    /// <summary>R33: the bank accepted it and gave its payment id.</summary>
    public void Accept(string bankPaymentId, DateTimeOffset at)
    {
        EnsureStatus(OutgoingPaymentStatus.Pending);
        if (string.IsNullOrWhiteSpace(bankPaymentId) || bankPaymentId.Length > BankPaymentIdMaxLength)
        {
            throw new DomainException($"Bank payment id must be 1 to {BankPaymentIdMaxLength} characters.");
        }

        Status = OutgoingPaymentStatus.Accepted;
        BankPaymentId = bankPaymentId;
        AcceptedAt = at;
        LastFailure = null;
    }

    /// <summary>R33: the bank refused it.</summary>
    public void Reject(PaymentRejectReason reason)
    {
        EnsureStatus(OutgoingPaymentStatus.Pending);
        Status = OutgoingPaymentStatus.Rejected;
        RejectReason = reason;
        LastFailure = null;
    }

    /// <summary>R33: the call failed; the payment stays <c>Pending</c> and is sent again with the same id.</summary>
    public void RecordFailure(BankFeedFailure failure)
    {
        EnsureStatus(OutgoingPaymentStatus.Pending);
        if (failure == BankFeedFailure.InvalidLine)
        {
            throw new DomainException("A payment call fails as Unreachable, Timeout, Unauthorized, Unavailable, UnknownAccount or BadResponse.");
        }

        LastFailure = failure;
    }

    /// <summary>R30: only before the first attempt, since after it the bank may have the payment.</summary>
    public void Cancel()
    {
        EnsureStatus(OutgoingPaymentStatus.Pending);
        if (Attempts > 0)
        {
            throw new OutgoingPaymentAttemptedException();
        }

        Status = OutgoingPaymentStatus.Cancelled;
    }

    /// <summary>R40: the statement showed it, also when the accepted answer was lost.</summary>
    public void MarkPaid()
    {
        EnsureStatus(OutgoingPaymentStatus.Pending, OutgoingPaymentStatus.Accepted);
        Status = OutgoingPaymentStatus.Paid;
    }

    /// <summary>R42: the payee's bank sent it back.</summary>
    public void MarkReturned()
    {
        EnsureStatus(OutgoingPaymentStatus.Paid);
        Status = OutgoingPaymentStatus.Returned;
    }

    private void EnsureStatus(params OutgoingPaymentStatus[] from)
    {
        if (!from.Contains(Status))
        {
            throw new DomainException($"The outgoing payment is {Status}.");
        }
    }
}
