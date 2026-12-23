using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>R16, R17: the portfolio as the advice keeps it beside the portfolio of today.</summary>
public partial class AdviceReviewAssignmentTests
{
    private static Task SuitsAsync(NominatedWorld world, Guid portfolio, params string[] profiles) =>
        AdviceHttp.StatePurposeAsync(world.TenantAdmin.AccessToken, portfolio, profiles);

    /// <summary>Gives the portfolio two lines: its first instrument at <paramref name="weight"/>, a new one at the rest.</summary>
    private static async Task WeighAsync(NominatedWorld world, Guid portfolio, decimal weight, Guid? other = null)
    {
        var token = world.TenantAdmin.AccessToken;
        var item = await AdviceHttp.ReadAsync(await AdviceHttp.Send(HttpMethod.Get, $"/portfolios/{portfolio}", token));
        var first = item.GetProperty("lines")[0].GetProperty("instrumentId").GetGuid();
        var lines = weight == 100m
            ? new object[] { new { instrumentId = first, targetWeight = weight } }
            : [new { instrumentId = other!.Value, targetWeight = 100m - weight }, new { instrumentId = first, targetWeight = weight }];
        var response = await AdviceHttp.Send(HttpMethod.Put, $"/portfolios/{portfolio}", token, new
        {
            name = AdviceHttp.TextOf(item, "name"),
            cashResidualPercent = 0m,
            minimumTrade = 1m,
            lines,
            rowVersion = AdviceHttp.RowVersionOf(item)
        });
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task OtherSuitedProfiles_AreAReason_AboutTheRecordAndTheAccount_OncePerSetOfNames()
    {
        var (world, account, portfolio) = await FollowingAsync();
        await SuitsAsync(world, portfolio, "Growth");
        var (record, recommendation) = await KeepAsync(world, account);
        await LinkAsync(world, account, recommendation);
        (await FoundAsync(world)).ShouldBeEmpty();

        await SuitsAsync(world, portfolio, "Aggressive", "Balanced");
        var item = (await FoundAsync(world)).ShouldHaveSingleItem();

        AdviceHttp.TextOf(item, "kind").ShouldBe("SuitedProfilesChanged");
        IdOf(item.GetProperty("adviceRecord")).ShouldBe(record);
        IdOf(item.GetProperty("account")).ShouldBe(account);
        DetailOf(item).ShouldBe(
            $$"""{"recommendation":"{{recommendation}}","portfolio":{{PortfolioJson(portfolio)}},"from":["Growth"],"to":["Balanced","Aggressive"]}""");

        // R7: the same names again are the same fact; none at all is another.
        await SuitsAsync(world, portfolio, "Balanced", "Aggressive");
        (await FoundAsync(world)).Length.ShouldBe(1);
        await SuitsAsync(world, portfolio, "Growth");
        (await FoundAsync(world)).Length.ShouldBe(1);
        await SuitsAsync(world, portfolio);
        (await FoundAsync(world)).Last().GetProperty("detail").GetProperty("to").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task OtherSuitedProfiles_AreNoReason_WhenTheFirmTookTheNameOff_OrTheLinkDoesNotReadFollows()
    {
        var (world, account, portfolio) = await FollowingAsync();
        await SuitsAsync(world, portfolio, "Growth");
        var other = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Balanced model");
        await SuitsAsync(world, other, "Balanced");
        var (_, change) = await AssignmentAdviceHttp.GivenAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, "Change", account, other);
        await LinkAsync(world, account, change);
        (await AssignmentAdviceHttp.StatusAsync(world.AdviserToken.AccessToken, account)).ShouldBe("Differs");
        foreach (var changed in new[] { portfolio, other })
        {
            await SuitsAsync(world, changed, "Aggressive");
        }

        (await FoundAsync(world)).ShouldBeEmpty("Differs");
        await LinkAsync(world, account, note: AssignmentAdviceHttp.Note);
        (await FoundAsync(world)).ShouldBeEmpty("NoAdvice");

        var (_, keep) = await KeepAsync(world, account);
        await LinkAsync(world, account, keep);
        await SuitsAsync(world, portfolio, "Growth");
        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.PortfolioWeightsChanged);
        (await FoundAsync(world)).ShouldBeEmpty("not named");
    }

    [Test]
    public async Task OtherWeights_AreAReason_OnlyWhileTheFirmNamesThem_OncePerSetOfLines()
    {
        var (world, account, portfolio) = await FollowingAsync();
        var (record, recommendation) = await KeepAsync(world, account, "Accepted");
        await LinkAsync(world, account, recommendation);
        var second = await Custody.CustodialHttp.CreateInstrumentAsync(world.TenantAdmin.AccessToken, "SECOND", "NZD", 5m);
        await WeighAsync(world, portfolio, 80m, second);
        (await FoundAsync(world)).ShouldBeEmpty();

        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.PortfolioWeightsChanged);
        var item = (await FoundAsync(world)).ShouldHaveSingleItem();

        AdviceHttp.TextOf(item, "kind").ShouldBe("PortfolioWeightsChanged");
        IdOf(item.GetProperty("adviceRecord")).ShouldBe(record);
        IdOf(item.GetProperty("account")).ShouldBe(account);
        DetailOf(item).ShouldBe($$"""{"recommendation":"{{recommendation}}","portfolio":{{PortfolioJson(portfolio)}}}""");
        (await FoundAsync(world)).Length.ShouldBe(1);
        (await AssignmentAdviceHttp.StatusAsync(world.AdviserToken.AccessToken, account)).ShouldBe("Follows");
    }
}
