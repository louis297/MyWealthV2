using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R21 to R24, R26: the read of a record in preparation gives the profile match and what the record
/// still needs as they are at that moment.</summary>
[Parallelizable]
public class AdviceRecordMomentTests : TestBase
{
    [Test]
    public async Task ATitleAlone_NamesWhatIsMissing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(token, customer, TitleOnly());

        Missing(await GetAsync(token, customer, record)).ShouldBe(["Scope", "ScopeExplainedOn", "Content"]);
        Missing(await SaveAsync(token, customer, record, Body())).ShouldBeEmpty();
    }

    [Test]
    public async Task TheProfileMatch_FollowsTheAssessmentAndThePurpose()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await PortfolioAsync(token, "Balanced model");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio)));

        await ShouldReadAsync("NoProfile");
        var assessment = await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        await ShouldReadAsync("NotStated", "DepartureReason");
        await StatePurposeAsync(token, portfolio, "Balanced");
        await ShouldReadAsync("NotNamed", "DepartureReason");
        await StatePurposeAsync(token, portfolio, "Balanced", "Growth");
        await ShouldReadAsync("Named");
        await RiskProfileHttp.RecordAsync(
            token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Kiri, statedOn: "2026-12-21"));
        await ShouldReadAsync("NotNamed", "DepartureReason");

        // The kept texts do not change; with a reason nothing is missing.
        var body = Body(Recommendation("Assign", null, portfolio));
        body["recommendations"]![0]!["departureReason"] = "The money is not needed for 25 years.";
        await SaveAsync(token, customer, record, body);
        await ShouldReadAsync("NotNamed");
        assessment.ShouldNotBe(Guid.Empty);

        async Task ShouldReadAsync(string match, params string[] missing)
        {
            var row = RecommendationsOf(await GetAsync(token, customer, record))[0];
            TextOf(row, "profileMatch").ShouldBe(match);
            Missing(row).ShouldBe(missing);
        }
    }

    [Test]
    public async Task WhereTheAccountIs_WhetherThePortfolioIsActive_AndTheGoals_AreThoseOfTheMoment()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var factFind = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        var goal = FactFindHttp.GoalsOf(factFind)[0].Id;
        var (assigned, removed) = (await AccountAsync(world, name: "Assigned"), await AccountAsync(world, name: "Removed"));
        var (growth, balanced) = (await PortfolioAsync(token, "Growth 80/20"), await PortfolioAsync(token, "Balanced model"));
        var remove = Recommendation("Remove", removed);
        remove["whatChanges"] = "Nothing is sold.";
        var record = await OpenAsync(
            token, customer, Body(Recommendation("Assign", assigned, growth, null, goal), remove));

        var rows = RecommendationsOf(await GetAsync(token, customer, record));
        Missing(rows[0]).ShouldBeEmpty();
        Missing(rows[1]).ShouldBe(["Account"]);
        TextOf(rows[1], "profileMatch").ShouldBeNull();

        await FollowAsync(assigned, balanced);
        await FollowAsync(removed, balanced);
        await FactFindHttp.SaveAsync(
            token, customer, FactFindHttp.GoalsBody(FactFindHttp.RowVersionOf(factFind), FactFindHttp.Goal("A boat")));
        await InDatabaseAsync(async db =>
        {
            (await db.Portfolios.IgnoreQueryFilters().SingleAsync(row => row.PublicId == growth)).Disable();
            await db.SaveChangesAsync();
        });

        rows = RecommendationsOf(await GetAsync(token, customer, record));
        Missing(rows[0]).ShouldBe(["Account", "Portfolio", "Goals"]);
        Missing(rows[1]).ShouldBeEmpty();
        TextOf(rows[1].GetProperty("heldPortfolio"), "name").ShouldBe("Balanced model");
    }
}
