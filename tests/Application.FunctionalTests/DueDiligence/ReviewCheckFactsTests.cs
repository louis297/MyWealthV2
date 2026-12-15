using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R13 to R15, R38: a match after the approval, withdrawn evidence and a rating that left
/// the list, raised by the check whatever the Tenant names.</summary>
[Parallelizable]
public class ReviewCheckFactsTests : TestBase
{
    private const string Note = "The entry is our customer.";

    /// <summary>An own search by Tess that finds <paramref name="kind"/>, marked as a match; returns the hit.</summary>
    private static async Task<Guid> MatchAsync(NominatedWorld world, Guid party, string kind)
    {
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(token, customer, party, [ScreeningHttp.Entry(kind: kind)]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer))
            .Single(item => item.GetProperty("status").GetString() == "Open");
        var id = hit.GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(customer, id, "match"), token,
            new Dictionary<string, object?> { ["note"] = Note, ["rowVersion"] = hit.GetProperty("rowVersion").GetString() }));
        return id;
    }

    [TestCase("PoliticallyExposedPerson")]
    [TestCase("Sanctions")]
    public async Task AMatchAfterTheApproval_RaisesAReason_KeyedByTheHit_Once(string kind)
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var hit = await MatchAsync(world, party, kind);

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, customer);
        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, customer);

        (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.ScreeningMatch);
        var item = (await ReviewHttp.ReasonsAsync(world.TenantAdmin.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("detail").GetProperty("hit").GetGuid().ShouldBe(hit);
        item.GetProperty("detail").GetProperty("hitKind").GetString().ShouldBe(kind);
        (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task AMatchThereAtTheApproval_RaisesNothing()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;
        await MatchAsync(world, party, "Sanctions");
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.ApproveAsync(world.SecondTenantAdmin.AccessToken, customer);

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, customer);

        (await ReviewHttp.StoredAsync(customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task AHitThatIsNotDecided_RaisesNothing()
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party, [ScreeningHttp.Entry()]);

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AMatch_IsRaisedWhatTheTenantNames()
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        await ReviewDb.SetReviewAsync(world.Tenant.Id, ReviewSettings.Create([], null));
        await MatchAsync(world, party, "PoliticallyExposedPerson");

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.ScreeningMatch);
    }

    [Test]
    public async Task AWithdrawnVerificationTheApprovalRestsOn_RaisesAReason_KeyedByTheVerification_Once()
    {
        var (world, _, verification) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var withdrawn = await EvidenceHttp.WithdrawAsync(world.TenantAdmin.AccessToken, customer, verification);
        withdrawn.StatusCode.ShouldBe(HttpStatusCode.NoContent, await withdrawn.Content.ReadAsStringAsync());

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);

        (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.EvidenceWithdrawn);
        var item = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("detail").GetProperty("verification").GetGuid().ShouldBe(verification);
        (await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, customer)).GetProperty("approved")
            .GetProperty("evidenceWithdrawn").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ARatingRenamedOnTheList_RaisesAReason_ReadByATenantAdminOnly_AndGivesNoInterval()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await RenameRatingAsync(world.Tenant.Id, "Low", "Standard", 12);

        await ReviewDb.CheckAtAsync(customer, DateTimeOffset.UtcNow.AddYears(5));
        await ReviewDb.CheckAtAsync(customer, DateTimeOffset.UtcNow.AddYears(5));

        var stored = (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem();
        stored.Kind.ShouldBe(ReviewReasonKind.RiskRatingNotOnList);
        stored.FactKey.ShouldBe("1");
        (await ReviewHttp.ReasonsAsync(world.TenantAdmin.AccessToken, customer)).ShouldHaveSingleItem()
            .GetProperty("detail").GetProperty("riskRating").GetString().ShouldBe("Low");
        (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldBeEmpty();
    }

    [Test]
    public async Task ARatingRenamedInAnotherCase_IsStillOnTheList()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        await RenameRatingAsync(world.Tenant.Id, "Low", "LOW", null);

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    private static async Task RenameRatingAsync(int tenantId, string from, string to, int? months)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [TenantRiskRatings] SET [Name] = {to}, [ReviewMonths] = {months} WHERE [TenantId] = {tenantId} AND [Name] = {from}");
    }
}
