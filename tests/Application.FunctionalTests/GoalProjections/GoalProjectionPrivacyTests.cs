using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.GoalProjections.GoalProjectionHttp;

namespace MyWealthV2.Application.FunctionalTests.GoalProjections;

/// <summary>Goal-projections R41: no amount, value, goal, risk profile or result of a projection in a log line or in a
/// problem.</summary>
[Parallelizable]
public class GoalProjectionPrivacyTests : TestBase
{
    private const string GoalName = "GOAL-SECRET retire at 65";
    private const decimal Other = 51_237m;
    private const decimal Added = 6_113m;
    private const decimal InTheAccount = 20_419m;
    private const decimal Needed = 733_111m;

    [Test]
    public async Task APreviewASaveAndAGive_LogTheRequestAndTheCustomer_AndNothingOfTheProjection()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var projection = await ProjectionAsync(world);
        Logs().Clear();

        var previewed = await PreviewAsync(token, customer, projection());
        var record = await AdviceHttp.OpenAsync(token, customer, Body(projection()));
        await AdviceHttp.SaveAsync(token, customer, record, Body(projection()));
        var given = await AdviceHttp.GiveAsync(token, customer, record);

        var lines = Logs().Lines;
        foreach (var request in new[]
                 {
                     "PreviewGoalProjectionQuery", "OpenAdviceRecordCommand", "SaveAdviceRecordCommand", "GiveAdviceRecordCommand"
                 })
        {
            lines.ShouldContain(line => line.Contains(request) && line.Contains(customer.ToString()), request);
        }

        var results = new[] { previewed, given.GetProperty("projections")[0] }.SelectMany(ResultsOf).Distinct().ToArray();
        results.Length.ShouldBeGreaterThanOrEqualTo(3);
        ShouldHoldNothing(lines, results);
    }

    [Test]
    public async Task WhatIsRefused_NamesTheFieldAndTheRule_AndNeverTheValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var projection = await ProjectionAsync(world);
        var record = await AdviceHttp.OpenAsync(token, customer, Body(projection()));
        var noDay = (await SaveGoalsAsync(token, customer, Goal(GoalName, null, Needed)))[0];
        var cannotBeGiven = await AdviceHttp.OpenAsync(
            token, customer, Body(projection().With("goalId", noDay).With("accountIds", new JsonArray())));
        Logs().Clear();

        var refused = new List<HttpResponseMessage>
        {
            await SendPreviewAsync(token, customer, projection()),
            await SendPreviewAsync(token, customer, projection().With("returnProfile", "PROFILE-SECRET")),
            await SendPreviewAsync(token, customer, projection().With("contributionPerYear", "AMOUNT-SECRET")),
            await SendPreviewAsync(token, customer, projection().With("employer", "FIELD-SECRET")),
            await AdviceHttp.Send(HttpMethod.Post, AdviceHttp.Path(customer), token, Body(projection().With("spendingYears", 6113))),
            await AdviceHttp.ActAsync(token, customer, record, "give", AdviceHttp.GiveBody()),
            await AdviceHttp.ActAsync(token, customer, cannotBeGiven, "give", AdviceHttp.GiveBody())
        };

        foreach (var response in refused)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ShouldHoldNothing([await response.Content.ReadAsStringAsync()], []);
        }

        Logs().Lines.ShouldNotBeEmpty();
        ShouldHoldNothing(Logs().Lines, []);
    }

    /// <summary>A projection whose every figure is one that nothing else on the platform holds. The goal is dropped again by a
    /// later <see cref="GoalProjectionHttp.SaveGoalsAsync"/>.</summary>
    private static async Task<Func<JsonObject>> ProjectionAsync(NominatedWorld world)
    {
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = (await SaveGoalsAsync(token, customer, Goal(GoalName, InYears(25), Needed)))[0];
        var account = await AccountHttp.OpenAccountAsync(token, customer, "ACCOUNT-SECRET");
        await ValuationHttp.PostAsync(token, ValuationHttp.Cash(account, "TransferIn", InTheAccount, "2026-02-27T09:00:00Z"));
        return () => Projection(goal, account).With("otherAmount", Other).With("contributionPerYear", Added);
    }

    private static JsonObject Body(JsonObject projection) => AdviceHttp.Body().With("projections", new JsonArray(projection));

    private static IEnumerable<string> ResultsOf(JsonElement projection)
    {
        var result = projection.GetProperty("result");
        return new[] { "startingAmount", "projected", "difference" }
            .Select(field => Math.Abs(decimal.Truncate(result.GetProperty(field).GetDecimal())).ToString("0"));
    }

    private static void ShouldHoldNothing(IReadOnlyList<string> texts, string[] results)
    {
        string[] values = ["SECRET", "Growth", .. new[] { Other, Added, InTheAccount, Needed }.Select(value => value.ToString("0")), .. results];
        foreach (var value in values)
        {
            texts.ShouldAllBe(text => !text.Contains(value), value);
        }
    }

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();
}
