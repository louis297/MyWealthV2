namespace MyWealthV2.Domain.ValueObjects;

/// <summary>
/// The process that wrote a Transaction: a kind and an optional source PublicId (transaction-source R2, R3). Set when
/// the Transaction is built and never changed.
/// </summary>
public sealed class TransactionSource : ValueObject
{
    private TransactionSource(TransactionSourceKind kind, Guid? publicId)
    {
        Kind = kind;
        PublicId = publicId;
    }

    public TransactionSourceKind Kind { get; }

    /// <summary>The PublicId of the instruction, event or run that wrote the Transaction; null for <c>Manual</c> and <c>Seed</c>.</summary>
    public Guid? PublicId { get; }

    public static TransactionSource Manual { get; } = new(TransactionSourceKind.Manual, null);

    public static TransactionSource Seed { get; } = new(TransactionSourceKind.Seed, null);

    /// <summary>A rebalance trade's source: the rebalance handle, shared by every trade of one run (R5).</summary>
    public static TransactionSource Rebalance(Guid handle)
    {
        if (handle == Guid.Empty)
        {
            throw new DomainException("A rebalance source needs the rebalance handle.");
        }

        return new TransactionSource(TransactionSourceKind.Rebalance, handle);
    }

    /// <summary>A deposit's source: the PublicId of the statement line it came from (deposit-matching R32).</summary>
    public static TransactionSource BankFeed(Guid statementLinePublicId)
    {
        if (statementLinePublicId == Guid.Empty)
        {
            throw new DomainException("A bank feed source needs the statement line's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.BankFeed, statementLinePublicId);
    }

    /// <summary>A payout's source: the PublicId of the withdrawal it pays (withdrawals R41).</summary>
    public static TransactionSource Payment(Guid withdrawalPublicId)
    {
        if (withdrawalPublicId == Guid.Empty)
        {
            throw new DomainException("A payment source needs the withdrawal's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.Payment, withdrawalPublicId);
    }

    /// <summary>A remainder write-off's source: the PublicId of the account closure (account-closure R24).</summary>
    public static TransactionSource AccountClosure(Guid closurePublicId)
    {
        if (closurePublicId == Guid.Empty)
        {
            throw new DomainException("An account closure source needs the closure's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.AccountClosure, closurePublicId);
    }

    /// <summary>An interest posting's source: the PublicId of the interest run (interest-run R23).</summary>
    public static TransactionSource InterestRun(Guid runPublicId)
    {
        if (runPublicId == Guid.Empty)
        {
            throw new DomainException("An interest run source needs the run's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.InterestRun, runPublicId);
    }

    /// <summary>An entitlement posting's source: the PublicId of the corporate action (corporate-actions R26).</summary>
    public static TransactionSource CorporateAction(Guid corporateActionPublicId)
    {
        if (corporateActionPublicId == Guid.Empty)
        {
            throw new DomainException("A corporate action source needs the corporate action's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.CorporateAction, corporateActionPublicId);
    }

    /// <summary>A fill's source: the PublicId of its order, shared by every fill of the order (orders R32).</summary>
    public static TransactionSource OrderFill(Guid orderPublicId)
    {
        if (orderPublicId == Guid.Empty)
        {
            throw new DomainException("An order fill source needs the order's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.OrderFill, orderPublicId);
    }

    /// <summary>A migrated opening balance's source: the PublicId of its migration batch, shared by every Transaction
    /// of the batch (migration-batches R27).</summary>
    public static TransactionSource Migration(Guid batchPublicId)
    {
        if (batchPublicId == Guid.Empty)
        {
            throw new DomainException("A migration source needs the migration batch's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.Migration, batchPublicId);
    }

    /// <summary>An in-kind transfer's posting: the PublicId of the transfer (in-kind-transfers R37, R49).</summary>
    public static TransactionSource InKindTransfer(Guid transferPublicId)
    {
        if (transferPublicId == Guid.Empty)
        {
            throw new DomainException("An in-kind transfer source needs the transfer's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.InKindTransfer, transferPublicId);
    }

    /// <summary>An adjustment's posting: the PublicId of the approved adjustment request (adjustment-review R13).</summary>
    public static TransactionSource AdjustmentRequest(Guid requestPublicId)
    {
        if (requestPublicId == Guid.Empty)
        {
            throw new DomainException("An adjustment request source needs the request's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.AdjustmentRequest, requestPublicId);
    }

    /// <summary>A <c>Fee</c> Transaction's source: the PublicId of the advisory fee run (advisory-fee-collection R10).</summary>
    public static TransactionSource AdvisoryFeeRun(Guid runPublicId)
    {
        if (runPublicId == Guid.Empty)
        {
            throw new DomainException("An advisory fee run source needs the run's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.AdvisoryFeeRun, runPublicId);
    }

    /// <summary>A deal's source: the PublicId of the dealing instruction (fund-dealing R21).</summary>
    public static TransactionSource DealingInstruction(Guid instructionPublicId)
    {
        if (instructionPublicId == Guid.Empty)
        {
            throw new DomainException("A dealing instruction source needs the instruction's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.DealingInstruction, instructionPublicId);
    }

    /// <summary>The source of the money of a dealing settlement on the fund's account: the settlement's PublicId
    /// (fund-dealing R27, R28).</summary>
    public static TransactionSource DealingSettlement(Guid settlementPublicId)
    {
        if (settlementPublicId == Guid.Empty)
        {
            throw new DomainException("A dealing settlement source needs the settlement's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.DealingSettlement, settlementPublicId);
    }

    /// <summary>The source of a fund charge on the fund's account, and of its Reversal: the PublicId of the fund charge payment
    /// (fund-charges R30).</summary>
    public static TransactionSource FundChargePayment(Guid paymentPublicId)
    {
        if (paymentPublicId == Guid.Empty)
        {
            throw new DomainException("A fund charge payment source needs the payment's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.FundChargePayment, paymentPublicId);
    }

    /// <summary>The source of the units or the money of a compensation: the compensation line's PublicId (fund-pricing-errors
    /// R30).</summary>
    public static TransactionSource PricingErrorCompensation(Guid linePublicId)
    {
        if (linePublicId == Guid.Empty)
        {
            throw new DomainException("A compensation source needs the compensation line's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.PricingErrorCompensation, linePublicId);
    }

    /// <summary>The source of what the firm paid into a fund for a pricing error: the error's PublicId (fund-pricing-errors
    /// R33).</summary>
    public static TransactionSource PricingErrorPayment(Guid errorPublicId)
    {
        if (errorPublicId == Guid.Empty)
        {
            throw new DomainException("A pricing error payment source needs the pricing error's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.PricingErrorPayment, errorPublicId);
    }

    /// <summary>The source of the units that the tax of a managed fund cancels or issues: the tax line's PublicId (fund-tax
    /// R23).</summary>
    public static TransactionSource FundTax(Guid linePublicId)
    {
        if (linePublicId == Guid.Empty)
        {
            throw new DomainException("A fund tax source needs the tax line's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.FundTax, linePublicId);
    }

    /// <summary>The source of what a managed fund paid Inland Revenue, or was refunded: the fund tax payment's PublicId (fund-tax
    /// R29). One that was recorded before script 0116 has the PublicId of its quarter.</summary>
    public static TransactionSource FundTaxPayment(Guid paymentPublicId)
    {
        if (paymentPublicId == Guid.Empty)
        {
            throw new DomainException("A fund tax payment source needs the fund tax payment's PublicId.");
        }

        return new TransactionSource(TransactionSourceKind.FundTaxPayment, paymentPublicId);
    }

    /// <summary>The source as stored on a Transaction row.</summary>
    internal static TransactionSource FromStored(TransactionSourceKind kind, Guid? publicId) =>
        kind switch
        {
            TransactionSourceKind.Manual => Manual,
            TransactionSourceKind.Seed => Seed,
            TransactionSourceKind.Rebalance => Rebalance(publicId ?? Guid.Empty),
            TransactionSourceKind.BankFeed => BankFeed(publicId ?? Guid.Empty),
            TransactionSourceKind.Payment => Payment(publicId ?? Guid.Empty),
            TransactionSourceKind.AccountClosure => AccountClosure(publicId ?? Guid.Empty),
            TransactionSourceKind.InterestRun => InterestRun(publicId ?? Guid.Empty),
            TransactionSourceKind.CorporateAction => CorporateAction(publicId ?? Guid.Empty),
            TransactionSourceKind.OrderFill => OrderFill(publicId ?? Guid.Empty),
            TransactionSourceKind.Migration => Migration(publicId ?? Guid.Empty),
            TransactionSourceKind.InKindTransfer => InKindTransfer(publicId ?? Guid.Empty),
            TransactionSourceKind.AdjustmentRequest => AdjustmentRequest(publicId ?? Guid.Empty),
            TransactionSourceKind.AdvisoryFeeRun => AdvisoryFeeRun(publicId ?? Guid.Empty),
            TransactionSourceKind.DealingInstruction => DealingInstruction(publicId ?? Guid.Empty),
            TransactionSourceKind.DealingSettlement => DealingSettlement(publicId ?? Guid.Empty),
            TransactionSourceKind.FundChargePayment => FundChargePayment(publicId ?? Guid.Empty),
            TransactionSourceKind.PricingErrorCompensation => PricingErrorCompensation(publicId ?? Guid.Empty),
            TransactionSourceKind.PricingErrorPayment => PricingErrorPayment(publicId ?? Guid.Empty),
            TransactionSourceKind.FundTax => FundTax(publicId ?? Guid.Empty),
            TransactionSourceKind.FundTaxPayment => FundTaxPayment(publicId ?? Guid.Empty),
            _ => new TransactionSource(kind, publicId)
        };

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Kind;
        yield return PublicId ?? Guid.Empty;
    }
}
