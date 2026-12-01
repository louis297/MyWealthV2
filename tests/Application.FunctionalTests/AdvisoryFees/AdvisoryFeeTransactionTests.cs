using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R12, R14, R29, R30: the <c>Fee</c> Transaction as it is read, refused by hand and
/// not reversed by hand, and the run item with its counts and totals.</summary>
[Parallelizable]
public class AdvisoryFeeTransactionTests : TestBase
{
    /// <summary>§1.1 A after the run of Sunday 2 May.</summary>
    private static async Task<(CollectionWorld World, Guid Account)> SundayAsync()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 400.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        await ValueAsync(account, On(4, 1), On(4, 30), 800_000m);
        await AccrueAsync(account, On(4, 30));
        return (world, account);
    }

    /// <summary>R29: the Transaction item of §8.1, the Customer included, and the type filter.</summary>
    [Test]
    public async Task TheFeeTransaction_HasTheItemOfSection81()
    {
        var (world, account) = await SundayAsync();
        var charge = (await ChargesAsync(account)).Single();
        var fee = (await FeesAsync(account)).Single();

        foreach (var token in new[] { world.Nominated.TenantAdmin.AccessToken, world.Nominated.CustomerToken.AccessToken })
        {
            var item = await GetAsync(token, $"/transactions/{fee.TransactionId}");
            item.GetProperty("type").GetString().ShouldBe("Fee");
            item.GetProperty("memo").GetString().ShouldBe("Advisory fee");
            item.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
            item.GetProperty("source").GetProperty("kind").GetString().ShouldBe("AdvisoryFeeRun");
            item.GetProperty("source").GetProperty("id").GetGuid().ShouldBe(fee.SourceId!.Value);
            item.GetProperty("security").GetArrayLength().ShouldBe(0);
            var leg = item.GetProperty("cash").EnumerateArray().ShouldHaveSingleItem();
            leg.GetProperty("accountId").GetGuid().ShouldBe(account);
            leg.GetProperty("role").GetString().ShouldBe("Fee");
            leg.GetProperty("amount").GetDecimal().ShouldBe(-400.00m);
            leg.GetProperty("currency").GetString().ShouldBe("NZD");
            var detail = leg.GetProperty("fee");
            detail.GetProperty("kind").GetString().ShouldBe("Advisory");
            detail.GetProperty("scheduleId").ValueKind.ShouldBe(JsonValueKind.Null);
            detail.GetProperty("chargeId").GetGuid().ShouldBe(charge.PublicId);
            detail.GetProperty("basisAmount").GetDecimal().ShouldBe(800_000m);
            detail.GetProperty("amount").GetDecimal().ShouldBe(400.00m);
            detail.GetProperty("currency").GetString().ShouldBe("NZD");
            var advisoryFee = item.GetProperty("advisoryFee");
            advisoryFee.GetProperty("chargeId").GetGuid().ShouldBe(charge.PublicId);
            advisoryFee.GetProperty("periodFrom").GetString().ShouldBe("2021-04-01");
            advisoryFee.GetProperty("periodTo").GetString().ShouldBe("2021-04-30");
            advisoryFee.GetProperty("days").GetInt32().ShouldBe(30);
            advisoryFee.GetProperty("chargeAmount").GetDecimal().ShouldBe(595.89m);
            item.GetProperty("interest").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        var deposits = await GetAsync(world.Nominated.TenantAdmin.AccessToken, $"/transactions?accountId={account}&type=TransferIn");
        deposits.GetProperty("items")[0].GetProperty("advisoryFee").ValueKind.ShouldBe(JsonValueKind.Null);
        var fees = await GetAsync(world.Nominated.TenantAdmin.AccessToken, $"/transactions?accountId={account}&type=Fee");
        Ids(fees).ShouldBe([fee.TransactionId]);
    }

    /// <summary>R14: a hand <c>Fee</c> is refused on both custody modes.</summary>
    [Test]
    public async Task AHandFee_Returns400AtType_OnBothCustodyModes()
    {
        var world = await CollectionWorld.CreateAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;
        var custodial = await world.OpenAsync();
        var external = await CustodialHttp.OpenExternalAsync(token, world.Nominated.Customer.PublicId, currency: "NZD");

        var onCustodial = await CustodialHttp.PostAsync(token, CustodialHttp.Cash(custodial, "Fee", -10m));
        var onExternal = await CustodialHttp.PostAsync(token, CustodialHttp.Cash(external, "Fee", -10m).WithBookedAt());

        (await CustodialHttp.ErrorsAsync(onCustodial))["Type"].ShouldBe(["A fee is posted by the platform."]);
        (await CustodialHttp.ErrorsAsync(onExternal))["Type"].ShouldBe(["A fee is posted by the platform."]);
    }

    /// <summary>R12: a <c>Fee</c> Transaction is not reversed by hand.</summary>
    [Test]
    public async Task AHandReverseOfAFee_Returns400()
    {
        var (world, account) = await SundayAsync();
        var fee = (await FeesAsync(account)).Single();

        var response = await CustodialHttp.ReverseAsync(world.Nominated.TenantAdmin.AccessToken, fee.TransactionId);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FeesAsync(account)).Count.ShouldBe(1);
    }

    /// <summary>R30: the run of Sunday 2 May of §1.1 for A, B, D and F: four rows, three charges, two collections.</summary>
    [Test]
    public async Task TheRunItem_OfSunday2May_HasTheItemOfSection81()
    {
        var world = await CollectionWorld.CreateAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;
        var a = await world.OpenAsync();
        var b = await world.OpenAsync();
        var d = await world.OpenAsync();
        var f = await world.OpenAsync();
        (await CustodialHttp.FundAsync(token, a, 400.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CustodialHttp.FundAsync(token, b, 1_000.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await ValueAsync(a, On(4, 1), On(4, 30), 800_000m);
        await ValueAsync(b, On(4, 1), On(4, 30), 200_000m);
        await ValueAsync(d, On(4, 1), On(4, 30), 1m);
        await ValueAsync(f, On(4, 1), On(4, 30), 100_000m);
        await RunAsync(world.TenantId, On(4, 29));
        await CustodialHttp.RequestWithdrawalAsync(b, 900.00m);

        var run = await RunAsync(world.TenantId, On(4, 30));
        var item = await GetAsync(token, $"{Runs}/{run.PublicId}");

        item.GetProperty("throughDate").GetString().ShouldBe("2021-04-30");
        item.GetProperty("billingDate").GetString().ShouldBe("2021-04-30");
        item.GetProperty("accountsProcessed").GetInt32().ShouldBe(4);
        item.GetProperty("accountsFailed").GetInt32().ShouldBe(0);
        item.GetProperty("daysAccrued").GetInt32().ShouldBe(4);
        item.GetProperty("chargesCreated").GetInt32().ShouldBe(3);
        item.GetProperty("collectionsPosted").GetInt32().ShouldBe(2);
        var total = item.GetProperty("totals").EnumerateArray().ShouldHaveSingleItem();
        total.GetProperty("currency").GetString().ShouldBe("NZD");
        total.GetProperty("daysAccrued").GetInt32().ShouldBe(4);
        total.GetProperty("amount").GetDecimal().ShouldBe(28.08221918m);
        total.GetProperty("chargedAmount").GetDecimal().ShouldBe(842.46m);
        total.GetProperty("collectedAmount").GetDecimal().ShouldBe(500.00m);

        var listed = (await GetAsync(token, Runs)).GetProperty("items").EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == run.PublicId);
        listed.GetProperty("billingDate").GetString().ShouldBe("2021-04-30");
        listed.GetProperty("totals")[0].GetProperty("chargedAmount").GetDecimal().ShouldBe(842.46m);
    }

    /// <summary>R30: a run that only collects has a total for the currency of what it collected.</summary>
    [Test]
    public async Task ARunThatOnlyCollects_HasTheTotalOfItsCollections()
    {
        var (world, account) = await SundayAsync();
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 1_000.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);

        var run = await RunAsync(world.TenantId, On(4, 30));
        var item = await GetAsync(world.Nominated.TenantAdmin.AccessToken, $"{Runs}/{run.PublicId}");

        (item.GetProperty("daysAccrued").GetInt32(), item.GetProperty("collectionsPosted").GetInt32()).ShouldBe((0, 1));
        var total = item.GetProperty("totals").EnumerateArray().ShouldHaveSingleItem();
        (total.GetProperty("daysAccrued").GetInt32(), total.GetProperty("amount").GetDecimal()).ShouldBe((0, 0m));
        (total.GetProperty("chargedAmount").GetDecimal(), total.GetProperty("collectedAmount").GetDecimal()).ShouldBe((0m, 195.89m));
    }
}
