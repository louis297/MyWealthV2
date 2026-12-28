using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R3: whether the fund paid tax for a tax line.</summary>
public enum TaxLineKind
{
    Taxed = 0,
    ZeroRated = 1
}

public static class TaxLineKinds
{
    public static TaxLineKind Of(FundTaxLineOutcome outcome) => default;
}

/// <summary>Fund-tax-statements R11: the taxed lines at one rate.</summary>
public sealed record TaxAtRate(decimal RatePercent, decimal AttributedIncome, decimal GrossTax, decimal CreditsUsed, decimal NetTax);

/// <summary>Fund-tax-statements R11: the taxed lines below the highest rate.</summary>
public sealed record TaxAtLowerRates(decimal AttributedIncome, decimal NetTax, decimal CreditsAttributed);

/// <summary>Fund-tax-statements R9 to R11: the tax lines of one Account in one fund for one tax year, summed.</summary>
public sealed record UnitHolderTaxSummary
{
    private UnitHolderTaxSummary()
    {
    }

    public int ManagedFundId { get; private init; }

    public int AccountId { get; private init; }

    public int CustomerUserId { get; private init; }

    public int TaxYear { get; private init; }

    public bool Final { get; private init; }

    public DateOnly Through { get; private init; }

    public IReadOnlyList<FundTaxLine> Lines { get; private init; } = [];

    public decimal AttributedIncome { get; private init; }

    public decimal GrossTax { get; private init; }

    public decimal ForeignTaxCreditsUsed { get; private init; }

    public decimal ImputationCreditsUsed { get; private init; }

    public decimal CreditsUsed { get; private init; }

    public decimal NetTax { get; private init; }

    public decimal ForeignTaxCreditsNotUsed { get; private init; }

    public decimal ZeroRatedIncome { get; private init; }

    public decimal ZeroRatedForeignTaxCredits { get; private init; }

    public decimal ZeroRatedImputationCredits { get; private init; }

    public decimal ExitPayment { get; private init; }

    public decimal UnitsCancelled { get; private init; }

    public decimal UnitsIssued { get; private init; }

    public decimal RateAtYearEnd { get; private init; }

    public bool RateChanged { get; private init; }

    public IReadOnlyList<TaxAtRate> ByRate { get; private init; } = [];

    public TaxAtLowerRates? LowerRates { get; private init; }

    public static UnitHolderTaxSummary From(IReadOnlyCollection<FundTaxLine> lines, bool final) => new();
}

/// <summary>Fund-tax-statements R11.</summary>
public static class CertificateReference
{
    public static string Of(DepositReference depositReference, int taxYear) => string.Empty;
}
