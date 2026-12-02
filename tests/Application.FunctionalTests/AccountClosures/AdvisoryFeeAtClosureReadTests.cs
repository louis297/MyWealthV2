using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using static MyWealthV2.Application.FunctionalTests.AccountClosures.ClosureFeeWorld;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>Advisory-fee-at-closure R14, R15, R17: the closure item with the advisory fee it collected and waived, the
/// run item of the fee step with its Account, and a charge a closure waived.</summary>
[Parallelizable]
public class AdvisoryFeeAtClosureReadTests : TestBase
{
    /// <summary>1,000.00 of cash and 1 April to 18 May accrued on 1,000.00 at the request: a fee of 1.32.</summary>
    private static async Task<(WithdrawalWorld World, Guid Closure)> ClosedAsync()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 1_000m);
        await StoreAsync(world.AccountId, On(4, 1), On(5, 18), 1_000m);
        await SetValuedThroughAsync(world.AccountId, On(5, 18));
        return (world, await CloseAsync(world));
    }

    [Test]
    public async Task TheClosureItem_HasTheAdvisoryFeeCollectedAndWaived_ForEveryReaderTheCustomerIncluded()
    {
        var (world, closure) = await ClosedAsync();

        foreach (var token in new[] { world.TenantAdmin, world.Adviser, world.CustomerToken })
        {
            var item = await AccountClosureHttp.GetAsync(token, world.AccountId, closure);
            item.EnumerateObject().Select(property => property.Name).ShouldBe([
                "id", "accountId", "customerId", "status", "cancelReason", "memo", "requestedBy", "requestedAt", "currency",
                "cashBalanceAtRequest", "advisoryFeeCollected", "advisoryFeeWaived", "payoutAmount", "nominatedBankAccount",
                "withdrawalId", "writeOffAmount", "writeOffTransactionId", "completedAt", "endedAt"
            ]);
            (item.GetProperty("cashBalanceAtRequest").GetDecimal(), item.GetProperty("advisoryFeeCollected").GetDecimal(),
                    item.GetProperty("advisoryFeeWaived").GetDecimal(), item.GetProperty("payoutAmount").GetDecimal())
                .ShouldBe((998.68m, 1.32m, 0m, 998.68m));
        }

        var listed = await AccountClosureHttp.Send(HttpMethod.Get, AccountClosureHttp.Path(world.AccountId), world.TenantAdmin);
        using var list = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
        list.RootElement.GetProperty("items")[0].GetProperty("advisoryFeeCollected").GetDecimal().ShouldBe(1.32m);
    }

    [Test]
    public async Task AClosureBeforeTheFeeStep_ReadsZeroForBoth()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 0m);
        await InsertCompletedClosureAsync(world.AccountId, On(4, 12));

        var id = (await AccountClosureHttp.ListIdsAsync(world.TenantAdmin, world.AccountId)).Single();
        var item = await AccountClosureHttp.GetAsync(world.TenantAdmin, world.AccountId, id);

        (item.GetProperty("advisoryFeeCollected").GetDecimal(), item.GetProperty("advisoryFeeWaived").GetDecimal()).ShouldBe((0m, 0m));
    }

    /// <summary>§1.1 H: the closure item and the charge item of §8.1 after a TenantAdmin waived 40.84.</summary>
    [Test]
    public async Task AClosureThatWaived_ReadsTheWaivedAmount_AndItsChargeReadsTheWaiver()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 3m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(4, 30), 0m);
        await StoreAsync(account, On(5, 1), On(5, 16), 100_003m);
        await StoreAsync(account, On(5, 17), On(5, 18), 3m);
        await SetValuedThroughAsync(account, On(5, 18));
        var body = AccountClosureHttp.Body(world.NominatedBankAccountId);
        body["waiveAdvisoryFee"] = true;
        var closure = await Custody.CustodialHttp.ReadIdAsync(await AccountClosureHttp.PostAsync(world.TenantAdmin, account, body));

        var item = await AccountClosureHttp.GetAsync(world.TenantAdmin, account, closure);
        (item.GetProperty("status").GetString(), item.GetProperty("cashBalanceAtRequest").GetDecimal(),
                item.GetProperty("advisoryFeeCollected").GetDecimal(), item.GetProperty("advisoryFeeWaived").GetDecimal(),
                item.GetProperty("payoutAmount").GetDecimal())
            .ShouldBe(("Completed", 0m, 3.00m, 40.84m, 0m));
        item.GetProperty("withdrawalId").ValueKind.ShouldBe(JsonValueKind.Null);

        var charges = await AdvisoryFeeHttp.GetAsync(world.TenantAdmin, $"/accounts/{account}/advisory-fee-charges");
        var charge = charges.GetProperty("items")[0];
        (charge.GetProperty("collectedAmount").GetDecimal(), charge.GetProperty("waivedAmount").GetDecimal(),
            charge.GetProperty("unpaidAmount").GetDecimal()).ShouldBe((3.00m, 40.84m, 0m));
        charge.GetProperty("waiver").GetProperty("note").GetString().ShouldBe("Not collected when the account was closed.");
        charge.GetProperty("waiver").GetProperty("amount").GetDecimal().ShouldBe(40.84m);
    }

    /// <summary>R15: the run item of the fee step names the Account; its billing date is its through date; the trigger
    /// filter knows AccountClosure; a daily run names no Account.</summary>
    [Test]
    public async Task TheRunOfTheFeeStep_NamesTheAccount_AndTheFilterFindsIt()
    {
        var (world, _) = await ClosedAsync();
        var daily = (await RunAsync(world.Tenant.Id, On(5, 18))).PublicId;
        var run = (await ClosureRunsAsync(world.Tenant.Id)).Single().PublicId;

        var item = await AdvisoryFeeHttp.GetAsync(world.TenantAdmin, $"{AdvisoryFeeHttp.Runs}/{run}");
        item.EnumerateObject().Select(property => property.Name).ShouldBe([
            "id", "throughDate", "billingDate", "trigger", "ranBy", "accountId", "startedAt", "completedAt", "accountsProcessed",
            "accountsFailed", "daysAccrued", "daysIncomplete", "chargesCreated", "collectionsPosted", "totals"
        ]);
        item.GetProperty("trigger").GetString().ShouldBe("AccountClosure");
        item.GetProperty("accountId").GetString().ShouldBe(world.AccountId.ToString());
        item.GetProperty("ranBy").GetProperty("id").GetGuid().ShouldBe(world.People.Adviser.PublicId);
        var through = ValuationRunDb.LastFinalDay.ToString("yyyy-MM-dd");
        (item.GetProperty("throughDate").GetString(), item.GetProperty("billingDate").GetString()).ShouldBe((through, through));
        var total = item.GetProperty("totals").EnumerateArray().Single();
        (total.GetProperty("currency").GetString(), total.GetProperty("daysAccrued").GetInt32(), total.GetProperty("chargedAmount").GetDecimal(),
            total.GetProperty("collectedAmount").GetDecimal()).ShouldBe(("USD", 48, 1.32m, 1.32m));

        var filtered = await AdvisoryFeeHttp.GetAsync(world.TenantAdmin, $"{AdvisoryFeeHttp.Runs}?trigger=AccountClosure");
        filtered.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).ShouldBe([run]);
        var dailyItem = await AdvisoryFeeHttp.GetAsync(world.TenantAdmin, $"{AdvisoryFeeHttp.Runs}/{daily}");
        dailyItem.GetProperty("accountId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheRunOfTheFeeStep_OfAnotherTenant_Is404()
    {
        var (world, _) = await ClosedAsync();
        var run = (await ClosureRunsAsync(world.Tenant.Id)).Single().PublicId;
        var other = await NominatedBankAccounts.NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        var response = await AdvisoryFeeHttp.Send(HttpMethod.Get, $"{AdvisoryFeeHttp.Runs}/{run}", other.TenantAdmin.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
