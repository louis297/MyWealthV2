using MyWealthV2.Domain.CorporateActions;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// A corporate action of one Instrument of one Tenant (docs/features/corporate-actions.md §4.2, §5): a split, a
/// consolidation or a bonus issue with a ratio and its dates, or a dividend with its terms per share and no ratio
/// (docs/features/dividends.md §4.2). Origin <c>Manual</c> (entered by a TenantAdmin) or
/// <c>Feed</c> (created from an announcement). <c>Announced</c> → <c>Effective</c> → <c>Applied</c>, or
/// <c>Announced</c> → <c>Cancelled</c>; a dividend that two people end before anything is booked from it goes <c>Effective</c> →
/// <c>Cancelled</c> (dividends R69). No status goes back (R6). The Instrument and the kind never change (R12, R18).
/// </summary>
public class CorporateAction : BaseAuditableEntity
{
    public const int MemoMaxLength = 200;
    public const int NoteMaxLength = 200;
    public const int ConnectionMaxLength = 50;
    public const int PartyActionIdMaxLength = 100;

    private CorporateAction()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int InstrumentId { get; private set; }

    public CorporateActionKind Kind { get; private set; }

    /// <summary>The ratio; <c>null</c> on a dividend (dividends R2).</summary>
    public int? RatioNew { get; private set; }

    public int? RatioHeld { get; private set; }

    /// <summary>Dividends R3: the terms of a dividend, each <c>null</c> on another kind.</summary>
    public decimal? AmountPerShare { get; private set; }

    public DividendTaxSource? TaxSource { get; private set; }

    public decimal? ImputationCreditPerShare { get; private set; }

    public decimal? ForeignTaxRatePercent { get; private set; }

    public decimal? ReinvestmentPrice { get; private set; }

    /// <summary>Dividends R24, R26: the statement line that paid the dividend into the client money account, and its
    /// amount; at most one, never undone.</summary>
    public int? ReceiptLineId { get; private set; }

    public decimal? ReceivedAmount { get; private set; }

    /// <summary>Dividends R29: when the dividend became paid; from then its entitlements are posted.</summary>
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>Dividends R20: the election of a dividend: <c>None</c>, or the quantity of the firm's shares that take
    /// part and the safekeeping account they are held in; <c>null</c> on another kind.</summary>
    public ReinvestmentElectionStatus? ElectionStatus { get; private set; }

    public decimal? ElectionQuantity { get; private set; }

    public int? SafekeepingAccountId { get; private set; }

    /// <summary>Dividends R22: the attempts to send the election, the last one, and the custodian's reason when it
    /// rejected it.</summary>
    public int ElectionAttempts { get; private set; }

    public DateTimeOffset? ElectionLastAttemptAt { get; private set; }

    public ElectionRejectReason? ElectionReason { get; private set; }

    /// <summary>Dividends R28, R30: the new shares the custodian delivered under an accepted election.</summary>
    public decimal? SharesReceived { get; private set; }

    /// <summary>Dividends R28: the custody movement that delivered the new shares.</summary>
    public int? SharesMovementId { get; private set; }

    /// <summary>Dividends R31: when a person released an accepted election whose shares did not arrive.</summary>
    public DateTimeOffset? ReleasedAt { get; private set; }

    public int? ReleasedByUserId { get; private set; }

    public string? ReleaseNote { get; private set; }

    /// <summary>Dividends R28: the custodian delivered the new shares.</summary>
    public void TakeShares(int movementId, decimal quantity)
    {
        EnsureElection(ReinvestmentElectionStatus.Accepted);
        if (SharesReceived is not null)
        {
            throw new DomainException("This dividend already has its shares.");
        }

        if (quantity <= 0m)
        {
            throw new DomainException("The shares of a reinvestment are above 0.");
        }

        SharesMovementId = movementId;
        SharesReceived = quantity;
    }

    /// <summary>Dividends R31: a person releases an accepted election whose shares did not arrive.</summary>
    public void ReleaseElection(int byUserId, string note, DateTimeOffset at)
    {
        EnsureDividend();
        if (Status != CorporateActionStatus.Effective || ReceiptLineId is null
            || ElectionStatus != ReinvestmentElectionStatus.Accepted || SharesReceived is not null)
        {
            throw new DomainException(DoesNotWaitForSharesMessage);
        }

        var trimmed = note?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NoteMaxLength)
        {
            throw new DomainException($"A note is 1 to {NoteMaxLength} characters.");
        }

        ElectionStatus = ReinvestmentElectionStatus.Lapsed;
        ReleasedByUserId = byUserId;
        ReleasedAt = at.ToUniversalTime();
        ReleaseNote = trimmed;
    }

    /// <summary>Dividends R31: the message when pay in cash is refused.</summary>
    public const string DoesNotWaitForSharesMessage = "This dividend does not wait for shares.";

    /// <summary>Dividends R31: the dividend waits only for the shares of an accepted election.</summary>
    public bool WaitsForShares =>
        Kind == CorporateActionKind.Dividend && Status == CorporateActionStatus.Effective && ReceiptLineId is not null
        && ElectionStatus == ReinvestmentElectionStatus.Accepted && SharesReceived is null;

    public DateOnly ExDate { get; private set; }

    public DateOnly? RecordDate { get; private set; }

    public DateOnly? PaymentDate { get; private set; }

    public CorporateActionOrigin Origin { get; private set; }

    public string? Connection { get; private set; }

    public string? PartyActionId { get; private set; }

    /// <summary>The feed version that last changed it; <c>null</c> for a <c>Manual</c> action.</summary>
    public int? FeedVersion { get; private set; }

    public CorporateActionStatus Status { get; private set; }

    public string? Memo { get; private set; }

    public DateTimeOffset? EffectiveAt { get; private set; }

    /// <summary>The person who applied it now (R20); <c>null</c> for the platform.</summary>
    public int? EffectiveByUserId { get; private set; }

    public DateTimeOffset? AppliedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>The person who cancelled it; <c>null</c> for a feed cancellation.</summary>
    public int? CancelledByUserId { get; private set; }

    public string? CancelNote { get; private set; }

    /// <summary>Dividends R67: why a person proposed to end the dividend, who and when; each <c>null</c> without a proposal.</summary>
    public string? EndReason { get; private set; }

    public int? EndProposedByUserId { get; private set; }

    public DateTimeOffset? EndProposedAt { get; private set; }

    /// <summary>Dividends R68: the second person, who ended it, and when.</summary>
    public int? EndedByUserId { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The ratio of a split, a consolidation or a bonus issue. A dividend has none (dividends R2).</summary>
    public CorporateActionRatio Ratio => Kind == CorporateActionKind.Dividend || RatioNew is null || RatioHeld is null
        ? throw new DomainException("A dividend has no ratio.")
        : new(RatioNew.Value, RatioHeld.Value);

    /// <summary>The terms of a dividend; <c>null</c> on another kind.</summary>
    public DividendTerms? Terms => Kind == CorporateActionKind.Dividend
        ? new DividendTerms(AmountPerShare!.Value, TaxSource!.Value, ImputationCreditPerShare!.Value,
            ForeignTaxRatePercent!.Value, ReinvestmentPrice)
        : null;

    /// <summary>Dividends R11: a <c>Manual</c> dividend, <c>Announced</c>. A plan comes only from the feed (R7).</summary>
    public static CorporateAction EnterDividend(
        int tenantId,
        int instrumentId,
        DividendTerms terms,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate,
        string? memo)
    {
        EnsureNoPlan(terms);
        var action = New(tenantId, instrumentId, CorporateActionKind.Dividend, CorporateActionOrigin.Manual);
        action.SetDividendTerms(terms, exDate, recordDate, paymentDate);
        action.Memo = TrimMemo(memo);
        return action;
    }

    /// <summary>Dividends R9: a <c>Feed</c> dividend from version <paramref name="version"/> of the party's action
    /// <paramref name="partyActionId"/> on <paramref name="connection"/>, <c>Announced</c>.</summary>
    public static CorporateAction AnnounceDividend(
        int tenantId,
        int instrumentId,
        string connection,
        string partyActionId,
        int version,
        DividendTerms terms,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate)
    {
        var action = NewFeed(tenantId, instrumentId, connection, partyActionId, version, CorporateActionKind.Dividend);
        action.SetDividendTerms(terms, exDate, recordDate, paymentDate);
        return action;
    }

    /// <summary>Dividends R11: a person changes a <c>Manual</c> dividend that is still <c>Announced</c>. The kind and
    /// the Instrument stay.</summary>
    public void ChangeDividend(DividendTerms terms, DateOnly exDate, DateOnly? recordDate, DateOnly? paymentDate, string? memo)
    {
        EnsureManual();
        EnsureAnnounced();
        EnsureDividend();
        EnsureNoPlan(terms);
        var trimmed = TrimMemo(memo);
        SetDividendTerms(terms, exDate, recordDate, paymentDate);
        Memo = trimmed;
    }

    /// <summary>Dividends R9: a later version of the party's action replaces the terms and the dates of a <c>Feed</c>
    /// dividend that is still <c>Announced</c>. A version not above <see cref="FeedVersion"/> changes nothing and
    /// returns <c>false</c>.</summary>
    public bool AmendDividend(int version, DividendTerms terms, DateOnly exDate, DateOnly? recordDate, DateOnly? paymentDate)
    {
        EnsureFeed();
        EnsureAnnounced();
        EnsureDividend();
        if (version <= FeedVersion)
        {
            return false;
        }

        SetDividendTerms(terms, exDate, recordDate, paymentDate);
        FeedVersion = version;
        return true;
    }

    /// <summary>Dividends R20: when the dividend goes ex, its election is <c>Pending</c> for the
    /// <paramref name="quantity"/> of the firm's shares that take part, held in <paramref name="safekeepingAccountId"/>;
    /// or <c>None</c> when nothing reinvests.</summary>
    public void SetElection(decimal? quantity, int? safekeepingAccountId)
    {
        EnsureDividend();
        if (Status != CorporateActionStatus.Effective && Status != CorporateActionStatus.Applied)
        {
            throw new DomainException("The election of a dividend is set when it goes ex.");
        }

        if (quantity is > 0m && safekeepingAccountId is not null)
        {
            if (ReinvestmentPrice is null)
            {
                throw new DomainException("Only a dividend with a reinvestment plan has an election.");
            }

            ElectionStatus = ReinvestmentElectionStatus.Pending;
            ElectionQuantity = quantity;
            SafekeepingAccountId = safekeepingAccountId;
            return;
        }

        ElectionStatus = ReinvestmentElectionStatus.None;
        ElectionQuantity = null;
        SafekeepingAccountId = null;
    }

    /// <summary>Dividends R22: an attempt to send the election is recorded and committed before the call.</summary>
    public void RecordElectionAttempt(DateTimeOffset at)
    {
        EnsureElection(ReinvestmentElectionStatus.Pending);
        ElectionAttempts++;
        ElectionLastAttemptAt = at.ToUniversalTime();
    }

    /// <summary>Dividends R22: the custodian accepted; it reinvests the elected quantity.</summary>
    public void AcceptElection()
    {
        EnsureElection(ReinvestmentElectionStatus.Pending);
        ElectionStatus = ReinvestmentElectionStatus.Accepted;
    }

    /// <summary>Dividends R22: the custodian rejected, for <paramref name="reason"/>; the dividend is paid in cash.</summary>
    public void RejectElection(ElectionRejectReason reason)
    {
        EnsureElection(ReinvestmentElectionStatus.Pending);
        if (!Enum.IsDefined(reason))
        {
            throw new DomainException("Unknown election reject reason.");
        }

        ElectionStatus = ReinvestmentElectionStatus.Rejected;
        ElectionReason = reason;
    }

    /// <summary>Dividends R22: the election is not sent, because the receipt came first or the safekeeping account is
    /// no longer active; the dividend is paid in cash.</summary>
    public void LapseElection()
    {
        EnsureElection(ReinvestmentElectionStatus.Pending);
        ElectionStatus = ReinvestmentElectionStatus.Lapsed;
    }

    /// <summary>Dividends R15, R22: what the custodian reinvests under an accepted election, net of foreign tax,
    /// rounded to <paramref name="decimalPlaces"/>; 0 otherwise.</summary>
    public decimal ReinvestedByCustodian(int decimalPlaces) =>
        ElectionStatus == ReinvestmentElectionStatus.Accepted && ElectionQuantity is { } quantity && Terms is { } terms
            ? decimal.Round(quantity * terms.NetPerShare, decimalPlaces, MidpointRounding.AwayFromZero)
            : 0m;

    private void EnsureElection(ReinvestmentElectionStatus status)
    {
        EnsureDividend();
        if (ElectionStatus != status)
        {
            throw new DomainException($"The election of this dividend is {ElectionStatus}.");
        }
    }

    /// <summary>Dividends R24, R26: the dividend takes its one receipt, the statement line
    /// <paramref name="lineId"/> of <paramref name="amount"/>. Only while it waits for its payment.</summary>
    public void TakeReceipt(int lineId, decimal amount)
    {
        EnsureDividend();
        if (Status != CorporateActionStatus.Effective || ReceiptLineId is not null)
        {
            throw new DomainException("Only a dividend that waits for its payment can take a receipt.");
        }

        if (amount <= 0m)
        {
            throw new DomainException("A dividend receipt is above 0.");
        }

        ReceiptLineId = lineId;
        ReceivedAmount = amount;
    }

    /// <summary>Dividends R29: the dividend becomes paid at <paramref name="at"/> when it is <c>Effective</c> and has
    /// its receipt. True when this call made it paid; false when it is not ready or was already paid.</summary>
    public bool TryPay(DateTimeOffset at)
    {
        if (Kind != CorporateActionKind.Dividend || Status != CorporateActionStatus.Effective || PaidAt is not null
            || ReceiptLineId is null || ElectionStatus == ReinvestmentElectionStatus.Pending)
        {
            return false;
        }

        // R29: under an accepted election the custodian delivers shares in place of part of the cash.
        if (ElectionStatus == ReinvestmentElectionStatus.Accepted && SharesReceived is null && ReleasedAt is null)
        {
            return false;
        }

        PaidAt = at.ToUniversalTime();
        return true;
    }

    /// <summary>R15: a <c>Manual</c> corporate action, <c>Announced</c>.</summary>
    public static CorporateAction Enter(
        int tenantId,
        int instrumentId,
        CorporateActionKind kind,
        CorporateActionRatio ratio,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate,
        string? memo)
    {
        var action = New(tenantId, instrumentId, kind, CorporateActionOrigin.Manual);
        action.SetTerms(ratio, exDate, recordDate, paymentDate);
        action.Memo = TrimMemo(memo);
        return action;
    }

    /// <summary>R12: a <c>Feed</c> corporate action from version <paramref name="version"/> of the party's action
    /// <paramref name="partyActionId"/> on <paramref name="connection"/>, <c>Announced</c>.</summary>
    public static CorporateAction Announce(
        int tenantId,
        int instrumentId,
        string connection,
        string partyActionId,
        int version,
        CorporateActionKind kind,
        CorporateActionRatio ratio,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate)
    {
        var action = NewFeed(tenantId, instrumentId, connection, partyActionId, version, kind);
        action.SetTerms(ratio, exDate, recordDate, paymentDate);
        return action;
    }

    /// <summary>R18: a person changes a <c>Manual</c> action that is still <c>Announced</c>. The Instrument stays.</summary>
    public void Change(
        CorporateActionKind kind,
        CorporateActionRatio ratio,
        DateOnly exDate,
        DateOnly? recordDate,
        DateOnly? paymentDate,
        string? memo)
    {
        EnsureManual();
        EnsureAnnounced();
        if (!Enum.IsDefined(kind))
        {
            throw new DomainException("Unknown corporate action kind.");
        }

        if (Kind == CorporateActionKind.Dividend || kind == CorporateActionKind.Dividend)
        {
            throw new DomainException("The kind of a dividend never changes, and a dividend has no ratio.");
        }

        var kindBefore = Kind;
        Kind = kind;
        try
        {
            SetTerms(ratio, exDate, recordDate, paymentDate);
        }
        catch
        {
            Kind = kindBefore;
            throw;
        }

        Memo = TrimMemo(memo);
    }

    /// <summary>R12: a later version of the party's action replaces the ratio and the dates of a <c>Feed</c> action
    /// that is still <c>Announced</c>. A version not above <see cref="FeedVersion"/> changes nothing and returns
    /// <c>false</c>.</summary>
    public bool Amend(int version, CorporateActionRatio ratio, DateOnly exDate, DateOnly? recordDate, DateOnly? paymentDate)
    {
        EnsureFeed();
        EnsureAnnounced();
        if (version <= FeedVersion)
        {
            return false;
        }

        SetTerms(ratio, exDate, recordDate, paymentDate);
        FeedVersion = version;
        return true;
    }

    /// <summary>R19: a person cancels a <c>Manual</c> action that is still <c>Announced</c>, with a note.</summary>
    public void Cancel(int byUserId, string note, DateTimeOffset at)
    {
        EnsureManual();
        EnsureAnnounced();
        var trimmed = note?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NoteMaxLength)
        {
            throw new DomainException($"A cancel note is 1 to {NoteMaxLength} characters.");
        }

        Status = CorporateActionStatus.Cancelled;
        CancelledAt = at.ToUniversalTime();
        CancelledByUserId = byUserId;
        CancelNote = trimmed;
    }

    /// <summary>R12: the party cancelled its action in version <paramref name="version"/>. No person, no note.</summary>
    public bool CancelFromFeed(int version, DateTimeOffset at)
    {
        EnsureFeed();
        EnsureAnnounced();
        if (version <= FeedVersion)
        {
            return false;
        }

        Status = CorporateActionStatus.Cancelled;
        CancelledAt = at.ToUniversalTime();
        FeedVersion = version;
        return true;
    }

    /// <summary>R22: the action takes effect at <paramref name="at"/>, by <paramref name="byUserId"/> (R20) or by the
    /// platform (<c>null</c>). The caller stores the entitlements in the same database transaction.</summary>
    public void MakeEffective(DateTimeOffset at, int? byUserId = null)
    {
        EnsureAnnounced();
        if (byUserId is not null && Origin != CorporateActionOrigin.Manual)
        {
            throw new DomainException("Only a hand-entered corporate action can be applied by a person.");
        }

        Status = CorporateActionStatus.Effective;
        EffectiveAt = at.ToUniversalTime();
        EffectiveByUserId = byUserId;
    }

    /// <summary>Dividends R67: <paramref name="byUserId"/> proposes to end a dividend that will not be paid as it is recorded, because
    /// the company cancelled it after it went ex or because it was entered wrongly. Nothing changes until a second person
    /// approves it.</summary>
    public void ProposeEnd(IReadOnlyCollection<DividendPool> entitlements, int byUserId, string reason, DateTimeOffset at)
    {
        EnsureCanEnd();
        if (EndProposedAt is not null)
        {
            throw new CorporateActionStatusException("Somebody already proposed to end this dividend.");
        }

        if (!entitlements.Any(WaitsForItsPayment))
        {
            throw new CorporateActionStatusException(NothingWaitsMessage);
        }

        var trimmed = reason?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NoteMaxLength)
        {
            throw new DomainException($"A reason is 1 to {NoteMaxLength} characters.");
        }

        EndReason = trimmed;
        EndProposedByUserId = byUserId;
        EndProposedAt = at.ToUniversalTime();
    }

    /// <summary>Dividends R67: the proposal is taken back.</summary>
    public void WithdrawEnd()
    {
        EnsureEndProposed();
        DropEndProposal();
    }

    /// <summary>
    /// Dividends R68, R69: a second person approves the proposal. Every one of the <paramref name="entitlements"/>, which are all
    /// those of the dividend, that waits for its payment is never paid; a pool that has its receipt is paid as if nothing
    /// happened. With nothing booked and nothing left to book the dividend is <c>Cancelled</c>.
    /// </summary>
    public void End(IReadOnlyCollection<DividendPool> entitlements, int byUserId, DateTimeOffset at)
    {
        EnsureEndProposed();
        if (byUserId == EndProposedByUserId)
        {
            throw new CorporateActionStatusException("The end of a dividend is approved by a second person.");
        }

        var waiting = entitlements.Where(WaitsForItsPayment).ToList();
        if (waiting.Count == 0)
        {
            throw new CorporateActionStatusException(NothingWaitsMessage);
        }

        if (waiting.Any(pool => !pool.OfAFund)
            && ElectionStatus is ReinvestmentElectionStatus.Pending or ReinvestmentElectionStatus.Accepted)
        {
            ElectionStatus = ReinvestmentElectionStatus.Lapsed;
        }

        foreach (var pool in waiting)
        {
            pool.Entitlement.End(at);
        }

        EndedByUserId = byUserId;
        EndedAt = at.ToUniversalTime();
        if (entitlements.Any(pool => pool.Entitlement.Status == EntitlementStatus.Pending))
        {
            return;
        }

        if (entitlements.Any(pool => pool.Entitlement.Status == EntitlementStatus.Posted))
        {
            MarkApplied(at);
            return;
        }

        Status = CorporateActionStatus.Cancelled;
        CancelledAt = EndedAt;
        CancelledByUserId = byUserId;
        CancelNote = EndReason;
    }

    private const string NothingWaitsMessage = "No account waits for the payment of this dividend.";

    /// <summary>Dividends R67: the pool of the entitlement has not been paid: no receipt, and for the Customers no new shares
    /// either.</summary>
    private bool WaitsForItsPayment(DividendPool pool) =>
        pool.Entitlement.Status == EntitlementStatus.Pending
        && (pool.OfAFund ? pool.Entitlement.ReceiptLineId is null : ReceiptLineId is null && SharesReceived is null);

    private void EnsureCanEnd()
    {
        if (Kind != CorporateActionKind.Dividend)
        {
            throw new CorporateActionStatusException("Only a dividend can be ended.");
        }

        if (Status != CorporateActionStatus.Effective)
        {
            throw new CorporateActionStatusException($"This dividend is {Status} and cannot be ended.");
        }

        if (EndedAt is not null)
        {
            throw new CorporateActionStatusException("This dividend is already ended.");
        }
    }

    private void EnsureEndProposed()
    {
        EnsureCanEnd();
        if (EndProposedAt is null)
        {
            throw new CorporateActionStatusException("Nobody proposed to end this dividend.");
        }
    }

    private void DropEndProposal() => (EndReason, EndProposedByUserId, EndProposedAt) = (null, null, null);

    /// <summary>R24: no entitlement is <c>Pending</c> any more.</summary>
    public void MarkApplied(DateTimeOffset at)
    {
        if (Status != CorporateActionStatus.Effective)
        {
            throw new DomainException($"A corporate action that is {Status} cannot be marked applied.");
        }

        Status = CorporateActionStatus.Applied;
        AppliedAt = at.ToUniversalTime();
        if (EndedAt is null)
        {
            // Dividends R69: everyone was paid, so there is nothing left to end.
            DropEndProposal();
        }
    }

    private static CorporateAction New(int tenantId, int instrumentId, CorporateActionKind kind, CorporateActionOrigin origin)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new DomainException("Unknown corporate action kind.");
        }

        return new CorporateAction
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            InstrumentId = instrumentId,
            Kind = kind,
            Origin = origin,
            Status = CorporateActionStatus.Announced
        };
    }

    private static CorporateAction NewFeed(
        int tenantId, int instrumentId, string connection, string partyActionId, int version, CorporateActionKind kind)
    {
        if (string.IsNullOrWhiteSpace(connection) || connection.Length > ConnectionMaxLength)
        {
            throw new DomainException("A feed corporate action needs its connection.");
        }

        if (string.IsNullOrWhiteSpace(partyActionId) || partyActionId.Length > PartyActionIdMaxLength)
        {
            throw new DomainException("A feed corporate action needs the party's action id.");
        }

        if (version < 1)
        {
            throw new DomainException("A feed version is 1 or more.");
        }

        var action = New(tenantId, instrumentId, kind, CorporateActionOrigin.Feed);
        action.Connection = connection;
        action.PartyActionId = partyActionId;
        action.FeedVersion = version;
        return action;
    }

    private void SetDividendTerms(DividendTerms terms, DateOnly exDate, DateOnly? recordDate, DateOnly? paymentDate)
    {
        if (DividendTerms.RefusalOf(terms.AmountPerShare, terms.TaxSource, terms.ImputationCreditPerShare,
                terms.ForeignTaxRatePercent, terms.ReinvestmentPrice) is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        AmountPerShare = terms.AmountPerShare;
        TaxSource = terms.TaxSource;
        ImputationCreditPerShare = terms.ImputationCreditPerShare;
        ForeignTaxRatePercent = terms.ForeignTaxRatePercent;
        ReinvestmentPrice = terms.ReinvestmentPrice;
        ExDate = exDate;
        RecordDate = recordDate;
        PaymentDate = paymentDate;
    }

    private static void EnsureNoPlan(DividendTerms terms)
    {
        if (terms.ReinvestmentPrice is not null)
        {
            throw new DomainException("Reinvestment is available only for dividends that come from a market data connection.");
        }
    }

    private void EnsureDividend()
    {
        if (Kind != CorporateActionKind.Dividend)
        {
            throw new DomainException("Only a dividend has dividend terms.");
        }
    }

    private void SetTerms(CorporateActionRatio ratio, DateOnly exDate, DateOnly? recordDate, DateOnly? paymentDate)
    {
        if (!ratio.IsValidFor(Kind))
        {
            throw new DomainException($"A ratio of {ratio.Text} does not fit a {Kind}.");
        }

        RatioNew = ratio.New;
        RatioHeld = ratio.Held;
        ExDate = exDate;
        RecordDate = recordDate;
        PaymentDate = paymentDate;
    }

    private static string? TrimMemo(string? memo)
    {
        if (memo is null)
        {
            return null;
        }

        var trimmed = memo.Trim();
        if (trimmed.Length is 0 or > MemoMaxLength)
        {
            throw new DomainException($"A memo is 1 to {MemoMaxLength} characters.");
        }

        return trimmed;
    }

    private void EnsureAnnounced()
    {
        if (Status != CorporateActionStatus.Announced)
        {
            throw new DomainException($"This corporate action is {Status} and can no longer change.");
        }
    }

    private void EnsureManual()
    {
        if (Origin != CorporateActionOrigin.Manual)
        {
            throw new DomainException("This corporate action comes from a market data connection and cannot be changed by hand.");
        }
    }

    private void EnsureFeed()
    {
        if (Origin != CorporateActionOrigin.Feed)
        {
            throw new DomainException("Only a feed corporate action takes a feed version.");
        }
    }
}
