using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;
using MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R31 and R32 (docs/features/fund-tax.md): the units that tax moved are tax withheld for the Customer in the return
/// of their Account, and two entries of their statement.</summary>
[Parallelizable]
public class FundTaxReturnTests : TestBase
{
    private static readonly DateOnly Next = Monday.AddDays(1);

    /// <summary>The world after the Tuesday, with the units moved on that day, as if the run of the tax had been then.</summary>
    private static async Task<FundTaxWorld> CreateAsync()
    {
        var world = await FundTaxWorld.AppliedAsync();
        await FundTaxDb.BookUnitsOnAsync(world.FundId, Next);
        await world.RunAsync(Next);
        return world;
    }

    [Test]
    public async Task TheTax_IsAWithholdingFlow_AndLowersNoReturn()
    {
        var world = await CreateAsync();

        async Task<(LegEffect, decimal?, decimal?, TransactionType)> FlowAsync(TaxHolder holder)
        {
            var flow = (await PerformanceDb.FlowsAsync(holder.AccountId, Next, Next)).ShouldHaveSingleItem();
            return (flow.Effect, flow.Quantity, flow.Amount, flow.Type);
        }

        (await FlowAsync(world.A)).ShouldBe((LegEffect.WithholdingTax, -165.4511m, -172.40m, TransactionType.UnitCancellation));
        (await FlowAsync(world.C)).ShouldBe((LegEffect.WithholdingTax, 40.3071m, 42m, TransactionType.UnitIssue));

        // R31: before their own tax, the three have the return of the unit: none on a day whose price did not move.
        foreach (var holder in new[] { world.A, world.B, world.C })
        {
            var item = await FundChargeHttp.GetAsync(world.Admin, $"/accounts/{holder.AccountId}/performance?from={Next:yyyy-MM-dd}&to={Next:yyyy-MM-dd}");
            item.GetProperty("timeWeighted").GetProperty("net").GetProperty("returnPercent").GetDecimal().ShouldBe(0m);
            var amounts = item.GetProperty("amounts");
            (FundTaxHttp.Number(amounts, "withholdingTax"), FundTaxHttp.Number(amounts, "moneyOut"), FundTaxHttp.Number(amounts, "moneyIn")).ShouldBe(
                holder == world.A ? (172.40m, 172.40m, 0m) : holder == world.B ? (0m, 0m, 9.87m) : (0m, 0m, 42m));
        }
    }

    [Test]
    public async Task TheStatement_SaysWhatTheUnitsWereFor()
    {
        var world = await CreateAsync();
        await StatementHttp.GrantAsync(world.Fund.Tenant.PublicId);

        async Task<string> StatementAsync(TaxHolder holder)
        {
            var id = await StatementHttp.QueueAsync(
                world.Admin, new { customerId = holder.Customer.PublicId, from = $"{Wednesday:yyyy-MM-dd}", to = $"{Next:yyyy-MM-dd}" });
            await FixedClockReportJob.ExecuteAsync(id, DateTimeOffset.UtcNow);
            var row = await PerformanceReportHttp.ReadExecutionAsync(id);
            row.Status.ShouldBe("Succeeded", row.ErrorMessage);
            return GenerateFundsUnderManagementReportTests.Text(
                await GenerateFundsUnderManagementReportTests.ReadFileAsync(world.Fund.Tenant.PublicId, id));
        }

        var a = await StatementAsync(world.A);
        a.ShouldContain("Units cancelled for tax");
        a.ShouldContain("quarter to 2021-12-31");
        a.ShouldContain("172.40");
        a.ShouldNotContain("Units redeemed");
        (await StatementAsync(world.C)).ShouldContain("Units issued for a tax credit");
    }
}
