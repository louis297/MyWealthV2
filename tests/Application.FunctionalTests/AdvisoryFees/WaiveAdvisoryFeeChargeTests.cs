using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R1, R22: a TenantAdmin waives the unpaid part of a charge with a note, on §1.1 B.</summary>
[Parallelizable]
public class WaiveAdvisoryFeeChargeTests : TestBase
{
    private const string Note = "Hardship, agreed with the client";

    /// <summary>§1.1 B after the run of Sunday 2 May: B1 of 164.38, 100.00 collected, 64.38 unpaid, 900.00 reserved.</summary>
    private static async Task<(WithdrawalWorld World, Guid ChargeId)> OwingAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await WithdrawalWorld.CreateAsync(name, code);
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 200_000m);
        await world.RequestAsync(900.00m);
        await AccrueAsync(world.AccountId, On(4, 30));
        var charge = (await ChargesAsync(world.AccountId)).Single();
        charge.Unpaid.ShouldBe(64.38m);
        return (world, charge.PublicId);
    }

    private static string Path(Guid accountId, Guid chargeId) => $"/accounts/{accountId}/advisory-fee-charges/{chargeId}/waive";

    private static async Task<string> RowVersionAsync(Guid accountId, Guid chargeId) =>
        Convert.ToBase64String((await ChargesAsync(accountId)).Single(row => row.PublicId == chargeId).RowVersion);

    private static async Task<HttpResponseMessage> WaiveAsync(
        string? accessToken, Guid accountId, Guid chargeId, string? note = Note, string? rowVersion = null) =>
        await AccountHttp.Send(HttpMethod.Post, Path(accountId, chargeId), accessToken, new Dictionary<string, object?>
        {
            ["note"] = note,
            ["rowVersion"] = rowVersion ?? await RowVersionAsync(accountId, chargeId)
        });

    [Test]
    public async Task ATenantAdmin_WaivesTheUnpaidPart_WithNoTransaction_AndAvailableCashComesBack()
    {
        var (world, chargeId) = await OwingAsync();
        (await world.CashAsync()).ShouldBe((900.00m, 900.00m, -64.38m));
        var fees = (await FeesAsync(world.AccountId)).Count;

        var response = await WaiveAsync(world.TenantAdmin, world.AccountId, chargeId, $"  {Note} ");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var charge = (await ChargesAsync(world.AccountId)).Single();
        charge.ShouldSatisfyAllConditions(
            item => item.WaivedAmount.ShouldBe(64.38m),
            item => item.CollectedAmount.ShouldBe(100.00m),
            item => item.Unpaid.ShouldBe(0m),
            item => item.WaiveNote.ShouldBe(Note),
            item => item.WaivedByUserId.ShouldNotBeNull(),
            item => item.WaivedAt.ShouldNotBeNull());
        (await world.CashAsync()).ShouldBe((900.00m, 900.00m, 0m));
        (await FeesAsync(world.AccountId)).Count.ShouldBe(fees);
    }

    [Test]
    public async Task AChargeWithNothingUnpaid_Returns400()
    {
        var (world, chargeId) = await OwingAsync();
        (await WaiveAsync(world.TenantAdmin, world.AccountId, chargeId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var again = await WaiveAsync(world.TenantAdmin, world.AccountId, chargeId, "Again");

        (await CustodialHttp.ErrorsAsync(again))[""].ShouldBe(["This charge has nothing unpaid."]);
    }

    [Test]
    public async Task AStaleRowVersion_Returns409StaleRowVersion()
    {
        var (world, chargeId) = await OwingAsync();

        var response = await WaiveAsync(world.TenantAdmin, world.AccountId, chargeId, rowVersion: "AAAAAAAAAAE=");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("stale_row_version");
        (await ChargesAsync(world.AccountId)).Single().WaivedAmount.ShouldBe(0m);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("x501")]
    public async Task ANoteMissingEmptyOrTooLong_Returns400AtNote(string? note)
    {
        var (world, chargeId) = await OwingAsync();

        var response = await WaiveAsync(world.TenantAdmin, world.AccountId, chargeId, note == "x501" ? new string('x', 501) : note);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey("Note");
    }

    [Test]
    public async Task ATenantIdInTheBody_Returns400()
    {
        var (world, chargeId) = await OwingAsync();

        var response = await AccountHttp.Send(HttpMethod.Post, Path(world.AccountId, chargeId), world.TenantAdmin, new
        {
            note = Note,
            rowVersion = await RowVersionAsync(world.AccountId, chargeId),
            tenantId = world.Tenant.PublicId
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task WithoutBearer_Returns401_AndAnAdviserACustomerOrASystemAdmin_Returns403()
    {
        var (world, chargeId) = await OwingAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        (await WaiveAsync(null, world.AccountId, chargeId)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await WaiveAsync(world.Adviser, world.AccountId, chargeId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await WaiveAsync(world.CustomerToken, world.AccountId, chargeId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await WaiveAsync(system.AccessToken, world.AccountId, chargeId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ChargesAsync(world.AccountId)).Single().WaivedAmount.ShouldBe(0m);
    }

    [Test]
    public async Task AnotherTenantsAccount_ACharge_OfAnotherAccount_OrAMissingId_Returns404()
    {
        var (world, chargeId) = await OwingAsync();
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var second = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.Customer.PublicId, "Second");
        await ValuationRunDb.SetCreatedAsync(second, On(3, 25));
        await ValueAsync(second, On(4, 1), On(4, 30), 200_000m);
        await AccrueAsync(second, On(4, 30));
        var secondCharge = (await ChargesAsync(second)).Single().PublicId;
        var rowVersion = await RowVersionAsync(world.AccountId, chargeId);

        (await WaiveAsync(other.TenantAdmin.AccessToken, world.AccountId, chargeId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await WaiveAsync(world.TenantAdmin, world.AccountId, secondCharge, rowVersion: rowVersion)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await WaiveAsync(world.TenantAdmin, world.AccountId, Guid.NewGuid(), rowVersion: rowVersion)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await ChargesAsync(world.AccountId)).Single().WaivedAmount.ShouldBe(0m);
    }
}
