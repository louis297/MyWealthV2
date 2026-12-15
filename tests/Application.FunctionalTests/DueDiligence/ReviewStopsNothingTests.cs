using System.Net;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R8: a record that is due for review stops nothing. Each flow works for a Customer whose
/// record is due as for another, and the record reads <c>Approved</c>.</summary>
[Parallelizable]
public class ReviewStopsNothingTests : TestBase
{
    private static async Task MakeDueAsync(string tenantAdminToken, Guid customerId)
    {
        await ReviewHttp.RaiseAsync(tenantAdminToken, customerId, "The customer sold their business.");
        await ReviewHttp.AddAsync(customerId, ReviewHttp.RatingNotOnList());
    }

    [Test]
    public async Task ACustodialAccount_Opens_AndTheRecordReadsApproved()
    {
        var world = await OrderWorld.CreateAsync(funding: 0m);
        await MakeDueAsync(world.TenantAdmin, world.Customer.PublicId);

        await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.Customer.PublicId);

        var record = await DueDiligenceHttp.GetAsync(world.TenantAdmin, world.Customer.PublicId);
        record.GetProperty("status").GetString().ShouldBe("Approved");
        record.GetProperty("change").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        record.GetProperty("review").GetProperty("due").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AReceipt_IsMatched()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await MakeDueAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var line = await world.ReceiveAsync(500m, world.DepositReference);

        line.Status.ShouldBe(BankStatementLineStatus.Matched);
        (await world.CashBalanceAsync()).ShouldBe(500m);
    }

    [Test]
    public async Task ABuyOrder_IsPlaced()
    {
        var world = await OrderWorld.CreateAsync();
        await MakeDueAsync(world.TenantAdmin, world.Customer.PublicId);

        var buy = await OrderHttp.PostAsync(world.Adviser, OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 5m));

        buy.StatusCode.ShouldBe(HttpStatusCode.Created, await buy.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AWithdrawal_IsRequestedAndApproved()
    {
        var world = await OrderWorld.CreateAsync();
        await MakeDueAsync(world.TenantAdmin, world.Customer.PublicId);

        var payout = await CustodialHttp.WithdrawAsync(world.AccountId, 100m);

        payout.StatusCode.ShouldBe(HttpStatusCode.Created, await payout.Content.ReadAsStringAsync());
    }
}
