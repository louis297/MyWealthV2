using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R36, R37: a match on a sanctions list sets a restriction on the Customer, and does no
/// more.</summary>
[Parallelizable]
public class SanctionsMatchTests : TestBase
{
    private const string Reason = "A screening hit on a sanctions list was marked as a match.";

    /// <summary>An own search by <paramref name="tenantAdmin"/> of the Customer party that found an entry of
    /// <paramref name="kind"/>; returns the hit.</summary>
    private static async Task<JsonElement> HitAsync(string tenantAdmin, Guid customer, string kind = "Sanctions")
    {
        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(tenantAdmin, customer));
        await ScreeningHttp.OwnSearchAsync(tenantAdmin, customer, party,
            [ScreeningHttp.Entry(kind, "Jordan Fixture", "Sample consolidated list", "Sample entry: designated.")]);
        return ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(tenantAdmin, customer))
            .Single(hit => hit.GetProperty("status").GetString() == "Open");
    }

    private static async Task<HttpResponseMessage> ActAsync(string token, Guid customer, Guid hit, string action, string? note = "The entry is our customer.")
    {
        var item = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer)).Single(entry => entry.GetProperty("id").GetGuid() == hit);
        return await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hit, action), token,
            new { note, rowVersion = item.GetProperty("rowVersion").GetString() });
    }

    private static async Task<JsonElement[]> RestrictionsAsync(string token, Guid customer) =>
        (await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, RestrictionHttp.Path(customer), token)))
        .GetProperty("items").EnumerateArray().ToArray();

    [Test]
    public async Task AMatch_SetsARestriction_WithItsReason_ByThePersonWhoMarkedIt_AndTheHitNamesIt()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var hit = (await HitAsync(token, world.Customer.PublicId)).GetProperty("id").GetGuid();

        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, world.Customer.PublicId, hit, "match"));

        var restriction = (await RestrictionsAsync(token, world.Customer.PublicId)).ShouldHaveSingleItem();
        restriction.GetProperty("reason").GetString().ShouldBe(Reason);
        restriction.GetProperty("setBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        restriction.GetProperty("lifted").ValueKind.ShouldBe(JsonValueKind.Null);
        var item = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, world.Customer.PublicId)).Single();
        item.GetProperty("restriction").GetGuid().ShouldBe(restriction.GetProperty("id").GetGuid());
    }

    [Test]
    public async Task FromThatMoment_AReceiptWaitsInSuspense()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var hit = (await HitAsync(token, world.Customer.PublicId)).GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, world.Customer.PublicId, hit, "match"));

        var line = await world.ReceiveAsync(500m, world.DepositReference);

        line.UnmatchedReason.ShouldBe(UnmatchedReason.CustomerRestricted);
        (await world.CashBalanceAsync()).ShouldBe(0m);
    }

    [Test]
    public async Task AWithdrawal_IsStillRequested()
    {
        var world = await OrderWorld.CreateAsync();
        var hit = (await HitAsync(world.TenantAdmin, world.Customer.PublicId)).GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await ActAsync(world.TenantAdmin, world.Customer.PublicId, hit, "match"));

        var payout = await CustodialHttp.WithdrawAsync(world.AccountId, 100m);

        payout.StatusCode.ShouldBe(HttpStatusCode.Created, await payout.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ACustomerRestrictedAlready_GetsNoSecondRestriction()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var first = await RestrictionHttp.RestrictAsync(token, world.Customer.PublicId);
        var hit = (await HitAsync(token, world.Customer.PublicId)).GetProperty("id").GetGuid();

        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, world.Customer.PublicId, hit, "match"));

        (await RestrictionsAsync(token, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(first);
        ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, world.Customer.PublicId)).Single()
            .GetProperty("restriction").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AReopening_LiftsNothing()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var hit = (await HitAsync(token, world.Customer.PublicId)).GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, world.Customer.PublicId, hit, "match"));

        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, world.Customer.PublicId, hit, "reopen", "Looked again."));

        (await RestrictionsAsync(token, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("lifted").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AMatchAsAPoliticallyExposedPerson_RestrictsNobody()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var hit = (await HitAsync(token, world.Customer.PublicId, "PoliticallyExposedPerson")).GetProperty("id").GetGuid();

        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, world.Customer.PublicId, hit, "match"));

        (await RestrictionsAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnApprovedCustomerWithALaterOpenHit_StillTakesAReceipt()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await HitAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var line = await world.ReceiveAsync(500m, world.DepositReference);

        line.Status.ShouldBe(BankStatementLineStatus.Matched);
        (await world.CashBalanceAsync()).ShouldBe(500m);
    }
}
