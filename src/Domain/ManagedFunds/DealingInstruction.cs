using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What dealing an instruction moves (docs/features/fund-dealing.md R15, R16): the units and the money, at a
/// price.</summary>
public sealed record UnitDeal(decimal Units, decimal Price, decimal Amount, bool AllUnits);

/// <summary>
/// An application or a redemption of units of a managed fund for one Custodial account of a Customer
/// (docs/features/fund-dealing.md R3 to R18). It waits for the unit price of its pricing day and is dealt at that price by the
/// valuation run. Not an order and not a Transaction: it moves nothing in the ledger until it is dealt. Only a
/// <see cref="DealingInstructionStatus.Waiting"/> instruction changes.
/// </summary>
public class DealingInstruction : BaseAuditableEntity
{
    public const int MemoMaxLength = 200;

    public const string CutOffPassedMessage = "The cut-off of this instruction has passed, so it cannot be cancelled.";

    private DealingInstruction()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public int AccountId { get; private set; }

    public DealingInstructionKind Kind { get; private set; }

    /// <summary>R10: set on a redemption only.</summary>
    public RedemptionForm? Form { get; private set; }

    /// <summary>What was asked for, in the base currency: an application, and a redemption by amount.</summary>
    public decimal? RequestedAmount { get; private set; }

    /// <summary>What was asked for: a redemption by units.</summary>
    public decimal? RequestedUnits { get; private set; }

    /// <summary>R5, R18: the day whose unit price it is dealt at.</summary>
    public DateOnly PricingDay { get; private set; }

    /// <summary>R18: the pricing day it was entered for.</summary>
    public DateOnly FirstPricingDay { get; private set; }

    /// <summary>R5: the cut-off of <see cref="FirstPricingDay"/>.</summary>
    public DateTimeOffset CutOffAt { get; private set; }

    public DealingInstructionStatus Status { get; private set; }

    /// <summary>The units issued or cancelled; set when it is dealt, with the four below.</summary>
    public decimal? Units { get; private set; }

    public decimal? Price { get; private set; }

    /// <summary>The money paid for the units, in the base currency; 0 for units worth nothing (R16).</summary>
    public decimal? Amount { get; private set; }

    public DateTimeOffset? DealtAt { get; private set; }

    public int? TransactionId { get; private set; }

    public long? UnitRegisterLineId { get; private set; }

    /// <summary>R16: a redemption that left the account with no unit.</summary>
    public bool AllUnits { get; private set; }

    /// <summary>R23: the settlement its money is part of; none when its amount is 0.</summary>
    public int? DealingSettlementId { get; private set; }

    public DealingRejectedReason? RejectedReason { get; private set; }

    public int EnteredByUserId { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }

    public int? CancelledByUserId { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>An internal note; a Customer does not read it (R42).</summary>
    public string? Memo { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R6, R9: units of <paramref name="fund"/> for <paramref name="amount"/>.</summary>
    public static DealingInstruction EnterApplication(
        ManagedFund fund, Account account, decimal amount, DealingDay day, string? memo, int byUserId, DateTimeOffset at)
    {
        var instruction = Enter(DealingInstructionKind.Application, fund, account, day, memo, byUserId, at);
        instruction.RequestedAmount = AboveZero(amount);
        return instruction;
    }

    /// <summary>R6, R10: <paramref name="requested"/> is the units of the form <see cref="RedemptionForm.Units"/>, the amount
    /// of the form <see cref="RedemptionForm.Amount"/>, and nothing for <see cref="RedemptionForm.All"/>.</summary>
    public static DealingInstruction EnterRedemption(
        ManagedFund fund, Account account, RedemptionForm form, decimal? requested, DealingDay day, string? memo, int byUserId,
        DateTimeOffset at)
    {
        var instruction = Enter(DealingInstructionKind.Redemption, fund, account, day, memo, byUserId, at);
        instruction.Form = form;
        switch (form)
        {
            case RedemptionForm.Units:
                instruction.RequestedUnits = AboveZero(requested);
                break;
            case RedemptionForm.Amount:
                instruction.RequestedAmount = AboveZero(requested);
                break;
            case RedemptionForm.All when requested is null:
                break;
            default:
                throw new DomainException("A redemption of all the units says neither units nor an amount.");
        }

        return instruction;
    }

    /// <summary>R11: whether a person can still cancel it at <paramref name="now"/>.</summary>
    public bool CanCancel(DateTimeOffset now) => Status == DealingInstructionStatus.Waiting && now < CutOffAt;

    /// <summary>R11: while it waits and before its cut-off.</summary>
    public void Cancel(int byUserId, DateTimeOffset now)
    {
        EnsureWaiting("be cancelled");
        if (!CanCancel(now))
        {
            throw new DealingInstructionStatusException(CutOffPassedMessage);
        }

        Status = DealingInstructionStatus.Cancelled;
        CancelledByUserId = byUserId;
        CancelledAt = now;
    }

    /// <summary>R18: its pricing day has no price, so it waits for that of <paramref name="pricingDay"/>. What was promised
    /// about its cut-off stays.</summary>
    public void MoveTo(DateOnly pricingDay)
    {
        EnsureWaiting("move");
        if (pricingDay <= PricingDay)
        {
            throw new DomainException("An instruction moves to a later pricing day.");
        }

        PricingDay = pricingDay;
    }

    /// <summary>R14 to R16: what dealing it at the published <paramref name="price"/> of its pricing day moves;
    /// <paramref name="settings"/> is the row of that day and <paramref name="held"/> the units its account holds. None when
    /// there is no unit to issue or to cancel (R17). Changes nothing.</summary>
    public UnitDeal? WorkOut(UnitPrice price, UnitPricingSettings settings, decimal held, int moneyDecimals)
    {
        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(settings);
        EnsureWaiting("be dealt");
        if (price.ManagedFundId != ManagedFundId || price.Date != PricingDay
            || price is not { Status: UnitPriceStatus.Published, Price: { } published })
        {
            throw new DomainException("An instruction is dealt at the published unit price of its pricing day, and at no other.");
        }

        return DealAt(published, settings, held, moneyDecimals);
    }

    /// <summary>Fund-pricing-errors R15: what it would have moved at <paramref name="correctPrice"/>, the price its pricing day
    /// should have had, with everything else as it was: <paramref name="settings"/> is the row of that day and
    /// <paramref name="held"/> the units its account held just before the deal. None when it would have been rejected. Changes
    /// nothing.</summary>
    public UnitDeal? WorkOutAgain(decimal correctPrice, UnitPricingSettings settings, decimal held, int moneyDecimals)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Status == DealingInstructionStatus.Dealt
            ? DealAt(correctPrice, settings, held, moneyDecimals)
            : throw new DealingInstructionStatusException($"This instruction is {Status} and was not dealt.");
    }

    /// <summary>R12, R15, R16, R38: it was dealt, by the Transaction and the register line that moved the units.</summary>
    public void MarkDealt(UnitDeal deal, int transactionId, long unitRegisterLineId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(deal);
        EnsureWaiting("be dealt");
        Status = DealingInstructionStatus.Dealt;
        Units = deal.Units;
        Price = deal.Price;
        Amount = deal.Amount;
        AllUnits = deal.AllUnits;
        TransactionId = transactionId;
        UnitRegisterLineId = unitRegisterLineId;
        DealtAt = at;
        AddDomainEvent(new DealingInstructionDealt(TenantId, PublicId, at));
    }

    /// <summary>R17: it cannot be dealt and is not tried again.</summary>
    public void Reject(DealingRejectedReason reason)
    {
        EnsureWaiting("be rejected");
        Status = DealingInstructionStatus.Rejected;
        RejectedReason = reason;
    }

    /// <summary>R23: the settlement of its pricing day moves its money.</summary>
    public void AttachSettlement(int dealingSettlementId)
    {
        if (Status != DealingInstructionStatus.Dealt || Amount is not > 0m || DealingSettlementId is not null)
        {
            throw new DomainException("A dealing settlement is attached once, to a dealt instruction with money.");
        }

        DealingSettlementId = dealingSettlementId;
    }

    /// <summary>R15 to R17: what it moves at <paramref name="price"/>, or none.</summary>
    private UnitDeal? DealAt(decimal price, UnitPricingSettings settings, decimal held, int moneyDecimals)
    {
        if (Kind == DealingInstructionKind.Application)
        {
            var amount = RequestedAmount!.Value;
            var units = DealingRules.UnitsFor(amount, price, settings.UnitDecimals);
            return units > 0m ? new UnitDeal(units, price, amount, false) : null;
        }

        if (held <= 0m)
        {
            return null;
        }

        var redeemed = DealingRules.Redeem(
            Form!.Value, RequestedUnits ?? RequestedAmount, price, held, settings.MinimumHoldingUnits, settings.UnitDecimals, moneyDecimals);
        return new UnitDeal(redeemed.Units, price, redeemed.Money, redeemed.AllUnits);
    }

    private static DealingInstruction Enter(
        DealingInstructionKind kind, ManagedFund fund, Account account, DealingDay day, string? memo, int byUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(account);
        fund.EnsureHasUnit();
        if (account.TenantId != fund.TenantId || account.CustodyMode != CustodyMode.Custodial || account.IsFundAccount
            || !string.Equals(account.Currency.Trim(), fund.BaseCurrency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("An instruction names a Custodial account of a Customer of the fund's tenant, in the fund's base currency.");
        }

        var note = memo?.Trim();
        if (note is { Length: > MemoMaxLength })
        {
            throw new DomainException($"Memo must be 1 to {MemoMaxLength} characters.");
        }

        return new DealingInstruction
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            AccountId = account.Id,
            Kind = kind,
            PricingDay = day.PricingDay,
            FirstPricingDay = day.PricingDay,
            CutOffAt = day.CutOffAt,
            Status = DealingInstructionStatus.Waiting,
            EnteredByUserId = byUserId,
            EnteredAt = at,
            Memo = string.IsNullOrEmpty(note) ? null : note
        };
    }

    private static decimal AboveZero(decimal? requested) =>
        requested is > 0m ? requested.Value : throw new DomainException("An instruction asks for more than 0.");

    private void EnsureWaiting(string change)
    {
        if (Status != DealingInstructionStatus.Waiting)
        {
            throw new DealingInstructionStatusException($"This instruction is {Status} and cannot {change}.");
        }
    }
}
