using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R1, R26–R28: the charges of an account, the account's fee fields and the filter,
/// and the charge of an accrual row, on §1.1 A and B.</summary>
[Parallelizable]
public class GetAdvisoryFeeChargesTests : TestBase
{
    private static string Charges(Guid accountId) => $"/accounts/{accountId}/advisory-fee-charges";

    /// <summary>§1.1 A after the run of Sunday 2 May: A1 of 595.89 with 400.00 collected.</summary>
    private static async Task<(CollectionWorld World, Guid Account)> SundayAsync()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 400.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        await ValueAsync(account, On(4, 1), On(4, 30), 800_000m);
        await StoreAsync(account, On(5, 1), On(5, 31), 800_000m);
        await AccrueAsync(account, On(4, 30));
        return (world, account);
    }

    /// <summary>Then May is billed with no cash, and 195.89 pays the rest of April: A1 paid, A2 unpaid.</summary>
    private static async Task<(CollectionWorld World, Guid Account)> TwoChargesAsync()
    {
        var (world, account) = await SundayAsync();
        await SetValuedThroughAsync(account, On(5, 31));
        await AccrueAsync(account, On(5, 31));
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 195.89m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        await AccrueAsync(account, On(5, 31));
        return (world, account);
    }

    [Test]
    public async Task TheItem_OfA1_HasTheShapeOfSection81()
    {
        var (world, account) = await SundayAsync();
        var charge = (await ChargesAsync(account)).Single();
        var fee = (await FeesAsync(account)).Single();

        var item = await GetAsync(world.Nominated.TenantAdmin.AccessToken, $"{Charges(account)}/{charge.PublicId}");

        item.GetProperty("id").GetGuid().ShouldBe(charge.PublicId);
        item.GetProperty("accountId").GetGuid().ShouldBe(account);
        item.GetProperty("currency").GetString().ShouldBe("NZD");
        item.GetProperty("periodFrom").GetString().ShouldBe("2021-04-01");
        item.GetProperty("periodTo").GetString().ShouldBe("2021-04-30");
        item.GetProperty("days").GetInt32().ShouldBe(30);
        item.GetProperty("averageValue").GetDecimal().ShouldBe(800_000m);
        item.GetProperty("accruedAmount").GetDecimal().ShouldBe(595.89041100m);
        item.GetProperty("amount").GetDecimal().ShouldBe(595.89m);
        item.GetProperty("collectedAmount").GetDecimal().ShouldBe(400.00m);
        item.GetProperty("waivedAmount").GetDecimal().ShouldBe(0m);
        item.GetProperty("unpaidAmount").GetDecimal().ShouldBe(195.89m);
        item.GetProperty("chargedAt").GetDateTimeOffset().ShouldBe(charge.ChargedAt);
        item.GetProperty("runId").GetGuid().ShouldBe(fee.SourceId!.Value);
        var collection = item.GetProperty("collections").EnumerateArray().ShouldHaveSingleItem();
        collection.GetProperty("transactionId").GetGuid().ShouldBe(fee.TransactionId);
        collection.GetProperty("amount").GetDecimal().ShouldBe(400.00m);
        collection.GetProperty("bookedAt").ValueKind.ShouldBe(JsonValueKind.String);
        item.GetProperty("waiver").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("rowVersion").GetString().ShouldBe(Convert.ToBase64String(charge.RowVersion));
    }

    [Test]
    public async Task TheList_IsTheLatestPeriodFirst_WithItsFiltersAndPaging()
    {
        var (world, account) = await TwoChargesAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;
        var charges = await ChargesAsync(account);
        var (a1, a2) = (charges[0].PublicId, charges[1].PublicId);

        var all = await GetAsync(token, Charges(account));
        Ids(all).ShouldBe([a2, a1]);
        all.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var first = all.GetProperty("items")[0];
        first.GetProperty("unpaidAmount").GetDecimal().ShouldBe(615.75m);
        first.TryGetProperty("collections", out _).ShouldBeFalse();

        Ids(await GetAsync(token, $"{Charges(account)}?unpaid=true")).ShouldBe([a2]);
        Ids(await GetAsync(token, $"{Charges(account)}?unpaid=false")).ShouldBe([a1]);
        Ids(await GetAsync(token, $"{Charges(account)}?from=2021-05-01")).ShouldBe([a2]);
        Ids(await GetAsync(token, $"{Charges(account)}?to=2021-04-30")).ShouldBe([a1]);
        var page = await GetAsync(token, $"{Charges(account)}?page=2&pageSize=1");
        Ids(page).ShouldBe([a1]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
    }

    [TestCase("from=1%20May", "From")]
    [TestCase("to=2021-13-01", "To")]
    [TestCase("from=2021-05-01&to=2021-04-30", "From")]
    [TestCase("unpaid=maybe", "Unpaid")]
    public async Task ABadFilter_Returns400AtItsField(string query, string field)
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();

        var response = await Send(HttpMethod.Get, $"{Charges(account)}?{query}", world.Nominated.TenantAdmin.AccessToken);

        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey(field);
    }

    [Test]
    public async Task ATenantIdInTheQuery_Returns400()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();

        var response = await Send(
            HttpMethod.Get, $"{Charges(account)}?tenantId={world.Nominated.Tenant.PublicId}", world.Nominated.TenantAdmin.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>§1.1 B after its waiver: the waiver with its person; a Customer sees no note and no person.</summary>
    [Test]
    public async Task AWaivedCharge_ShowsItsWaiver_AndACustomerSeesNoNoteAndNoPerson()
    {
        var world = await WithdrawalWorld.CreateAsync();
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), AdvisoryFeeDb.S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 200_000m);
        await world.RequestAsync(900.00m);
        await AccrueAsync(world.AccountId, On(4, 30));
        var charge = (await ChargesAsync(world.AccountId)).Single();
        var path = $"{Charges(world.AccountId)}/{charge.PublicId}";
        var rowVersion = (await GetAsync(world.TenantAdmin, path)).GetProperty("rowVersion").GetString();
        (await AccountHttp.Send(HttpMethod.Post, $"{path}/waive", world.TenantAdmin,
            new { note = "Hardship, agreed with the client", rowVersion })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await GetAsync(world.TenantAdmin, path);
        var forCustomer = await GetAsync(world.CustomerToken, path);

        item.GetProperty("waivedAmount").GetDecimal().ShouldBe(64.38m);
        item.GetProperty("unpaidAmount").GetDecimal().ShouldBe(0m);
        var waiver = item.GetProperty("waiver");
        waiver.GetProperty("amount").GetDecimal().ShouldBe(64.38m);
        waiver.GetProperty("note").GetString().ShouldBe("Hardship, agreed with the client");
        waiver.GetProperty("waivedBy").GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        waiver.GetProperty("waivedBy").GetProperty("name").GetString().ShouldNotBeNullOrEmpty();
        waiver.GetProperty("waivedAt").ValueKind.ShouldBe(JsonValueKind.String);
        var customerWaiver = forCustomer.GetProperty("waiver");
        customerWaiver.GetProperty("amount").GetDecimal().ShouldBe(64.38m);
        customerWaiver.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        customerWaiver.GetProperty("waivedBy").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheCustomerAndTheAssignedAdviser_Read_AndEveryoneElseGets404()
    {
        var (world, account) = await SundayAsync();
        var charge = (await ChargesAsync(account)).Single().PublicId;
        var item = $"{Charges(account)}/{charge}";
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var bob = await OtherAdviserAsync(world.Nominated);
        var system = await AccountHttp.SignInSystemAdmin();
        var second = await world.OpenAsync();
        await ValueAsync(second, On(4, 1), On(4, 30), 100_000m);
        await AccrueAsync(second, On(4, 30));
        var secondCharge = (await ChargesAsync(second)).Single().PublicId;

        Ids(await GetAsync(world.Nominated.CustomerToken.AccessToken, Charges(account))).ShouldBe([charge]);
        Ids(await GetAsync(world.Nominated.AdviserToken.AccessToken, Charges(account))).ShouldBe([charge]);
        await GetAsync(world.Nominated.CustomerToken.AccessToken, item);
        await GetAsync(system.AccessToken, item);

        foreach (var token in new[] { bob, world.Nominated.OtherCustomerToken.AccessToken, other.TenantAdmin.AccessToken })
        {
            (await Send(HttpMethod.Get, Charges(account), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Get, item, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        var admin = world.Nominated.TenantAdmin.AccessToken;
        (await Send(HttpMethod.Get, $"{Charges(account)}/{secondCharge}", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"{Charges(account)}/{Guid.NewGuid()}", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, item, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AnExternalAccount_HasAnEmptyPage()
    {
        var world = await CollectionWorld.CreateAsync();
        var external = await CustodialHttp.OpenExternalAsync(
            world.Nominated.TenantAdmin.AccessToken, world.Nominated.Customer.PublicId, currency: "NZD");

        var page = await GetAsync(world.Nominated.TenantAdmin.AccessToken, Charges(external));

        page.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    /// <summary>R26: the account item and the cash balance after the run of Sunday 2 May (§8.1), then with the rows of
    /// May accrued and not billed; the filter of the list.</summary>
    [Test]
    public async Task TheAccountItem_TheCashBalance_AndTheFilter_ShowTheUnpaidFee()
    {
        var (world, account) = await SundayAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;
        var clear = await world.OpenAsync();

        var item = await GetAsync(token, $"/accounts/{account}");
        item.GetProperty("cashBalance").GetDecimal().ShouldBe(0m);
        item.GetProperty("reservedCash").GetDecimal().ShouldBe(0m);
        item.GetProperty("unpaidAdvisoryFee").GetDecimal().ShouldBe(195.89m);
        item.GetProperty("availableCash").GetDecimal().ShouldBe(-195.89m);
        item.GetProperty("withdrawableCash").GetDecimal().ShouldBe(0m);
        item.GetProperty("accruedAdvisoryFee").GetDecimal().ShouldBe(0m);
        item.GetProperty("advisoryFeeAccruedThrough").GetString().ShouldBe("2021-04-30");
        (await GetAsync(token, $"/accounts/{account}/cash-balance")).GetProperty("unpaidAdvisoryFee").GetDecimal().ShouldBe(195.89m);
        (await GetAsync(token, $"/accounts/{clear}")).GetProperty("unpaidAdvisoryFee").GetDecimal().ShouldBe(0m);

        await SetValuedThroughAsync(account, On(5, 2));
        await AccrueAsync(account, On(5, 2));
        (await GetAsync(token, $"/accounts/{account}")).GetProperty("accruedAdvisoryFee").GetDecimal().ShouldBe(39.72602740m);

        var owing = (await GetAsync(token, "/accounts?hasUnpaidAdvisoryFee=true")).GetProperty("items").EnumerateArray()
            .Select(row => row.GetProperty("id").GetGuid()).ToList();
        var notOwing = (await GetAsync(token, "/accounts?hasUnpaidAdvisoryFee=false")).GetProperty("items").EnumerateArray()
            .Select(row => row.GetProperty("id").GetGuid()).ToList();
        owing.ShouldBe([account]);
        notOwing.ShouldContain(clear);
        notOwing.ShouldNotContain(account);
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, "/accounts?hasUnpaidAdvisoryFee=maybe", token)))
            .ShouldContainKey("HasUnpaidAdvisoryFee");
    }

    /// <summary>R28: an accrual row names its charge; the filters billed and chargeId.</summary>
    [Test]
    public async Task TheAccrualRows_NameTheirCharge_WithTheFiltersBilledAndChargeId()
    {
        var (world, account) = await SundayAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;
        await SetValuedThroughAsync(account, On(5, 2));
        await AccrueAsync(account, On(5, 2));
        var charge = (await ChargesAsync(account)).Single().PublicId;
        var accruals = $"/accounts/{account}/advisory-fee-accruals";

        var newest = (await GetAsync(token, $"{accruals}?pageSize=100")).GetProperty("items").EnumerateArray().ToList();
        newest.Count.ShouldBe(32);
        newest[0].GetProperty("chargeId").ValueKind.ShouldBe(JsonValueKind.Null);
        newest[^1].GetProperty("chargeId").GetGuid().ShouldBe(charge);

        (await GetAsync(token, $"{accruals}?billed=true")).GetProperty("totalCount").GetInt32().ShouldBe(30);
        (await GetAsync(token, $"{accruals}?billed=false")).GetProperty("totalCount").GetInt32().ShouldBe(2);
        (await GetAsync(token, $"{accruals}?chargeId={charge}")).GetProperty("totalCount").GetInt32().ShouldBe(30);
        (await GetAsync(token, $"{accruals}?chargeId={Guid.NewGuid()}")).GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{accruals}?billed=maybe", token))).ShouldContainKey("Billed");
    }

    /// <summary>Bob: an Adviser of the tenant who is not the Customer's.</summary>
    private static async Task<string> OtherAdviserAsync(NominatedWorld world)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var bob = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == world.OtherCustomer.AdviserId);
        return (await TestApp.IssueAccessTokenAsync(bob)).AccessToken;
    }
}
