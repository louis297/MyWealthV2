using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.FirmBankAccounts;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundChargeWorld;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.FeeIncome.FeeReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary>Fund-charges R32 and R33 (docs/features/fund-charges.md): the management fee of the firm's managed funds in fee income
/// and in the Fee Income Report, on §1.1 six years early.</summary>
[Parallelizable]
public class FeeIncomeManagedFundsTests : TestBase
{
    private static readonly string[] Fields = ["managedFundId", "name", "currency", "payableAtStart", "accrued", "paid", "payableAtEnd"];

    /// <summary>§1.1 through <paramref name="through"/>, its management fee of March paid on 04-02 when that is asked.</summary>
    private static async Task<FundChargeWorld> WorldAsync(DateOnly through, bool paid = false)
    {
        var (world, _) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        if (paid)
        {
            await world.RunAsync(March(31));
            var payment = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
            await FundChargeDb.SetPaidAsync(payment);
            await FundChargeDb.BookOnAsync(payment.PublicId, TransactionType.Fee, April(2));
        }

        await world.RunAsync(through);
        return world;
    }

    private static Task<JsonElement> GetAsync(string token, DateOnly from, DateOnly to) => FeeIncomeHttp.GetAsync(token, from, to);

    private static (decimal, decimal, decimal, decimal) Figures(JsonElement entry) => (
        entry.GetProperty("payableAtStart").GetDecimal(), entry.GetProperty("accrued").GetDecimal(), entry.GetProperty("paid").GetDecimal(),
        entry.GetProperty("payableAtEnd").GetDecimal());

    private static (decimal?, decimal?) Amounts(JsonElement item) => (
        FeeIncomeHttp.Amount(item.GetProperty("amounts"), "managementFeeAccrued"),
        FeeIncomeHttp.Amount(item.GetProperty("amounts"), "managementFeePaid"));

    private static (int, int) Counts(JsonElement item) => (
        item.TryGetProperty("fundsNotAccrued", out var behind) ? behind.GetInt32() : -1,
        item.TryGetProperty("incompleteFundAccruals", out var incomplete) ? incomplete.GetInt32() : -1);

    private static List<JsonElement> Funds(JsonElement item)
    {
        item.TryGetProperty("managedFunds", out var funds).ShouldBeTrue(item.ToString());
        return funds.EnumerateArray().ToList();
    }

    /// <summary>March of §1.1: accrued, and paid in no part of it.</summary>
    [Test]
    public async Task TheFeeOfAMonth_IsAccruedInIt_AndPayableAtItsEnd()
    {
        var world = await WorldAsync(March(31));

        var item = await GetAsync(world.Admin, March(1), March(31));

        var fund = Funds(item).ShouldHaveSingleItem();
        fund.EnumerateObject().Select(field => field.Name).ShouldBe(Fields);
        (fund.GetProperty("managedFundId").GetGuid(), FundHttp.Text(fund, "name"), FundHttp.Text(fund, "currency"))
            .ShouldBe((world.FundId, world.Fund.Fund.Name, "NZD"));
        Figures(fund).ShouldBe((0m, 930.23698630m, 0m, 930.23698630m));
        (Amounts(item), Counts(item)).ShouldBe(((930.23698630m, 0m), (0, 0)));

        // The expense is no income, and nothing of it is taken from a Customer.
        item.GetProperty("amounts").GetProperty("taken").GetDecimal().ShouldBe(0m);
        item.GetProperty("byCustomer").GetArrayLength().ShouldBe(0);
        item.GetProperty("byAdviser").GetArrayLength().ShouldBe(0);

        // Half of the month, whose start has something payable already.
        var half = Figures(Funds(await GetAsync(world.Admin, March(16), March(31))).ShouldHaveSingleItem());
        (half.Item1 + half.Item2, half.Item1 > 400m, half.Item3, half.Item4).ShouldBe((930.23698630m, true, 0m, 930.23698630m));
        Funds(await GetAsync(world.Admin, March(1).AddDays(-7), March(1).AddDays(-1))).ShouldBeEmpty();
    }

    /// <summary>April of §1.1: the fee of March is paid on 04-02, and a row adds up in every period.</summary>
    [Test]
    public async Task TheNextMonth_StartsWithWhatWasPayable_AndPaysIt()
    {
        var world = await WorldAsync(April(30), paid: true);

        var item = await GetAsync(world.Admin, April(1), April(30));

        var april = Figures(Funds(item).ShouldHaveSingleItem());
        april.ShouldBe((930.23698630m, april.Item2, 930.24m, 930.23698630m + april.Item2 - 930.24m));
        april.Item2.ShouldBe((await FundChargeDb.AccrualsAsync(world.FundId, FundChargeKind.ManagementFee)).Where(row => row.Date >= April(1)).Sum(row => row.Amount));
        Amounts(item).ShouldBe((april.Item2, 930.24m));
        Figures(Funds(await GetAsync(world.Admin, April(1), April(1))).ShouldHaveSingleItem()).Item3.ShouldBe(0m);
        Figures(Funds(await GetAsync(world.Admin, April(3), April(30))).ShouldHaveSingleItem()).Item3.ShouldBe(0m);
    }

    /// <summary>R32, fee-income-report R10: each row and each leg at the rate of its own day, though no Customer has an account in the
    /// currency of the fund.</summary>
    [Test]
    public async Task AFirmThatReportsInAnotherCurrency_ReadsTheRatesOfTheFund()
    {
        var world = await WorldAsync(April(2), paid: true);
        await SetReportingCurrencyAsync(world.Fund.Tenant.Id, "USD");
        for (var day = March(1).AddDays(-1); day <= April(2); day = day.AddDays(1))
        {
            await ValuationHttp.AddRateAsync("NZD", "USD", day, day < April(1) ? 0.6m : 0.5m);
        }

        var item = await GetAsync(world.Admin, March(1), April(2));

        Funds(item).ShouldHaveSingleItem().GetProperty("currency").GetString().ShouldBe("NZD");
        var rows = await FundChargeDb.AccrualsAsync(world.FundId, FundChargeKind.ManagementFee);
        Amounts(item).ShouldBe((
            rows.Sum(row => decimal.Round(row.Amount * (row.Date < April(1) ? 0.6m : 0.5m), 8, MidpointRounding.AwayFromZero)), 465.12m));

        // Without a rate the fund keeps its figures and the firm has no sum.
        var before = await GetAsync(world.Admin, March(1).AddDays(-7), March(1));
        (Funds(before).Count, Amounts(before).Item1 is not null).ShouldBe((1, true));
        await SetReportingCurrencyAsync(world.Fund.Tenant.Id, "GBP");
        var none = await GetAsync(world.Admin, March(1), April(2));
        (Funds(none).Count, Amounts(none)).ShouldBe((1, (null, null)));
    }

    /// <summary>R32: a fund that has a rate and is behind, as one whose price is held is.</summary>
    [Test]
    public async Task AFundThatIsNotValuedThroughTheLastDay_IsCounted()
    {
        var world = await WorldAsync(March(30));

        Counts(await GetAsync(world.Admin, March(1), March(30))).ShouldBe((0, 0));
        Counts(await GetAsync(world.Admin, March(1), March(31))).ShouldBe((1, 0));

        // Before the first day of its rate there is no fee to be short of.
        Counts(await GetAsync(world.Admin, March(1).AddDays(-7), March(1).AddDays(-1))).ShouldBe((0, 0));
    }

    [Test]
    public async Task AnAdviser_ReadsNothingOfAFund_AndAnotherFirmNeither()
    {
        var world = await WorldAsync(March(31));
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD", "USD");

        foreach (var token in new[] { world.Fund.Adviser, other.Admin })
        {
            var item = await GetAsync(token, March(1), March(31));
            Funds(item).ShouldBeEmpty();
            (Amounts(item), Counts(item)).ShouldBe(((0m, 0m), (0, 0)));
        }
    }

    /// <summary>R33: the report of §1.1 for March, from the stored figures to the PDF.</summary>
    [Test]
    public async Task TheReport_HasTheFeeOfTheFund()
    {
        var world = await WorldAsync(March(31));
        await PerformanceReportHttp.GrantAsync(world.Fund.Tenant.PublicId, ReportId);
        await EndedRunAsync(world.Fund.Tenant.Id, March(31));

        var executionId = await QueueAsync(world.Admin, Days(March(1), March(31)));
        await FixedClockReportJob.ExecuteAsync(executionId, new DateTimeOffset(2026, 12, 8, 1, 15, 0, TimeSpan.Zero));

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", (string?)null));
        var text = GenerateFundsUnderManagementReportTests.Text(
            await GenerateFundsUnderManagementReportTests.ReadFileAsync(world.Fund.Tenant.PublicId, executionId));
        foreach (var figure in new[]
                 {
                     "From the firm's managed funds", "Management fees accrued for the days of the period 930.24",
                     "8. Management fees of managed funds", $"{world.Fund.Fund.Name} NZD 0.00000000 930.23698630 0.00 930.23698630"
                 })
        {
            text.ShouldContain(figure);
        }
    }
}
