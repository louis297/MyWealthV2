using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.Rebalances;

namespace MyWealthV2.Application.FunctionalTests.Orders;

/// <summary>Advice-assignments R21, R22: an order that names the advice record it comes from.</summary>
[Parallelizable]
public class PlaceOrderAdviceRecordTests : TestBase
{
    [Test]
    public async Task AnOrder_NamesAGivenRecord_OnTheItemAndTheList_AndAnotherNamesNone()
    {
        var world = await OrderWorld.CreateAsync();
        var record = await GivenAsync(world.Adviser, world.Customer.PublicId);

        var with = await CustodialHttp.ReadIdAsync(await OrderHttp.PostAsync(world.Adviser, Body(world, record)));
        var without = await world.PlaceAsync("Buy", 1m);

        var given = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var expected = $$"""{"id":"{{record}}","title":"{{AdviceHttp.Title}}","givenOn":"{{given}}"}""";
        AdviceRecordOf(await OrderHttp.GetAsync(world.TenantAdmin, with)).GetRawText().ShouldBe(expected);
        AdviceRecordOf(await OrderHttp.GetAsync(world.CustomerToken, with)).GetRawText().ShouldBe(expected);
        AdviceRecordOf(await OrderHttp.GetAsync(world.Adviser, without)).ValueKind.ShouldBe(JsonValueKind.Null);
        (await OrderHttp.ListAsync(world.Adviser)).ToDictionary(
                item => item.GetProperty("id").GetGuid(), item => AdviceRecordOf(item).GetRawText())
            .ShouldBe(new Dictionary<Guid, string> { [with] = expected, [without] = "null" }, ignoreOrder: true);
    }

    [Test]
    public async Task ARecordThatIsNotAGivenOneOfTheCustomer_IsRefusedInOneWay_AndNoOrderIsPlaced()
    {
        var world = await OrderWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var customer = world.Customer.PublicId;
        var withdrawn = await GivenAsync(world.TenantAdmin, customer);
        await AssignmentAdviceHttp.WithdrawAsync(world.TenantAdmin, customer, withdrawn);

        foreach (var record in new[]
                 {
                     Guid.NewGuid(),
                     await AdviceHttp.OpenAsync(world.TenantAdmin, customer, AdviceHttp.Body()),
                     withdrawn,
                     await GivenAsync(world.TenantAdmin, world.People.OtherCustomer.PublicId),
                     await GivenAsync(other.TenantAdmin.AccessToken, other.Customer.PublicId)
                 })
        {
            await AdviceHttp.ShouldBeRefusedAsync(
                await OrderHttp.PostAsync(world.Adviser, Body(world, record)),
                "AdviceRecordId",
                "AdviceRecordId must be a given advice record of the account's customer.");
        }

        (await OrderHttp.OrderCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task TheRecord_IsPartOfWhatTheIdempotencyKeyCovers()
    {
        var world = await OrderWorld.CreateAsync();
        var record = await GivenAsync(world.Adviser, world.Customer.PublicId);
        var another = await GivenAsync(world.Adviser, world.Customer.PublicId);
        var key = Guid.NewGuid();
        var id = await CustodialHttp.ReadIdAsync(await OrderHttp.PostAsync(world.Adviser, Body(world, record), key));

        var replay = await OrderHttp.PostAsync(world.Adviser, Body(world, record), key);
        replay.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CustodialHttp.ReadIdAsync(replay)).ShouldBe(id);

        (await OrderHttp.PostAsync(world.Adviser, Body(world, another), key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await OrderHttp.PostAsync(world.Adviser, Body(world, null), key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await OrderHttp.OrderCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task ARecordWithdrawnSince_StaysOnTheOrderForTheFirm_AndIsNullForTheCustomer()
    {
        var world = await OrderWorld.CreateAsync();
        var record = await GivenAsync(world.Adviser, world.Customer.PublicId);
        var id = await CustodialHttp.ReadIdAsync(await OrderHttp.PostAsync(world.Adviser, Body(world, record)));
        await AssignmentAdviceHttp.WithdrawAsync(world.Adviser, world.Customer.PublicId, record);

        AdviceRecordOf(await OrderHttp.GetAsync(world.Adviser, id)).GetProperty("id").GetGuid().ShouldBe(record);
        AdviceRecordOf(await OrderHttp.GetAsync(world.CustomerToken, id)).ValueKind.ShouldBe(JsonValueKind.Null);
        AdviceRecordOf((await OrderHttp.ListAsync(world.CustomerToken)).ShouldHaveSingleItem()).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AnOrderOfARebalance_NamesNoRecord()
    {
        var world = await RebalanceWorld.CreateAsync();
        var (_, rebalance) = await world.ProposeAsync();
        await RebalanceHttp.ConfirmedAsync(world.Adviser, rebalance);

        var orders = await OrderHttp.ListAsync(world.Adviser);

        orders.ShouldNotBeEmpty();
        orders.Select(item => AdviceRecordOf(item).ValueKind).ShouldAllBe(kind => kind == JsonValueKind.Null);
    }

    private static JsonElement AdviceRecordOf(JsonElement order)
    {
        order.TryGetProperty("adviceRecord", out var record).ShouldBeTrue("The order has no adviceRecord.");
        return record;
    }

    private static Dictionary<string, object?> Body(OrderWorld world, Guid? record)
    {
        var body = OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 1m);
        if (record is not null)
        {
            body["adviceRecordId"] = record;
        }

        return body;
    }

    /// <summary>A given record with other advice and no recommendation.</summary>
    private static async Task<Guid> GivenAsync(string accessToken, Guid customerId)
    {
        var record = await AdviceHttp.OpenAsync(accessToken, customerId, AdviceHttp.Body());
        await AdviceHttp.GiveAsync(accessToken, customerId, record, DateTime.UtcNow.ToString("yyyy-MM-dd"));
        return record;
    }
}
