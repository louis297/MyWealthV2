using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R1, R41 to R43 and R45 (docs/features/fund-dealing.md): the list and the item of the instructions, the
/// funds that can be dealt in, and what the fund and its register show of dealing.</summary>
[Parallelizable]
public class DealingInstructionReadTests : TestBase
{
    private static readonly string[] ListFields =
    [
        "id", "kind", "status", "managedFundId", "managedFundName", "symbol", "accountId", "accountName", "customerId", "customerName", "currency",
        "form", "requestedAmount", "requestedUnits", "pricingDay", "cutOffAt", "units", "price", "amount", "enteredAt", "settled",
        "rejectedReason", "documents"
    ];

    [Test]
    public async Task TheItem_HasWhatWasEntered_AndACustomerReadsNoneOfTheInternalFields()
    {
        var world = await DealingWorld.CreateAsync();
        var body = world.Application(1_000m);
        body["memo"] = "Agreed at the review";
        var id = await DealingHttp.EnterAsync(world.Adviser, body);

        var item = await DealingHttp.GetAsync(world.Admin, id);

        item.EnumerateObject().Select(field => field.Name).ShouldBe(
            [
                .. ListFields, "firstPricingDay", "canCancel", "enteredBy", "memo", "allUnits", "dealtAt", "transactionId",
                "dealingSettlementId", "cancelledBy", "cancelledAt", "rowVersion"
            ],
            ignoreOrder: true);
        var customer = world.Fund.People.Customer;
        (Text(item, "kind"), Text(item, "status"), Text(item, "managedFundName"), Text(item, "symbol"), Text(item, "accountName"), Text(item, "customerName"))
            .ShouldBe(("Application", "Waiting", "North Balanced Fund", "NBF", "Cash", customer.Name));
        (item.GetProperty("managedFundId").GetGuid(), item.GetProperty("accountId").GetGuid(), item.GetProperty("customerId").GetGuid())
            .ShouldBe((world.FundId, world.CashId, customer.PublicId));
        (Text(item, "currency"), Text(item, "form"), item.GetProperty("requestedAmount").GetDecimal()).ShouldBe(("NZD", null, 1_000m));
        var (day, cutOffAt) = DealingHttp.NextPricingDay(item.GetProperty("enteredAt").GetDateTimeOffset());
        (Text(item, "pricingDay"), Text(item, "firstPricingDay"), item.GetProperty("cutOffAt").GetDateTimeOffset(), item.GetProperty("canCancel").GetBoolean())
            .ShouldBe(($"{day:yyyy-MM-dd}", $"{day:yyyy-MM-dd}", cutOffAt, true));
        var adviser = world.Fund.People.Adviser;
        (item.GetProperty("enteredBy").GetProperty("id").GetGuid(), item.GetProperty("enteredBy").GetProperty("name").GetString(), Text(item, "memo"))
            .ShouldBe((adviser.PublicId, adviser.Name, "Agreed at the review"));
        ShouldBeNull(item, "requestedUnits", "units", "price", "amount", "dealtAt", "transactionId", "dealingSettlementId", "rejectedReason", "cancelledBy", "cancelledAt");
        (item.GetProperty("settled").GetBoolean(), item.GetProperty("allUnits").GetBoolean()).ShouldBe((false, false));

        (await DealingHttp.CancelAsync(world.Admin, id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cancelled = await DealingHttp.GetAsync(world.Adviser, id);
        (Text(cancelled, "status"), cancelled.GetProperty("canCancel").GetBoolean(), Text(cancelled.GetProperty("cancelledBy"), "name"))
            .ShouldBe(("Cancelled", false, "Tess Admin"));
        var own = await DealingHttp.GetAsync(world.Customer, id);
        ShouldBeNull(own, "memo", "enteredBy", "cancelledBy", "dealingSettlementId");
        own.GetProperty("cancelledAt").GetDateTimeOffset().ShouldBe(cancelled.GetProperty("cancelledAt").GetDateTimeOffset());
    }

    [Test]
    public async Task CanCancel_EndsWithTheCutOff()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingHttp.EnterAsync(world.Adviser, world.Redemption("Amount", 10m));
        (await DealingHttp.GetAsync(world.Adviser, id)).GetProperty("canCancel").GetBoolean().ShouldBeTrue();
        await DealingHttp.PassCutOffAsync(id);

        var item = await DealingHttp.GetAsync(world.Adviser, id);

        (Text(item, "status"), Text(item, "form"), item.GetProperty("canCancel").GetBoolean()).ShouldBe(("Waiting", "Amount", false));
    }

    [Test]
    public async Task TheList_IsNewestFirst_InPages_AndFiltered()
    {
        var world = await DealingWorld.CreateAsync();
        var dealt = (await DealingHttp.IdsAsync(world.Admin)).Single();
        var application = await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));
        var redemption = await DealingHttp.EnterAsync(world.Adviser, world.Redemption("All"));
        var cancelled = await DealingHttp.EnterAsync(world.Adviser, world.Application(20m));
        (await DealingHttp.CancelAsync(world.Adviser, cancelled)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var all = await DealingHttp.ListAsync(world.Admin);
        all.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([cancelled, redemption, application, dealt]);
        all.GetProperty("items")[0].EnumerateObject().Select(field => field.Name).ShouldBe(ListFields);
        var page = await DealingHttp.ListAsync(world.Admin, "?page=2&pageSize=3");
        (page.GetProperty("totalCount").GetInt32(), page.GetProperty("items")[0].GetProperty("id").GetGuid()).ShouldBe((4, dealt));

        foreach (var (query, expected) in new (string, Guid[])[]
                 {
                     ($"?accountId={world.CashId}", [cancelled, application]),
                     ($"?accountId={Guid.NewGuid()}", []),
                     ($"?customerId={world.Fund.People.Customer.PublicId}", [cancelled, redemption, application, dealt]),
                     ($"?customerId={world.Fund.People.OtherCustomer.PublicId}", []),
                     ($"?managedFundId={world.FundId}", [cancelled, redemption, application, dealt]),
                     ($"?managedFundId={Guid.NewGuid()}", []),
                     ("?kind=redemption", [redemption]),
                     ("?status=waiting,Cancelled", [cancelled, redemption, application]),
                     ($"?pricingDay={FundUnitWorld.Monday:yyyy-MM-dd}", [dealt]),
                     ($"?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}", [cancelled, redemption, application, dealt]),
                     ($"?to={today.AddDays(-1):yyyy-MM-dd}", []),
                     ($"?from={today.AddDays(1):yyyy-MM-dd}", [])
                 })
        {
            (await DealingHttp.IdsAsync(world.Admin, query)).ShouldBe(expected, ignoreOrder: false, query);
        }

        foreach (var (query, field) in new[]
                 {
                     ("?status=Waiting,Open", "Status"), ("?kind=Switch", "Kind"), ("?pricingDay=15-02-2027", "PricingDay"), ("?from=x", "From"),
                     ("?to=x", "To"), ("?from=2027-02-02&to=2027-02-01", "From"), ("?pageSize=101", "PageSize"), ("?page=0", "Page"),
                     ($"?tenantId={world.Fund.Tenant.PublicId}", "TenantId")
                 })
        {
            (await CustodialHttp.ErrorsAsync(await TenantHttp.Send(HttpMethod.Get, DealingHttp.Path + query, world.Admin))).Keys.ShouldBe([field], ignoreOrder: false, query);
        }
    }

    /// <summary>R41: whether the money has moved and why nothing was dealt, as the item says them (adviser-portal-fund-dealing
    /// S2).</summary>
    [Test]
    public async Task TheList_SaysWhetherTheMoneyMoved_AndWhyOneWasRejected()
    {
        var world = await DealingWorld.CreateAsync(new { unitDecimals = 0 });
        var dealt = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, FundUnitWorld.Day(1));
        var rejected = await DealingDb.ApplyAsync(world.FundId, world.CashId, 0.50m, FundUnitWorld.Day(1));
        var waiting = await DealingDb.ApplyAsync(world.FundId, world.CashId, 10m, FundUnitWorld.Day(2));
        await world.Units.RunAsync(1);

        foreach (var (id, reason) in new[] { (dealt, null), (rejected, "NoUnits"), (waiting, null) })
        {
            foreach (var token in new[] { world.Adviser, world.Customer })
            {
                var item = await DealingHttp.GetAsync(token, id);
                var listed = (await DealingHttp.ListAsync(token)).GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == id);
                listed.EnumerateObject().Select(field => field.Name).ShouldBe(ListFields);
                (listed.GetProperty("settled").GetBoolean(), Text(listed, "rejectedReason")).ShouldBe((false, reason));
                foreach (var field in new[] { "status", "settled", "rejectedReason", "documents" })
                {
                    listed.GetProperty(field).GetRawText().ShouldBe(item.GetProperty(field).GetRawText(), field);
                }
            }
        }
    }

    /// <summary>R1: as the Accounts the caller reads; anything else is an empty page or not found.</summary>
    [Test]
    public async Task EachCaller_ReadsTheInstructionsOfTheirAccounts()
    {
        var world = await DealingWorld.CreateAsync();
        var other = await DealingWorld.CreateAsync(name: "South Advisory", code: "south-advisory");
        var foreign = await DealingHttp.EnterAsync(other.Adviser, other.Application(10m));
        var olga = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Fund.People.OtherCustomer.PublicId, "Olga", "NZD");
        await FundAccountHttp.AddCashAsync(olga, 100m);
        var hers = await DealingHttp.EnterAsync(world.Admin, world.Application(10m, olga));
        var his = await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));

        foreach (var token in new[] { world.Admin, world.Fund.Officer })
        {
            (await DealingHttp.IdsAsync(token, "?status=Waiting")).ShouldBe([his, hers]);
        }

        foreach (var token in new[] { world.Adviser, world.Customer })
        {
            (await DealingHttp.IdsAsync(token, "?status=Waiting")).ShouldBe([his]);
            (await DealingHttp.IdsAsync(token, $"?accountId={olga}")).ShouldBeEmpty();
            (await TenantHttp.Send(HttpMethod.Get, $"{DealingHttp.Path}/{hers}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await DealingHttp.IdsAsync(world.Fund.People.OtherCustomerToken.AccessToken)).ShouldBe([hers]);
        foreach (var id in new[] { foreign, Guid.NewGuid() })
        {
            (await TenantHttp.Send(HttpMethod.Get, $"{DealingHttp.Path}/{id}", world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await DealingHttp.IdsAsync(world.Admin, $"?managedFundId={other.FundId}")).ShouldBeEmpty();
    }

    /// <summary>R43: what an Adviser and a Customer read of a fund; the routes of the fund stay closed to both.</summary>
    [Test]
    public async Task TheFundsToDealIn_AreOpen_WithAUnit_AndNamedInOrder()
    {
        var world = await DealingWorld.CreateAsync(new { cutOffTime = "03:15", minimumApplicationAmount = 100m, minimumHoldingUnits = 5m });
        await DealingWorld.CreateAsync(name: "South Advisory", code: "south-advisory");
        var alpha = await FundHttp.OpenAsync(world.Admin, "Alpha Fund");
        await FundUnitHttp.SetUpAsync(world.Admin, alpha, new { symbol = "ALP", unitDecimals = 3 });
        await FundHttp.OpenAsync(world.Admin, "Fund with no unit");
        var closed = await FundHttp.OpenAsync(world.Admin, "Closed fund");
        await FundUnitHttp.SetUpAsync(world.Admin, closed, new { symbol = "CLO" });
        (await FundHttp.SetOpenAsync(world.Admin, closed, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var token in new[] { world.Adviser, world.Customer, world.Admin, world.Fund.Officer })
        {
            var funds = await DealingHttp.FundsAsync(token);

            funds.Select(fund => Text(fund, "name")).ShouldBe(["Alpha Fund", "North Balanced Fund"]);
            var fund = funds[1];
            fund.EnumerateObject().Select(field => field.Name).ShouldBe(
            [
                "managedFundId", "name", "baseCurrency", "instrumentId", "symbol", "lastPrice", "heldDate", "nextPricingDay", "nextCutOffAt",
                "cutOffTime", "minimumApplicationAmount", "minimumHoldingUnits", "priceDecimals", "unitDecimals", "latestFundUpdate"
            ]);
            (fund.GetProperty("managedFundId").GetGuid(), Text(fund, "baseCurrency"), Text(fund, "symbol")).ShouldBe((world.FundId, "NZD", "NBF"));
            (Text(fund.GetProperty("lastPrice"), "date"), fund.GetProperty("lastPrice").GetProperty("price").GetDecimal(), Text(fund, "heldDate"))
                .ShouldBe(($"{FundUnitWorld.Monday:yyyy-MM-dd}", 1m, null));
            (Text(fund, "cutOffTime"), fund.GetProperty("minimumApplicationAmount").GetDecimal(), fund.GetProperty("minimumHoldingUnits").GetDecimal())
                .ShouldBe(("03:15", 100m, 5m));
            funds[0].GetProperty("lastPrice").ValueKind.ShouldBe(JsonValueKind.Null);
            // Alpha starts in 40 days: its first pricing day is on or after its start.
            Text(funds[0], "nextPricingDay").ShouldBe($"{DealingHttp.NextPricingDay(FundValuationDb.At(FundHttp.StartDate, 0)).Day:yyyy-MM-dd}");
            (await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}/{world.FundId}", token)).StatusCode.ShouldBe(
                token == world.Adviser || token == world.Customer ? HttpStatusCode.Forbidden : HttpStatusCode.OK);
        }

        var entered = await DealingHttp.GetAsync(world.Adviser, await DealingHttp.EnterAsync(world.Adviser, world.Application(100m)));
        (Text(entered, "pricingDay"), entered.GetProperty("cutOffAt").GetDateTimeOffset()).ShouldBe(await NextAsync(world));
        (await CustodialHttp.ErrorsAsync(
                await TenantHttp.Send(HttpMethod.Get, $"{DealingHttp.FundsPath}?tenantId={world.Fund.Tenant.PublicId}", world.Adviser)))
            .Keys.ShouldBe(["TenantId"]);
    }

    /// <summary>R45: the unit of the fund item, and the lines of the register.</summary>
    [Test]
    public async Task TheFundItem_CountsWhatWaits_AndALineSaysWhereItCameFrom()
    {
        var world = await DealingWorld.CreateAsync();
        var dealt = (await DealingHttp.IdsAsync(world.Admin)).Single();
        await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));
        await DealingHttp.EnterAsync(world.Adviser, world.Redemption("All"));

        var unit = (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("unit");
        var listed = (await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, FundHttp.Path, world.Admin), HttpStatusCode.OK))
            .GetProperty("items")[0].GetProperty("unit");
        var line = (await FundHttp.JsonAsync(
                await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}/{world.FundId}/unit-register/lines", world.Admin), HttpStatusCode.OK))
            .GetProperty("items").EnumerateArray().Single();

        foreach (var item in new[] { unit, listed })
        {
            item.GetProperty("waitingInstructions").GetInt32().ShouldBe(2);
            item.TryGetProperty("dealtThrough", out _).ShouldBeTrue();
        }

        (Text(line, "reason"), line.GetProperty("dealingInstructionId").GetGuid()).ShouldBe(("Application", dealt));
        line.GetProperty("transactionId").GetGuid().ShouldBe((await DealingHttp.GetAsync(world.Admin, dealt)).GetProperty("transactionId").GetGuid());
    }

    private static async Task<(string? Day, DateTimeOffset CutOffAt)> NextAsync(DealingWorld world)
    {
        var fund = (await DealingHttp.FundsAsync(world.Adviser)).Single(item => Text(item, "symbol") == "NBF");
        return (Text(fund, "nextPricingDay"), fund.GetProperty("nextCutOffAt").GetDateTimeOffset());
    }

    private static string? Text(JsonElement item, string field) => FundHttp.Text(item, field);

    private static void ShouldBeNull(JsonElement item, params string[] fields)
    {
        foreach (var field in fields)
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }
    }
}
