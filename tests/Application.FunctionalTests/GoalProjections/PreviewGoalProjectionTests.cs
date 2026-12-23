using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.GoalProjections;
using static MyWealthV2.Application.FunctionalTests.GoalProjections.GoalProjectionHttp;

namespace MyWealthV2.Application.FunctionalTests.GoalProjections;

/// <summary>Goal-projections R1, R11 to R26: the preview of a projection, which stores nothing.</summary>
[Parallelizable]
public class PreviewGoalProjectionTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await AdviceHttp.ShouldBeAsync(SendPreviewAsync(null, Guid.NewGuid(), Projection(Guid.NewGuid())), HttpStatusCode.Unauthorized);
        await AdviceHttp.ShouldBeAsync(
            SendPreviewAsync("not-a-token", Guid.NewGuid(), Projection(Guid.NewGuid())), HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task TheExample_GivesItsFigures_ToTheAdviserAndToATenantAdmin_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(world.AdviserToken.AccessToken, customer);

        var item = await PreviewAsync(world.AdviserToken.AccessToken, customer, Projection(goal));

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        item.GetRawText().ShouldBe(
            $$$"""{"goal":{"id":"{{{goal}}}","name":"Retire at 65","amount":null,"targetDate":"{{{InYears(25)}}}"},"currency":"NZD","accounts":[],"otherAmount":50000,"contributionPerYear":6000,"returnProfile":"Growth","spendingYears":25,"missing":[],"result":{"asOf":"{{{today}}}","years":25,"startingAmount":50000,"startingComplete":true,"assumptions":{"version":1,"basis":"The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.","returnPercent":4.5,"inflationPercent":2,"contributionGrowthPercent":3.5,"spendingReturnPercent":2.5},"projected":326000,"comparison":"NoAmount","difference":null,"weekly":270}}""");
        (await PreviewAsync(world.TenantAdmin.AccessToken, customer, Projection(goal))).GetRawText().ShouldBe(item.GetRawText());
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
        (await AdviceHttp.RecordsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task ACustomer_AComplianceOfficer_AndASystemAdmin_Get403()
    {
        var world = await NominatedWorld.CreateAsync();
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(world.AdviserToken.AccessToken, customer);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { world.CustomerToken.AccessToken, officer, system })
        {
            await AdviceHttp.ShouldBeAsync(SendPreviewAsync(token, customer, Projection(goal)), HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task TwoTenants_ACustomerOutOfReach_Is404_AndTheIdsOfAnotherCustomer_AreRefused()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var adviser = north.AdviserToken.AccessToken;
        var goal = await RetireAsync(adviser, north.Customer.PublicId);
        var goalOfOther = await RetireAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId);
        var goalOfSouth = await RetireAsync(south.AdviserToken.AccessToken, south.Customer.PublicId);

        foreach (var customer in new[] { north.OtherCustomer.PublicId, south.Customer.PublicId, Guid.NewGuid() })
        {
            await AdviceHttp.ShouldBeAsync(SendPreviewAsync(adviser, customer, Projection(goal)), HttpStatusCode.NotFound);
        }

        await AdviceHttp.ShouldBeAsync(
            SendPreviewAsync(south.TenantAdmin.AccessToken, north.Customer.PublicId, Projection(goal)), HttpStatusCode.NotFound);
        foreach (var id in new[] { goalOfOther, goalOfSouth, Guid.NewGuid() })
        {
            await AdviceHttp.ShouldBeRefusedAsync(
                await SendPreviewAsync(adviser, north.Customer.PublicId, Projection(id)), "GoalId", GoalProjectionInputs.GoalMessage);
        }
    }

    [Test]
    public async Task AnAccount_CountsAtItsValuationOfTheDay_AndSaysWhenThatIsNotComplete()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);
        var cash = await AccountHttp.OpenAccountAsync(token, customer, "Term deposit", "Brokerage");
        var shares = await AccountHttp.OpenAccountAsync(token, customer, "Shares held elsewhere", "Brokerage");
        var priced = await CustodialHttp.CreateInstrumentAsync(world.TenantAdmin.AccessToken, "AAA", "NZD", price: null);
        var today = ValuationHttp.Today;
        await ValuationHttp.PostAsync(token, ValuationHttp.Cash(cash, "TransferIn", 20_000.50m, "2026-02-27T09:00:00Z"));
        await ValuationHttp.PostAsync(token, ValuationHttp.Opening(shares, "2026-02-27T09:00:00Z", (priced, 1_000m, 2_400m)));
        await ValuationHttp.AddPriceAsync(priced, "NZD", today, 2.50m);

        var item = await PreviewAsync(token, customer, Projection(goal, shares, cash));

        Accounts(item).ShouldBe([("Shares held elsewhere", 2_500m, true), ("Term deposit", 20_000.50m, true)]);
        var result = item.GetProperty("result");
        result.GetProperty("startingAmount").GetDecimal().ShouldBe(72_500.50m);
        result.GetProperty("startingComplete").GetBoolean().ShouldBeTrue();
        (await ValuationHttp.ReadAsync(token, shares, today)).GetProperty("total").GetDecimal().ShouldBe(2_500m);

        // R13: a holding with no price is left out, and nothing is refused for it.
        var unpriced = await CustodialHttp.CreateInstrumentAsync(world.TenantAdmin.AccessToken, "BBB", "NZD", price: null);
        await ValuationHttp.PostAsync(token, ValuationHttp.Opening(cash, "2026-02-27T09:00:00Z", (unpriced, 10m, 100m)));
        var partial = await PreviewAsync(token, customer, Projection(goal, shares, cash));
        Accounts(partial).ShouldBe([("Shares held elsewhere", 2_500m, true), ("Term deposit", 20_000.50m, false)]);
        partial.GetProperty("result").GetProperty("startingComplete").GetBoolean().ShouldBeFalse();
        Figures(partial).ShouldBe(Figures(item));
    }

    [Test]
    public async Task AnAccountThatIsNotAnOpenOneOfTheCustomerInTheCurrency_IsRefusedInOneWay()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);
        var closed = await AccountHttp.OpenAccountAsync(token, customer, "Closed");
        (await CustodialHttp.CloseAsync(token, closed)).IsSuccessStatusCode.ShouldBeTrue();
        var open = await AccountHttp.OpenAccountAsync(token, customer);

        foreach (var account in new[]
                 {
                     closed,
                     await AccountHttp.OpenAccountAsync(token, customer, "In dollars", currency: "USD"),
                     await AccountHttp.OpenAccountAsync(token, world.OtherCustomer.PublicId),
                     await AccountHttp.OpenAccountAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId),
                     Guid.NewGuid()
                 })
        {
            await AdviceHttp.ShouldBeRefusedAsync(
                await SendPreviewAsync(token, customer, Projection(goal, open, account)),
                "AccountIds",
                GoalProjectionInputs.AccountsMessage);
        }

        Missing(await PreviewAsync(token, customer, Projection(goal, open))).ShouldBeEmpty();
    }

    [Test]
    public async Task EachInput_IsRefusedAtItsKey()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);

        await ShouldBeRefusedAsync(Projection(null), "GoalId", GoalProjectionInputs.GoalMessage);
        await ShouldBeRefusedAsync(Projection(goal).With("currency", null), "Currency", GoalProjectionInputs.CurrencyMessage);
        await ShouldBeRefusedAsync(Projection(goal).With("currency", "XXX"), "Currency", GoalProjectionInputs.CurrencyMessage);
        await ShouldBeRefusedAsync(Projection(goal).With("otherAmount", -1), "OtherAmount", GoalProjectionInputs.OtherAmountMessage);
        await ShouldBeRefusedAsync(
            Projection(goal).With("contributionPerYear", 0.00001m), "ContributionPerYear", GoalProjectionInputs.ContributionMessage);
        await ShouldBeRefusedAsync(Projection(goal).With("returnProfile", null), "ReturnProfile", GoalProjectionInputs.ReturnProfileMessage);
        await ShouldBeRefusedAsync(
            Projection(goal).With("returnProfile", "Speculative"), "ReturnProfile", GoalProjectionInputs.ReturnProfileMessage);
        foreach (var years in new[] { 0m, 61m, 24.5m, 1e20m })
        {
            await ShouldBeRefusedAsync(
                Projection(goal).With("spendingYears", years), "SpendingYears", GoalProjectionInputs.SpendingYearsMessage);
        }

        await ShouldBeRefusedAsync(
            Projection(goal).With("otherAmount", 0).With("contributionPerYear", null), "Projection", GoalProjectionInputs.NothingMessage);
        await AdviceHttp.ShouldBeAsync(
            SendPreviewAsync(token, customer, Projection(goal).With("projected", 326000)), HttpStatusCode.BadRequest);

        async Task ShouldBeRefusedAsync(JsonObject body, string key, string message) =>
            await AdviceHttp.ShouldBeRefusedAsync(await SendPreviewAsync(token, customer, body), key, message);
    }

    [Test]
    public async Task TheCurrencyAndTheProfile_AreMatchedWithoutRegardToCase()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);

        var item = await PreviewAsync(token, customer, Projection(goal).With("currency", " nzd ").With("returnProfile", " growth "));

        (item.GetProperty("currency").GetString(), item.GetProperty("returnProfile").GetString()).ShouldBe(("NZD", "Growth"));
        Figures(item).ShouldBe((326_000m, 270m));
    }

    [Test]
    public async Task AProjectionThatCannotBeWorkedOut_Is200_WithWhatItIsMissing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(
            token, customer, Goal("No day", null), Goal("Too near", InYears(0)), Goal("Too far", "2200-12-31"), Goal("A house", InYears(5)));
        var overdrawn = await AccountHttp.OpenAccountAsync(token, customer, "Overdraft");

        // An entry that takes the cash below 0 is refused; rows from before that check can hold one.
        var paidIn = await ValuationHttp.PostAsync(token, ValuationHttp.Cash(overdrawn, "TransferIn", 100m, "2026-02-26T09:00:00Z"));
        await ValuationHttp.PostAsync(token, ValuationHttp.Cash(overdrawn, "TransferOut", -100m, "2026-02-27T09:00:00Z"));
        await ValuationHttp.SetBookedAtAsync(paidIn, DateTimeOffset.UtcNow.AddYears(1));

        foreach (var goal in goals.Take(3))
        {
            var item = await PreviewAsync(token, customer, Projection(goal));
            Missing(item).ShouldBe(["TargetDate"]);
            item.GetProperty("result").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        var below = await PreviewAsync(token, customer, Projection(goals[3], overdrawn).With("otherAmount", 99.99m));
        Missing(below).ShouldBe(["StartingAmount"]);
        Accounts(below).ShouldBe([("Overdraft", -100m, true)]);
        below.GetProperty("result").ValueKind.ShouldBe(JsonValueKind.Null);
        Missing(await PreviewAsync(token, customer, Projection(goals[3], overdrawn).With("otherAmount", 100))).ShouldBeEmpty();
    }

    [Test]
    public async Task TheComparison_IsWithTheAmountOfTheGoal_InTheSameCurrency()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goals = await SaveGoalsAsync(
            token, customer,
            Goal("Reached", InYears(25), 300_000m), Goal("Not reached", InYears(25), 400_000m), Goal("In dollars", InYears(25), 1m, "USD"));

        (await ComparisonAsync(goals[0])).ShouldBe(("Reaches", 26_000m));
        (await ComparisonAsync(goals[1])).ShouldBe(("Short", -74_000m));
        (await ComparisonAsync(goals[2])).ShouldBe(("OtherCurrency", null));

        async Task<(string?, decimal?)> ComparisonAsync(Guid goal)
        {
            var result = (await PreviewAsync(token, customer, Projection(goal))).GetProperty("result");
            return (result.GetProperty("comparison").GetString(), Decimal(result.GetProperty("difference")));
        }
    }

    [Test]
    public async Task TheAssumptionsOfTheFirm_AreUsed_AndTheirVersionIsNamed()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = await RetireAsync(token, customer);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var body = AssumptionsBody();
        body["returns"]!.AsArray().RemoveAt(0);
        await AdviceHttp.ShouldBeAsync(
            AccountHttp.Send(HttpMethod.Put, AssumptionsPath(world.Tenant.PublicId), system, body), HttpStatusCode.NoContent);

        var result = (await PreviewAsync(token, customer, Projection(goal))).GetProperty("result");

        var used = result.GetProperty("assumptions");
        (used.GetProperty("version").GetInt32(), used.GetProperty("basis").GetString())
            .ShouldBe((2, "Our investment committee's long-term view of March 2027."));
        (used.GetProperty("returnPercent").GetDecimal(), used.GetProperty("contributionGrowthPercent").GetDecimal()).ShouldBe((4m, 3m));

        // R16: this version gives no return for Defensive.
        await AdviceHttp.ShouldBeRefusedAsync(
            await SendPreviewAsync(token, customer, Projection(goal).With("returnProfile", "Defensive")),
            "ReturnProfile",
            GoalProjectionInputs.ReturnProfileMessage);
    }

    [Test]
    public async Task AGoalThatTheWorkingVersionDropped_IsRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var dropped = await RetireAsync(token, customer);
        await SaveGoalsAsync(token, customer, Goal("Another goal", InYears(5)));

        await AdviceHttp.ShouldBeRefusedAsync(
            await SendPreviewAsync(token, customer, Projection(dropped)), "GoalId", GoalProjectionInputs.GoalMessage);
        FactFindHttp.GoalsOf(await FactFindHttp.GetAsync(token, customer)).Length.ShouldBe(1);
    }

    private static (string? Name, decimal Value, bool Complete)[] Accounts(JsonElement item) =>
        item.GetProperty("accounts").EnumerateArray()
            .Select(account => (
                account.GetProperty("name").GetString(),
                account.GetProperty("value").GetDecimal(),
                account.GetProperty("complete").GetBoolean()))
            .ToArray();
}
