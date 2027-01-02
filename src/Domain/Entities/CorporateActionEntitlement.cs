using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// What one Custodial account gets from one corporate action (corporate-actions R22, R25): stored <c>Pending</c> when
/// the action takes effect, then <c>Posted</c> once with both quantities and its Transaction, or <c>NotApplied</c>
/// with a reason. It leaves <c>Pending</c> once and only once.
/// </summary>
public class CorporateActionEntitlement
{
    private CorporateActionEntitlement()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int CorporateActionId { get; private set; }

    public int AccountId { get; private set; }

    public EntitlementStatus Status { get; private set; }

    public EntitlementReason? Reason { get; private set; }

    public decimal? QuantityBefore { get; private set; }

    public decimal? QuantityAfter { get; private set; }

    /// <summary>Dividends R13: the holding's quantity when the dividend went ex; <c>null</c> on another kind.</summary>
    public decimal? EntitledQuantity { get; private set; }

    /// <summary>Dividends R14: the source amounts in the quote currency, fixed when the dividend went ex.</summary>
    public decimal? GrossAmount { get; private set; }

    public decimal? ImputationCredit { get; private set; }

    public decimal? ForeignTax { get; private set; }

    /// <summary>Dividends R18: the entitlement is reinvested under the dividend's plan.</summary>
    public bool Reinvests { get; private set; }

    /// <summary>Dividends R19: the part of the entitled quantity that takes part in the plan.</summary>
    public decimal? ParticipatingQuantity { get; private set; }

    /// <summary>Dividends R30: the new shares this account gets.</summary>
    public decimal? ReinvestedQuantity { get; private set; }

    /// <summary>Dividends R36: the net cash of the posting, in the Account's currency.</summary>
    public decimal? NetAmount { get; private set; }

    public string? NetCurrency { get; private set; }

    /// <summary>Managed-funds R28: the line of the fund's bank account that is the receipt of a fund account's dividend, and
    /// its amount; null on an account of a Customer, whose receipt is on the corporate action.</summary>
    public int? ReceiptLineId { get; private set; }

    public decimal? ReceivedAmount { get; private set; }

    /// <summary>An entitlement of a dividend carries its entitled quantity from the moment it is stored.</summary>
    public bool IsDividend => EntitledQuantity is not null;

    public int? TransactionId { get; private set; }

    /// <summary>When it left <c>Pending</c>.</summary>
    public DateTimeOffset? PostedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static CorporateActionEntitlement Create(int tenantId, int corporateActionId, int accountId) =>
        new()
        {
            TenantId = tenantId,
            CorporateActionId = corporateActionId,
            AccountId = accountId,
            Status = EntitlementStatus.Pending
        };

    /// <summary>Dividends R13, R14, R18, R19: the entitlement of a dividend that went ex, with its entitled quantity and
    /// source amounts. A gross of 0 is <c>NotApplied</c> with <c>NothingToPay</c>.</summary>
    public static CorporateActionEntitlement CreateDividend(
        int tenantId,
        int corporateActionId,
        int accountId,
        decimal entitledQuantity,
        CorporateActions.DividendSourceAmounts amounts,
        bool reinvests,
        decimal? participatingQuantity,
        DateTimeOffset at)
    {
        if (entitledQuantity <= 0m)
        {
            throw new DomainException("A dividend entitlement needs an entitled quantity above 0.");
        }

        if (amounts.Gross < 0m || amounts.ImputationCredit < 0m || amounts.ForeignTax < 0m || amounts.ForeignTax > amounts.Gross)
        {
            throw new DomainException("The source amounts of a dividend entitlement are 0 or more, the foreign tax not above the gross.");
        }

        if (reinvests && (participatingQuantity is not { } part || part <= 0m || part > entitledQuantity || amounts.Gross == 0m))
        {
            throw new DomainException("A reinvesting entitlement takes part with a quantity above 0 and not above its entitled quantity.");
        }

        if (!reinvests && participatingQuantity is not null)
        {
            throw new DomainException("Only a reinvesting entitlement has a participating quantity.");
        }

        var entitlement = Create(tenantId, corporateActionId, accountId);
        entitlement.EntitledQuantity = entitledQuantity;
        entitlement.GrossAmount = amounts.Gross;
        entitlement.ImputationCredit = amounts.ImputationCredit;
        entitlement.ForeignTax = amounts.ForeignTax;
        entitlement.Reinvests = reinvests;
        entitlement.ParticipatingQuantity = participatingQuantity;
        if (amounts.Gross == 0m)
        {
            entitlement.MarkNotApplied(EntitlementReason.NothingToPay, at);
        }

        return entitlement;
    }

    /// <summary>R25: posted as <paramref name="transactionId"/>, from <paramref name="quantityBefore"/> to
    /// <paramref name="quantityAfter"/>.</summary>
    public void MarkPosted(decimal quantityBefore, decimal quantityAfter, int transactionId, DateTimeOffset at)
    {
        EnsurePending();
        if (IsDividend)
        {
            throw new DomainException("A dividend entitlement is posted with its net, not with quantities.");
        }

        if (quantityBefore <= 0m || quantityAfter <= 0m || quantityAfter == quantityBefore)
        {
            throw new DomainException("A posted entitlement changes a holding above 0 to another quantity above 0.");
        }

        if (transactionId <= 0)
        {
            throw new DomainException("A posted entitlement needs its Transaction.");
        }

        Status = EntitlementStatus.Posted;
        QuantityBefore = quantityBefore;
        QuantityAfter = quantityAfter;
        TransactionId = transactionId;
        PostedAt = at.ToUniversalTime();
    }

    /// <summary>Dividends R36: the dividend entitlement was posted as <paramref name="transactionId"/>, with its net in
    /// the Account's currency.</summary>
    public void MarkDividendPosted(int transactionId, decimal netAmount, string netCurrency, DateTimeOffset at)
    {
        EnsurePending();
        if (!IsDividend)
        {
            throw new DomainException("Only a dividend entitlement is posted with its net.");
        }

        if (transactionId <= 0 || netAmount < 0m)
        {
            throw new DomainException("A posted dividend entitlement needs its Transaction and a net of 0 or more.");
        }

        Status = EntitlementStatus.Posted;
        TransactionId = transactionId;
        NetAmount = netAmount;
        NetCurrency = Money.Create(0m, netCurrency).Currency;
        PostedAt = at.ToUniversalTime();
    }

    /// <summary>Managed-funds R28: the entitlement of a fund account takes the receipt of the fund's dividend, the statement
    /// line <paramref name="lineId"/> of <paramref name="amount"/>. Once, and only while it waits for its payment.</summary>
    public void TakeReceipt(int lineId, decimal amount)
    {
        EnsurePending();
        if (!IsDividend || ReceiptLineId is not null)
        {
            throw new DomainException("Only a dividend entitlement that waits for its payment can take a receipt, once.");
        }

        if (amount <= 0m)
        {
            throw new DomainException("A dividend receipt is above 0.");
        }

        ReceiptLineId = lineId;
        ReceivedAmount = amount;
    }

    /// <summary>Dividends R30: this entitlement's share of the delivered shares.</summary>
    public void SetReinvestedQuantity(decimal quantity)
    {
        EnsurePending();
        if (!Reinvests || ReinvestedQuantity is not null)
        {
            throw new DomainException("Only a reinvesting entitlement takes its share of the new shares, once.");
        }

        if (quantity <= 0m)
        {
            throw new DomainException("A reinvested quantity is above 0.");
        }

        ReinvestedQuantity = quantity;
    }

    /// <summary>Dividends R68: the dividend was ended, and this entitlement had no receipt. It is never paid.</summary>
    public void End(DateTimeOffset at)
    {
        EnsurePending();
        if (!IsDividend || ReceiptLineId is not null)
        {
            throw new DomainException("Only a dividend entitlement that waits for its payment can be ended.");
        }

        MarkNotApplied(EntitlementReason.Ended, at);
    }

    /// <summary>R25: nothing was posted, for <paramref name="reason"/>.</summary>
    public void MarkNotApplied(EntitlementReason reason, DateTimeOffset at)
    {
        EnsurePending();
        if (!Enum.IsDefined(reason))
        {
            throw new DomainException("Unknown entitlement reason.");
        }

        Status = EntitlementStatus.NotApplied;
        Reason = reason;
        PostedAt = at.ToUniversalTime();
    }

    private void EnsurePending()
    {
        if (Status != EntitlementStatus.Pending)
        {
            throw new DomainException($"This entitlement is {Status} and cannot change.");
        }
    }
}
