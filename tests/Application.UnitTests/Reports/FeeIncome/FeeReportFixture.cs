using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.FeeIncome;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.UnitTests.Reports.FeeIncome;

/// <summary>
/// The worked example of fee-income-report §1.1 as the read gives it (§8.1): North Advisory, reporting currency NZD,
/// Adviser Ann with Customer Amy and Adviser Ben with Customer Bea, read at 01:15 UTC on 3 October 2026 for
/// 1 July to 30 September 2026.
/// </summary>
internal static class FeeReportFixture
{
    public static readonly DateTimeOffset GeneratedAt = new(2026, 10, 3, 1, 15, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset ReadAt = new(2026, 10, 3, 1, 15, 2, TimeSpan.Zero);

    public static readonly Guid Ann = Guid.Parse("00000000-0000-0000-0000-0000000000e1");
    public static readonly Guid Ben = Guid.Parse("00000000-0000-0000-0000-0000000000e2");
    public static readonly Guid Amy = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    public static readonly Guid Bea = Guid.Parse("00000000-0000-0000-0000-0000000000c2");

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public static FeeIncomeNames Names => new("North Advisory", new Dictionary<string, int> { ["NZD"] = 2, ["USD"] = 2, ["JPY"] = 0 });

    public static FirmPeriodBinding Snapshot => new(D(7, 1), D(9, 30), """{"from":"2026-07-01","to":"2026-09-30"}""");

    public static readonly FeeIncomeRate Nzd = new(FoldLineStatus.Folded, null);

    public static readonly FeeIncomeAmounts AnnAmounts = new(1_228.50000000m, 0.00m, 1_095.56m, 1_096.31m, 0.00m, 0.00m, 76.25m, 1_172.56m);

    public static readonly FeeIncomeAmounts BenAmounts = new(460.00000000m, 50.00m, 460.00m, 360.00m, 50.00m, 100.00m, 0.00m, 360.00m);

    /// <summary>The read of §8.1.</summary>
    public static FeeIncomeRead Example => new(
        "NZD",
        D(7, 1),
        D(9, 30),
        92,
        new FeeIncomeAmounts(1_688.50000000m, 50.00m, 1_555.56m, 1_456.31m, 50.00m, 100.00m, 76.25m, 1_532.56m),
        [
            new FeeIncomeCurrency("NZD", 1_380.00000000m, 50.00m, 1_280.00m, 1_180.00m, 50.00m, 100.00m, 55.00m, 1_235.00m, 1_285.00m, 70.00m,
                1_355.00m, Nzd, Nzd),
            new FeeIncomeCurrency("USD", 184.00000000m, 0.00m, 164.00m, 164.00m, 0.00m, 0.00m, 12.50m, 176.50m, 164.00m, 12.50m, 176.50m,
                new FeeIncomeRate(FoldLineStatus.Folded, new StoredRate(1.6500m, D(6, 30), "Frankfurter")),
                new FeeIncomeRate(FoldLineStatus.Folded, new StoredRate(1.6800m, D(9, 30), "Frankfurter")))
        ],
        [new FeeIncomeAdviser(Ann, "Ann Adviser", 1, AnnAmounts), new FeeIncomeAdviser(Ben, "Ben Adviser", 1, BenAmounts)],
        [new FeeIncomeCustomer(Amy, "Amy Customer", Ann, AnnAmounts), new FeeIncomeCustomer(Bea, "Bea Customer", Ben, BenAmounts)],
        [
            new FeeIncomeMonth("2026-07", "NZD", 2, 465.00m, 465.00m, 0.00m, 0.00m),
            new FeeIncomeMonth("2026-07", "USD", 1, 62.00m, 62.00m, 0.00m, 0.00m),
            new FeeIncomeMonth("2026-08", "NZD", 2, 465.00m, 365.00m, 0.00m, 100.00m),
            new FeeIncomeMonth("2026-08", "USD", 1, 62.00m, 62.00m, 0.00m, 0.00m),
            new FeeIncomeMonth("2026-09", "NZD", 2, 450.00m, 300.00m, 0.00m, 150.00m),
            new FeeIncomeMonth("2026-09", "USD", 1, 60.00m, 60.00m, 0.00m, 0.00m)
        ],
        0,
        0);

    /// <summary>The read of §8.1 with NZD only: Ben's Customer and the NZD row.</summary>
    public static FeeIncomeRead NzdOnly
    {
        get
        {
            var example = Example;
            var nzd = example.Currencies[0];
            return example with
            {
                Amounts = new FeeIncomeAmounts(nzd.Accrued, nzd.UnpaidAtStart, nzd.Billed, nzd.Collected, nzd.Waived, nzd.UnpaidAtEnd, nzd.TradeFees,
                    nzd.Taken),
                Currencies = [nzd]
            };
        }
    }

    /// <summary>The read of §8.1 with the two funds of a firm: that of fund-charges §1.1, and one in USD that paid nothing.</summary>
    public static FeeIncomeRead WithFunds => Example with
    {
        ManagedFunds = new FeeIncomeManagedFunds(
            1_013.23698630m,
            930.24m,
            [
                new FeeIncomeManagedFund(Guid.NewGuid(), "North Balanced Fund", "NZD", 29.98630137m, 930.23698630m, 930.24m, 29.98328767m),
                new FeeIncomeManagedFund(Guid.NewGuid(), "North Growth Fund", "USD", 0m, 50m, 0m, 50m)
            ],
            0,
            0)
    };

    public static FeeIncomeContent Build(FeeIncomeRead? read = null) =>
        FeeIncomeReport.Build(read ?? Example, Names, Snapshot, GeneratedAt, ReadAt);
}
