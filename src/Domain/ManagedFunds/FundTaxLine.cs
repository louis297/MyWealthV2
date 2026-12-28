using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What the tax line of one Account is worked out from (docs/features/fund-tax.md R14, R16): its Customer and their rate,
/// the sums of its attribution lines of the quarter, and the foreign tax its line of the quarter before carried forward.</summary>
public sealed record FundTaxLineInput(
    int AccountId,
    int CustomerUserId,
    InvestorRate Rate,
    decimal AttributedAmount,
    decimal ImputationCredits,
    decimal ForeignTaxCredits,
    decimal ForeignTaxCreditsBroughtForward);

/// <summary>
/// The part of one Account in the tax of a managed fund for a quarter (docs/features/fund-tax.md R14 to R17, R20 to R22): what it
/// was attributed, the rate, the tax and the credits, and once applied the outcome. The outcome is set once and nothing changes
/// after it.
/// </summary>
public class FundTaxLine : BaseEntity
{
    private FundTaxLine()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int FundTaxQuarterId { get; private set; }

    public FundTaxQuarter FundTaxQuarter { get; private set; } = null!;

    public int AccountId { get; private set; }

    /// <summary>The Customer of the Account.</summary>
    public int CustomerUserId { get; private set; }

    public decimal AttributedAmount { get; private set; }

    public decimal RatePercent { get; private set; }

    public InvestorRateBasis RateBasis { get; private set; }

    /// <summary>The notice the rate was read from, when it was one.</summary>
    public int? InvestorRateNoticeId { get; private set; }

    public decimal Tax { get; private set; }

    public decimal ImputationCredits { get; private set; }

    public decimal ImputationCreditsUsed { get; private set; }

    public decimal ForeignTaxCredits { get; private set; }

    public decimal ForeignTaxCreditsBroughtForward { get; private set; }

    public decimal ForeignTaxCreditsUsed { get; private set; }

    /// <summary>R16: for the next quarter, unless the line ends as <see cref="FundTaxLineOutcome.Exited"/>.</summary>
    public decimal ForeignTaxCreditsCarriedForward { get; private set; }

    public decimal ForeignTaxCreditsForfeited { get; private set; }

    /// <summary>R16: above 0 it is taken from the unit holder, below 0 it is given to them.</summary>
    public decimal NetTax { get; private set; }

    /// <summary>R20: set once, with the fields below.</summary>
    public FundTaxLineOutcome? Outcome { get; private set; }

    /// <summary>R21: 0 for an exiting unit holder, else the rate of the line.</summary>
    public decimal? AppliedRatePercent { get; private set; }

    public decimal? Price { get; private set; }

    /// <summary>What the Account held just before.</summary>
    public decimal? HeldBefore { get; private set; }

    /// <summary>Cancelled or issued; 0 when no unit moved.</summary>
    public decimal? Units { get; private set; }

    /// <summary>What the fund owes Inland Revenue for the line; below 0, what it is owed.</summary>
    public decimal? Amount { get; private set; }

    /// <summary>The Transaction that moved the units, when any moved.</summary>
    public int? TransactionId { get; private set; }

    public DateTimeOffset? AppliedAt { get; private set; }

    /// <summary>R16: what the line of the next quarter brings forward, when that is in the same tax year. An exited line carries
    /// nothing (R21).</summary>
    public decimal CarriedToNextQuarter =>
        Outcome == FundTaxLineOutcome.Exited ? 0m : ForeignTaxCreditsCarriedForward;

    internal static FundTaxLine WorkOut(FundTaxQuarter quarter, FundTaxLineInput input)
    {
        var imputationCredits = FundTaxRules.Money(input.ImputationCredits);
        var foreignTaxCredits = FundTaxRules.Money(input.ForeignTaxCredits);
        var figures = FundTaxRules.Work(
            input.Rate.RatePercent, input.AttributedAmount, input.ForeignTaxCreditsBroughtForward, foreignTaxCredits,
            imputationCredits, quarter.Quarter);
        return new FundTaxLine
        {
            PublicId = Guid.NewGuid(),
            TenantId = quarter.TenantId,
            FundTaxQuarter = quarter,
            AccountId = input.AccountId,
            CustomerUserId = input.CustomerUserId,
            AttributedAmount = input.AttributedAmount,
            RatePercent = input.Rate.RatePercent,
            RateBasis = input.Rate.Basis,
            InvestorRateNoticeId = input.Rate.Notice?.Id,
            Tax = figures.Tax,
            ImputationCredits = imputationCredits,
            ImputationCreditsUsed = figures.ImputationCreditsUsed,
            ForeignTaxCredits = foreignTaxCredits,
            ForeignTaxCreditsBroughtForward = input.ForeignTaxCreditsBroughtForward,
            ForeignTaxCreditsUsed = figures.ForeignTaxCreditsUsed,
            ForeignTaxCreditsCarriedForward = figures.ForeignTaxCreditsCarriedForward,
            ForeignTaxCreditsForfeited = figures.ForeignTaxCreditsForfeited,
            NetTax = figures.NetTax
        };
    }

    /// <summary>R20 to R22: what is done with the line when its Account holds <paramref name="held"/> units at
    /// <paramref name="price"/>. Changes nothing.</summary>
    public FundTaxDecision Decide(decimal held, decimal price, int unitDecimals, int moneyDecimals) =>
        FundTaxRules.Decide(RatePercent, Tax, NetTax, held, price, unitDecimals, moneyDecimals);

    /// <summary>R20: stores <see cref="Decide"/> with the Transaction that moved the units; none when no unit moves.</summary>
    public void Apply(
        decimal held, decimal price, int unitDecimals, int moneyDecimals, int? transactionId, DateTimeOffset at)
    {
        if (FundTaxQuarter.Status != FundTaxQuarterStatus.Ready || Outcome is not null)
        {
            throw new DomainException("The tax of an account is applied once, for a quarter that is ready.");
        }

        var decision = Decide(held, price, unitDecimals, moneyDecimals);
        if (decision.Units > 0m != transactionId is not null)
        {
            throw new DomainException("A tax line names the transaction that moved its units, and none when no unit moved.");
        }

        Outcome = decision.Outcome;
        AppliedRatePercent = decision.AppliedRatePercent;
        Price = price;
        HeldBefore = held;
        Units = decision.Units;
        Amount = decision.Amount;
        TransactionId = transactionId;
        AppliedAt = at;
    }
}
