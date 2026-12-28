using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>The unit holders, the days and the quarter of docs/features/fund-tax.md §1.1.</summary>
internal static class FundTaxFixtures
{
    public const int A = 101;
    public const int B = 102;
    public const int C = 103;
    public const int D = 104;
    public const int E = 105;
    public const int RunId = 21;
    public const decimal Price = 1.0420m;

    public static readonly DateOnly Wednesday = new(2027, 12, 29);
    public static readonly DateOnly Friday = new(2027, 12, 31);
    public static readonly DateOnly Monday = new(2028, 1, 3);
    public static readonly DateTimeOffset At = new(2028, 1, 2, 13, 0, 53, TimeSpan.Zero);

    /// <summary>The units at the end of 28 and of 29 December, before E left.</summary>
    public static readonly IReadOnlyDictionary<int, decimal> UnitsWithE = new Dictionary<int, decimal>
    {
        [A] = 400_000m, [B] = 200_000m, [C] = 120_000m, [D] = 80_000m, [E] = 200_000m
    };

    public static readonly FundTaxPeriod Quarter = new(2028, 3, Wednesday, Friday);

    /// <summary>The income of a day with the three figures the attribution reads. Fund income's own tests work figures out from
    /// lines; here they are given.</summary>
    public static FundIncome Income(DateOnly day, decimal taxable, decimal imputation = 0m, decimal foreignTax = 0m, bool complete = true)
    {
        var valuation = FundValuation.From(DealingFixtures.Fund(), day, [], RunId, At);
        var income = FundIncome.From(valuation, [], RunId, At);
        Set(nameof(FundIncome.TaxableAmount), taxable);
        Set(nameof(FundIncome.ImputationCredits), imputation);
        Set(nameof(FundIncome.ForeignTaxCredits), foreignTax);
        Set(nameof(FundIncome.Complete), complete);
        return income;

        void Set(string property, object value) => typeof(FundIncome).GetProperty(property)!.SetValue(income, value);
    }

    public static InvestorRate Rate(decimal ratePercent, InvestorRateBasis basis = InvestorRateBasis.Notified) => new(ratePercent, basis, null);

    /// <summary>The five lines as the quarter reads them.</summary>
    public static IReadOnlyList<FundTaxLineInput> Inputs() =>
    [
        new(A, 1, Rate(28m), 1_830m, 140m, 200m, 0m),
        new(B, 2, Rate(17.5m), 915m, 70m, 100m, 0m),
        new(C, 3, Rate(10.5m), 549m, 42m, 60m, 0m),
        new(D, 4, Rate(0m), 366m, 28m, 40m, 0m),
        new(E, 5, Rate(28m, InvestorRateBasis.NotNotified), 840m, 70m, 0m, 0m)
    ];

    /// <summary>The fund, with its income attributed through <paramref name="day"/>.</summary>
    public static ManagedFund Attributed(DateOnly? day)
    {
        var fund = DealingFixtures.Fund();
        typeof(ManagedFund).GetProperty(nameof(ManagedFund.AttributedThrough))!.SetValue(fund, day);
        return fund;
    }

    public static FundTaxQuarter WorkedOut(bool complete = true, IReadOnlyList<FundTaxLineInput>? inputs = null) =>
        FundTaxQuarter.WorkOut(Attributed(Friday), Quarter, complete, inputs ?? Inputs(), RunId, At);

    /// <summary>Every line with its outcome at the price of Monday 3 January.</summary>
    public static FundTaxQuarter WithOutcomes()
    {
        var quarter = WorkedOut();
        foreach (var line in quarter.Lines)
        {
            Apply(line, line.AccountId == E ? 0m : UnitsWithE[line.AccountId]);
        }

        return quarter;
    }

    public static void Apply(FundTaxLine line, decimal held)
    {
        var moves = line.Decide(held, Price, 4, 2).Units > 0m;
        line.Apply(held, Price, 4, 2, moves ? 900 + line.AccountId : null, At);
    }

    public static FundTaxQuarter Applied()
    {
        var quarter = WithOutcomes();
        quarter.MarkApplied(Monday, Price, RunId + 1, At.AddDays(3));
        return quarter;
    }

    /// <summary>B and C alone, applied: Inland Revenue owes the fund their two credits, 51.87.</summary>
    public static FundTaxQuarter AppliedCredits()
    {
        var quarter = WorkedOut(inputs: [.. Inputs().Where(input => input.AccountId is B or C)]);
        foreach (var line in quarter.Lines)
        {
            Apply(line, UnitsWithE[line.AccountId]);
        }

        quarter.MarkApplied(Monday, Price, RunId + 1, At.AddDays(3));
        return quarter;
    }
}
