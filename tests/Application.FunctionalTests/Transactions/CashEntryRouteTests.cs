using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Domain.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R1–R9, R11, R12, R19, R21: the routes of the family "Cash in and out" and "Opening and
/// close-out" that take one amount.
/// </summary>
[Parallelizable]
public class CashEntryRouteTests : TestBase
{
    private const string BookedAt = "2026-09-24T09:00:00+12:00";

    [Test]
    public async Task NoBearer_Returns401Not302()
    {
        var response = await HandEntryHttp.PostAsync(null, HandEntryHttp.TransferIn(Guid.NewGuid(), 250.00m, BookedAt));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Customer_Returns403()
    {
        var world = await WorldAsync("NZD", "NZD");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);

        var response = await HandEntryHttp.PostAsync(
            customer.AccessToken, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task TransferIn_PostsATransferIn_WithOnePrincipalLeg_AndALocation()
    {
        var world = await WorldAsync("NZD", "NZD");
        var body = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        body["memo"] = "Rent";
        body["reference"] = "INV-7";

        var response = await HandEntryHttp.PostAsync(world.Token, body);

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        var root = item.RootElement;
        root.GetProperty("type").GetString().ShouldBe("TransferIn");
        root.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.Parse(BookedAt));
        root.GetProperty("memo").GetString().ShouldBe("Rent");
        root.GetProperty("reference").GetString().ShouldBe("INV-7");
        root.GetProperty("source").GetProperty("kind").GetString().ShouldBe("Manual");
        root.GetProperty("source").GetProperty("id").ValueKind.ShouldBe(JsonValueKind.Null);
        TransactionJson.SecurityLegs(root).ShouldBeEmpty();
        Legs(root).ShouldBe([("Principal", 250.00m, null)]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(250.00m);
    }

    [Test]
    public async Task AnAssignedAdviser_PostsOnTheirCustomersAccount()
    {
        var world = await WorldAsync("NZD", "NZD");
        var adviser = await TestApp.IssueAccessTokenAsync(world.Adviser);

        var response = await HandEntryHttp.PostAsync(
            adviser.AccessToken, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt));

        await CustodialHttp.ReadIdAsync(response);
    }

    [Test]
    public async Task TenantAdminOmitsTenantId_SystemAdminMustSendIt()
    {
        var world = await WorldAsync("NZD", "NZD");
        var withTenant = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        withTenant["tenantId"] = world.TenantPublicId;

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, withTenant))).ShouldContainKey("TenantId");
        var system = await AccountHttp.SignInSystemAdmin();
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            system.AccessToken, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt)))).ShouldContainKey("TenantId");
        var unknown = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        unknown["tenantId"] = Guid.NewGuid();
        (await HandEntryHttp.PostAsync(system.AccessToken, unknown)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(system.AccessToken, withTenant));
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task IdempotencyKey_IsRequired_ReplaysTheId_AndRefusesAnotherBodyOrAnotherRoute()
    {
        var world = await WorldAsync("NZD", "NZD");
        var body = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);

        var missing = await TransactionHttp.Send(HttpMethod.Post, HandEntryHttp.TransferInPath, world.Token, body);
        (await CustodialHttp.ErrorsAsync(missing)).ShouldContainKey("IdempotencyKey");

        var key = Guid.NewGuid();
        var first = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body, key));
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body, key))).ShouldBe(first);

        var changed = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        changed["memo"] = "Another";
        (await HandEntryHttp.PostAsync(world.Token, changed, key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        // R8: the path is in the hash, so the key on another route is another request.
        (await ExternalDividendTests.PostAsync(world.Token, ExampleA(world), key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [TestCase("type", "TransferIn")]
    [TestCase("currency", "NZD")]
    [TestCase("ratio", 2)]
    [TestCase("fee", 1)]
    [TestCase("price", 10)]
    [TestCase("instrumentId", "6f8b1c3e-0d4a-4b7e-9a51-3c2e7d9f0b14")]
    [TestCase("taxes", "[]")]
    [TestCase("idempotencyKey", "6f8b1c3e-0d4a-4b7e-9a51-3c2e7d9f0b15")]
    [TestCase("requestPath", "/transactions/transfer-out")]
    [TestCase("somethingElse", "x")]
    public async Task AMemberTheBodyDoesNotHave_Returns400BadRequest_AndWritesNothing(string member, object value)
    {
        var world = await WorldAsync("NZD", "NZD");
        var body = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        body[member] = value is "[]" ? Array.Empty<object>() : value;
        var key = Guid.NewGuid();

        var response = await HandEntryHttp.PostAsync(world.Token, body, key);

        await AssertBadRequestAsync(response);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    [Test]
    public async Task CashOrSecurity_Returns400BadRequest()
    {
        var world = await WorldAsync("NZD", "NZD");
        var withCash = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        withCash["cash"] = new { amount = 1m, currency = "NZD" };
        var withSecurity = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        withSecurity["security"] = new[] { new { instrumentId = world.InstrumentId, quantity = 1m } };

        await AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, withCash));
        await AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, withSecurity));
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task AnUnknownMember_WithoutABearer_IsStill401()
    {
        var body = HandEntryHttp.TransferIn(Guid.NewGuid(), 250.00m, BookedAt);
        body["type"] = "TransferIn";

        (await HandEntryHttp.PostAsync(null, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ACustodialAccount_Returns400AtAccountId_WithTheMessageOfTheMatrix_WhateverTheBookedAt()
    {
        var world = await WorldAsync("NZD", "NZD");
        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var key = Guid.NewGuid();

        var withBookedAt = await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.TransferIn(custodial, 250.00m, BookedAt), key);
        var without = await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.TransferIn(custodial, 250.00m));

        var errors = await CustodialHttp.ErrorsAsync(withBookedAt);
        errors["AccountId"].ShouldBe([CustodyRules.TransferInMessage]);
        errors.ShouldNotContainKey("Type");
        (await CustodialHttp.ErrorsAsync(without))["AccountId"].ShouldBe([CustodyRules.TransferInMessage]);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
        (await CustodialHttp.TransactionCountAsync(custodial)).ShouldBe(0);
    }

    [Test]
    public async Task BookedAt_IsRequired_WithAnOffset_NotInTheFuture_AndNotInTheClosedPeriod()
    {
        var world = await WorldAsync("NZD", "NZD");

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m))))["BookedAt"]
            .ShouldBe(["'Booked At' must not be empty."]);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m, "2026-09-24T09:00:00"))))
            .ShouldContainKey("BookedAt");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m, "2099-01-01T00:00:00Z"))))
            .ShouldContainKey("BookedAt");

        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m, "2026-03-25T01:00:00Z"))))
            .ShouldContainKey("BookedAt");
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [TestCase(0)]
    [TestCase(-250)]
    public async Task AnAmountNotAbove0_Returns400AtAmount(decimal amount)
    {
        var world = await WorldAsync("NZD", "NZD");

        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, amount, BookedAt)));

        errors["Amount"].ShouldBe(["Amount must be greater than 0."]);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task AMissingAmount_OrMoreDecimalPlacesThanTheCurrency_Returns400AtAmount()
    {
        var world = await WorldAsync("NZD", "NZD");
        var missing = HandEntryHttp.TransferIn(world.AccountId, 1m, BookedAt);
        missing.Remove("amount");

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, missing)))
            .ShouldContainKey("Amount");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.005m, BookedAt))))["Amount"]
            .ShouldBe(["Amount can have at most 2 decimal places."]);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task TransferOut_WithAPositiveAmount_BooksANegativePrincipalLeg()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt)));

        var response = await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferOut(world.AccountId, 40.25m, "2026-09-25T09:00:00Z"));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("TransferOut");
        Legs(item.RootElement).ShouldBe([("Principal", -40.25m, null)]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(209.75m);
    }

    [TestCase(-40.25)]
    [TestCase(0)]
    public async Task TransferOut_WithAnAmountNotAbove0_Returns400AtAmount(decimal amount)
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt)));

        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferOut(world.AccountId, amount, "2026-09-25T09:00:00Z")));

        errors["Amount"].ShouldBe(["Amount must be greater than 0."]);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task TransferOut_OfMoreThanTheCash_IsRefused_AndACustodialAccount_AtAccountId()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt)));

        var overdrawn = await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferOut(world.AccountId, 250.01m, "2026-09-25T09:00:00Z"));
        overdrawn.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(overdrawn)).ShouldContainKey(string.Empty);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);

        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferOut(custodial, 10m, BookedAt))))["AccountId"]
            .ShouldBe([CustodyRules.TransferOutMessage]);
    }

    /// <summary>R3: the JSON reader's refusal, a problem with the title <c>Bad request</c> and no <c>errors</c>.</summary>
    internal static async Task AssertBadRequestAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.GetProperty("title").GetString().ShouldBe("Bad request");
        json.RootElement.TryGetProperty("errors", out _).ShouldBeFalse();
    }
}
