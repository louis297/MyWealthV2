using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-tax-statements R45 (docs/features/fund-tax-statements.md): who told the firm their rate in this tax year, and whose IRD
/// number is stored.</summary>
[Parallelizable]
public class UnitHolderTaxDetailsTests : TestBase
{
    [Test]
    public async Task TheUnitHolders_SayWhoToldTheirRateThisYear_AndWhoseNumberIsStored()
    {
        var world = await FundTaxWorld.LaunchAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var firstDay = new DateOnly(today.Month >= 4 ? today.Year : today.Year - 1, 4, 1);
        await FundTaxDb.NotifyAsync(world.A.Customer, 28m, firstDay);
        await FundTaxDb.NotifyAsync(world.B.Customer, 17.5m, firstDay.AddDays(-1));
        // The same rate again counts: it is how the firm records that a Customer confirmed it.
        await FundTaxDb.NotifyAsync(world.C.Customer, 10.5m, firstDay.AddDays(-400));
        await FundTaxDb.NotifyAsync(world.C.Customer, 10.5m, today);
        await FundTaxDb.SaveProfileAsync(world.D.Customer, irdNumberHeld: false);
        await FundTaxDb.StoreIrdNumberAsync(world.A.Customer, "35901981");
        var path = $"{FundHttp.Path}/{world.FundId}/unit-holder-tax-details";

        var items = Items(await FundChargeHttp.GetAsync(world.Admin, path));

        Fields(items[0])[^3..].ShouldBe(["rateNotifiedInTaxYear", "rateLastNotifiedOn", "irdNumberStored"]);

        (string, bool, string?, bool, bool) Of(TaxHolder holder)
        {
            var item = items.Single(row => row.GetProperty("accountId").GetGuid() == holder.AccountId);
            return (FundHttp.Text(item, "accountName")!, item.GetProperty("rateNotifiedInTaxYear").GetBoolean(), FundHttp.Text(item, "rateLastNotifiedOn"),
                item.GetProperty("irdNumberHeld").GetBoolean(), item.GetProperty("irdNumberStored").GetBoolean());
        }

        string Day(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        world.Holders.Select(Of).ShouldBe(
        [
            ("A NZD", true, Day(firstDay), true, true), ("B NZD", false, Day(firstDay.AddDays(-1)), true, false), ("C NZD", true, Day(today), true, false),
            ("D NZD", false, null, false, false), ("E NZD", false, null, true, false)
        ]);

        async Task ShouldListAsync(string query, params string[] accounts)
        {
            var page = await FundChargeHttp.GetAsync(world.Admin, path + query);
            Items(page).Select(item => FundHttp.Text(item, "accountName")).ShouldBe(accounts, ignoreOrder: true, query);
            page.GetProperty("totalCount").GetInt32().ShouldBe(accounts.Length, query);
        }

        await ShouldListAsync("?rateNotifiedInTaxYear=true", "A NZD", "C NZD");
        await ShouldListAsync("?rateNotifiedInTaxYear=false", "B NZD", "D NZD", "E NZD");
        await ShouldListAsync("?irdNumberHeld=false", "D NZD");
        await ShouldListAsync("?irdNumberHeld=true&irdNumberStored=false", "B NZD", "C NZD", "E NZD");
        await ShouldListAsync("?irdNumberStored=true", "A NZD");
        await ShouldListAsync("?irdNumberStored=true&rateNotifiedInTaxYear=false");
        foreach (var (name, field) in new[]
                 {
                     ("rateNotifiedInTaxYear", "RateNotifiedInTaxYear"), ("irdNumberHeld", "IrdNumberHeld"), ("irdNumberStored", "IrdNumberStored")
                 })
        {
            var response = await TenantHttp.Send(HttpMethod.Get, $"{path}?{name}=yes", world.Admin);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, name);
            var errors = await CustodialHttp.ErrorsAsync(response);
            errors.Keys.ShouldBe([field]);
            errors[field].ShouldBe([$"{field} must be true or false."]);
        }
    }
}
