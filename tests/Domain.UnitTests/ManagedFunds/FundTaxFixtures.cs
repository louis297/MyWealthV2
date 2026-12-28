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
    public static FundIncome Income(
        DateOnly day, decimal taxable, decimal imputation = 0m, decimal foreignTax = 0m, bool complete = true, decimal deductions = 0m)
    {
        var valuation = FundValuation.From(DealingFixtures.Fund(), day, [], RunId, At);
        var income = FundIncome.From(valuation, [], RunId, At);
        Set(nameof(FundIncome.AssessableIncome), taxable + deductions);
        Set(nameof(FundIncome.Deductions), deductions);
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

    /// <summary>The price and the day of quarter 4 of docs/features/fund-tax-statements.md §1.1.</summary>
    public const decimal PriceOfApril = 1.0500m;
    public static readonly DateOnly ThirdOfApril = new(2028, 4, 3);
    public static readonly FundTaxPeriod FourthQuarter = new(2028, 4, new DateOnly(2028, 1, 1), new DateOnly(2028, 3, 31));

    /// <summary>The four lines of quarter 4: E has left, B is taxed at 28% now, and C brings 2.35 of foreign tax forward.</summary>
    public static IReadOnlyList<FundTaxLineInput> InputsOfTheFourthQuarter() =>
    [
        new(A, 1, Rate(28m), 3_998.92369288m, 299.92m, 499.87m, 0m),
        new(B, 2, Rate(28m), 2_000.38395627m, 150.03m, 250.05m, 0m),
        new(C, 3, Rate(10.5m), 1_200.57666223m, 90.04m, 150.07m, 2.35m),
        new(D, 4, Rate(0m), 800.11568863m, 60.01m, 100.01m, 0m)
    ];

    /// <summary>What each Account held after quarter 3.</summary>
    public static readonly IReadOnlyDictionary<int, decimal> UnitsAfterTheThirdQuarter = new Dictionary<int, decimal>
    {
        [A] = 399_834.5489m, [B] = 200_009.4721m, [C] = 120_040.3071m, [D] = 80_000m
    };

    /// <summary>Quarter 4, applied on 3 April.</summary>
    public static FundTaxQuarter AppliedFourthQuarter() =>
        Applied(FourthQuarter, InputsOfTheFourthQuarter(), UnitsAfterTheThirdQuarter, PriceOfApril, ThirdOfApril);

    /// <summary>docs/features/fund-tax-statements.md §1.1: the income of the three days of quarter 3 with its deductions.</summary>
    public static IReadOnlyList<FundIncome> IncomesOfTheThirdQuarter() =>
    [
        Income(Wednesday, 5_000m, 350m, 0m, deductions: 27.62m),
        Income(Wednesday.AddDays(1), -800m, 0m, 0m, deductions: 854.79m),
        Income(Friday, 300m, 0m, 400m, deductions: 27.62m)
    ];

    /// <summary>The income of quarter 4 on one of its days: its sums are those of the example.</summary>
    public static IReadOnlyList<FundIncome> IncomesOfTheFourthQuarter() =>
        [Income(new DateOnly(2028, 2, 10), 8_000m, 600m, 1_000m, deductions: 2_513.42m)];

    /// <summary>A quarter of any lines, applied at <paramref name="price"/> to what each Account <paramref name="held"/>.</summary>
    public static FundTaxQuarter Applied(
        FundTaxPeriod period, IReadOnlyList<FundTaxLineInput> inputs, IReadOnlyDictionary<int, decimal> held, decimal price = Price,
        DateOnly? day = null, bool complete = true)
    {
        var quarter = FundTaxQuarter.WorkOut(Attributed(period.To), period, complete, inputs, RunId, At);
        if (!complete)
        {
            quarter.Release("Released.", 41, At);
        }

        foreach (var line in quarter.Lines)
        {
            var units = held.GetValueOrDefault(line.AccountId);
            line.Apply(units, price, 4, 2, line.Decide(units, price, 4, 2).Units > 0m ? 900 + line.AccountId : null, At);
        }

        quarter.MarkApplied(day ?? period.To.AddDays(3), price, RunId + 1, At.AddDays(3));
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
