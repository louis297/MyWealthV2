using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R13: <c>POST /transactions/interest</c> takes a signed amount, not 0, and the taxes an
/// outside payer withheld (external-income R5–R8, R22); with a tax the amount is the gross.
/// </summary>
[Parallelizable]
public class InterestRouteTests : TestBase
{
    private const string BookedAt = "2026-09-30T00:00:00Z";

    [Test]
    public async Task NoBearer_Returns401Not302_AndACustomer_Returns403()
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);

        var anonymous = await HandEntryHttp.PostAsync(null, Interest(world, 10m));
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await HandEntryHttp.PostAsync(customer.AccessToken, Interest(world, 10m))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task WithoutATax_TheAmountIsOneLegOfEitherSign_WithALocation()
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, Interest(world, 10.00m)));

        var response = await HandEntryHttp.PostAsync(world.Token, Interest(world, -2.00m));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("Interest");
        item.RootElement.GetProperty("source").GetProperty("kind").GetString().ShouldBe("Manual");
        Legs(item.RootElement).ShouldBe([("Principal", -2.00m, null)]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(8.00m);
    }

    [Test]
    public async Task WithATax_TheAmountIsTheGross_AndTheTaxIsALeg()
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");
        var body = Interest(world, 100.00m);
        body["taxes"] = Taxes(("Rwt", 33m, 33.00m));

        var id = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body));

        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        Legs(item.RootElement).ShouldBe([("Principal", 100.00m, null), ("Tax", -33.00m, "Rwt")], ignoreOrder: true);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(67.00m);
    }

    [Test]
    public async Task AnAmountOf0_Returns400AtAmount_AndMoreDecimalPlacesThanTheCurrency_Too()
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, Interest(world, 0m))))["Amount"]
            .ShouldBe(["Amount cannot be 0."]);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, Interest(world, 1.005m))))["Amount"]
            .ShouldBe(["Amount can have at most 2 decimal places."]);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task WithATax_TheGrossMustBeAbove0_AndTheTaxesAtMostTheGross()
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");
        var negative = Interest(world, -1m);
        negative["taxes"] = Taxes(("Rwt", 33m, 1m));
        var above = Interest(world, 10m);
        above["taxes"] = Taxes(("Rwt", 33m, 10.01m));

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, negative)))["Amount"]
            .ShouldContain("Interest with tax withheld needs a gross amount above 0.");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, above)))["Taxes"]
            .ShouldBe(["Tax withheld cannot be more than the gross amount."]);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [TestCase("type", "Interest")]
    [TestCase("currency", "NZD")]
    [TestCase("fee", 1)]
    [TestCase("security", "[]")]
    [TestCase("instrumentId", "6f8b1c3e-0d4a-4b7e-9a51-3c2e7d9f0b14")]
    public async Task AMemberTheBodyDoesNotHave_Returns400BadRequest(string member, object value)
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");
        var body = Interest(world, 10m);
        body[member] = value is "[]" ? Array.Empty<object>() : value;

        await CashEntryRouteTests.AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, body));
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task ACustodialAccount_Returns400AtAccountId_WithTheMessageOfTheMatrix_EvenWithATax()
    {
        var world = await WorldAsync("NZD", "NZD");
        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var body = HandEntryHttp.CashEntry(HandEntryHttp.InterestPath, custodial, 12.34m);
        body["taxes"] = Taxes(("Rwt", 33m, 4.07m));
        var key = Guid.NewGuid();

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, body, key)))["AccountId"]
            .ShouldBe(["Interest cannot be entered by hand on a Custodial account."]);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    [Test]
    public async Task TheTaxesAreInTheIdempotencyHash()
    {
        var world = await WorldAsync("NZD", "NZD", accountType: "Bank");
        var key = Guid.NewGuid();
        var body = Interest(world, 12.34m);
        body["taxes"] = Taxes(("Rwt", 33m, 4.07m));
        var other = Interest(world, 12.34m);
        other["taxes"] = Taxes(("Rwt", 33m, 4.06m));

        var id = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body, key));
        (await HandEntryHttp.PostAsync(world.Token, other, key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body, key))).ShouldBe(id);
    }

    private static HandEntryBody Interest(World world, decimal amount) =>
        HandEntryHttp.CashEntry(HandEntryHttp.InterestPath, world.AccountId, amount, BookedAt);
}
