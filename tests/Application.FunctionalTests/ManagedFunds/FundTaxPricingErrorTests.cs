using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Reports.CustomerPricingErrorNotice;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R33 (docs/features/fund-tax.md): the units that tax moved at a wrong price are in the pricing error of the day.
/// The Monday is priced at 1.0420 where 1.0300 is right.</summary>
[Parallelizable]
public class FundTaxPricingErrorTests : TestBase
{
    [Test]
    public async Task TheTaxOfADay_IsInItsPricingError()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var quarter = (await world.QuartersAsync()).ShouldHaveSingleItem();

        var id = await RecordAsync(world.Admin, world.FundId, Body(null, (Monday, 824_000m)));

        var deals = (await ReadAsync(world.Admin, Path(world.FundId, id, "deals"))).GetProperty("items").EnumerateArray().ToList();
        deals.Select(deal => (
                FundHttp.Text(deal, "kind"), FundHttp.Text(deal, "customerName"), Number(deal, "units"), Number(deal, "correctUnits"),
                Number(deal, "amount"), Number(deal, "unitsShort"), Number(deal, "loss")))
            .ShouldBe(
            [
                ("TaxCancellation", "Ned North", 165.4511m, 167.3787m, 172.40m, -1.9276m, -1.99m),
                ("TaxIssue", "Olga Other", 9.4721m, 9.5825m, 9.87m, 0.1104m, 0.11m), ("TaxIssue", "Cara Holder", 40.3071m, 40.7766m, 42m, 0.4695m, 0.48m)
            ]);
        deals.ShouldAllBe(deal => deal.GetProperty("dealingInstructionId").ValueKind == JsonValueKind.Null
                                  && deal.GetProperty("form").ValueKind == JsonValueKind.Null);
        deals.Select(deal => deal.GetProperty("fundTaxLineId").GetGuid())
            .ShouldBe(new[] { world.A, world.B, world.C }.Select(holder => quarter.Lines.Single(line => line.AccountId == holder.Account).PublicId));
        Number(await ItemAsync(world.Admin, world.FundId, id), "dealCount").ShouldBe(3);

        // The notice of Cara reads the same deal, with the words of the tax.
        await DecideAsync(world.Fund, id);
        await world.RunAsync(Monday.AddDays(1));
        var line = await PricingErrorDb.LineAsync(id, world.C.AccountId);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var reader = new PricingErrorNoticeSourceReader(
            scope.ServiceProvider.GetRequiredService<IApplicationDbContext>(), scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>());
        var sources = await reader.ReadAsync(
            world.Fund.Tenant.Id, new PricingErrorNoticeSnapshot(world.C.Customer.PublicId, id, line.PublicId), CancellationToken.None);
        var read = sources.ShouldNotBeNull().Deals.ShouldHaveSingleItem();
        (read.DealKind, read.Kind, read.Form, read.Units, read.CorrectUnits, read.Amount)
            .ShouldBe((PricingErrorDealKind.TaxIssue, null, null, 40.3071m, 40.7766m, 42m));
    }
}
