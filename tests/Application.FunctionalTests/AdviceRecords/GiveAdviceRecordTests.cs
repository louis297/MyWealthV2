using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Disclosure;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R19, R21 to R31, R38: a record is given and keeps what it rests on.</summary>
[Parallelizable]
public class GiveAdviceRecordTests : TestBase
{
    [Test]
    public async Task TheRecordOfTheExample_IsGiven_AndKeepsWhatItRestsOn()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = FactFindHttp.GoalsOf(await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody()))[0];
        var assessment = await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        await AccountAsync(world);
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        await StatePurposeAsync(token, portfolio, "Growth");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio, null, goal.Id)));
        var before = await GetAsync(token, customer, record);
        var netWorth = (await FactFindHttp.GetAsync(token, customer)).GetProperty("netWorth");

        var item = await GiveAsync(world.TenantAdmin.AccessToken, customer, record, "2026-12-22", "VideoCall");

        TextOf(item, "status").ShouldBe("Given");
        Missing(item).ShouldBeEmpty();
        RowVersionOf(item).ShouldNotBe(RowVersionOf(before));
        var given = item.GetProperty("given");
        Names(given).ShouldBe(["on", "channel", "at", "by", "adviser"]);
        (TextOf(given, "on"), TextOf(given, "channel")).ShouldBe(("2026-12-22", "VideoCall"));
        given.GetProperty("at").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));
        TextOf(given.GetProperty("by"), "name").ShouldNotBe(world.Adviser.Name);
        given.GetProperty("adviser").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        TextOf(given.GetProperty("adviser"), "name").ShouldBe(world.Adviser.Name);
        item.GetProperty("riskProfile").GetProperty("assessmentId").GetGuid().ShouldBe(assessment);
        item.GetProperty("factFind").GetProperty("version").GetInt32().ShouldBe(1);
        foreach (var field in new[] { "currencies", "folded", "byCustodyMode" })
        {
            item.GetProperty("netWorth").GetProperty(field).GetRawText().ShouldBe(netWorth.GetProperty(field).GetRawText(), field);
        }

        // R38: what it rests on reads as it did a moment before the give.
        foreach (var field in new[]
                 {
                     "title", "scope", "factFind", "riskProfile", "recommendations", "otherAdvice", "conduct", "updatedBy", "updatedAt"
                 })
        {
            item.GetProperty(field).GetRawText().ShouldBe(before.GetProperty(field).GetRawText(), field);
        }

        TextOf(RecommendationsOf(item)[0], "profileMatch").ShouldBe("Named");
    }

    [Test]
    public async Task EachRouteCaller_HasTheAccessOfAWrite()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var customer = world.OtherCustomer.PublicId;
        var record = await OpenAsync(world.TenantAdmin.AccessToken, customer, Body());
        var body = GiveBody();
        body["rowVersion"] = RowVersionOf(await GetAsync(world.TenantAdmin.AccessToken, customer, record));
        var path = $"{Path(customer, record)}/give";

        await Send(HttpMethod.Post, path, null, body).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { (await AccountHttp.SignInSystemAdmin()).AccessToken, world.CustomerToken.AccessToken, officer })
        {
            await Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { south.TenantAdmin.AccessToken, south.AdviserToken.AccessToken, world.AdviserToken.AccessToken })
        {
            await Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await Send(HttpMethod.Post, $"{Path(world.Customer.PublicId, record)}/give", world.TenantAdmin.AccessToken, body)
            .ShouldBeAsync(HttpStatusCode.NotFound);
        TextOf(await GetAsync(world.TenantAdmin.AccessToken, customer, record), "status").ShouldBe("InPreparation");
    }

    [Test]
    public async Task EachRefusalOfAGive_LeavesTheRecordInPreparation()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var (free, held) = (await AccountAsync(world, name: "Free"), await AccountAsync(world, name: "Held"));
        var (growth, balanced) = (await PortfolioAsync(token, "Growth 80/20"), await PortfolioAsync(token, "Balanced model"));
        var (unstated, disabled) = (await PortfolioAsync(token, "Unstated"), await PortfolioAsync(token, "Disabled"));
        await StatePurposeAsync(token, balanced, "Balanced");
        await StatePurposeAsync(token, growth, "Growth");
        await StatePurposeAsync(token, disabled, "Growth");
        await FollowAsync(held, growth);
        await InDatabaseAsync(async db =>
        {
            (await db.Portfolios.IgnoreQueryFilters().SingleAsync(row => row.PublicId == disabled)).Disable();
            await db.SaveChangesAsync();
        });
        var bodies = new (string Key, string Message, JsonObject Body)[]
        {
            ("Scope", "Scope.Text is required before the advice record is given.", Without("scope", "text")),
            ("Scope", "Scope.ExplainedOn is required before the advice record is given.", Without("scope", "explainedOn")),
            ("Content", "An advice record needs a recommendation or OtherAdvice before it is given.", Without("otherAdvice")),
            ("Recommendations", "Reasons of a recommendation is required before the advice record is given.",
                Lacking("reasons", Recommendation("Assign", null, growth))),
            ("Recommendations", "Risks of a recommendation is required before the advice record is given.",
                Lacking("risks", Recommendation("Assign", null, growth))),
            ("Recommendations", "WhatChanges of a recommendation is required for Change and Remove.", Body(Recommendation("Remove", held))),
            ("Recommendations", "A recommendation of a portfolio that does not name the customer's risk profile needs a DepartureReason.",
                Body(Recommendation("Assign", null, balanced))),
            ("Recommendations", "A recommendation of a portfolio that does not name the customer's risk profile needs a DepartureReason.",
                Body(Recommendation("Assign", null, unstated))),
            ("Recommendations", "An Assign needs an account that follows no portfolio. Use Change or Keep.",
                Body(Recommendation("Assign", held, growth))),
            ("Recommendations", "A Keep, a Change or a Remove needs an account that follows a portfolio.", Body(Recommendation("Keep", free))),
            ("Recommendations", "A Change needs a portfolio other than the one the account follows. Use Keep.",
                Body(WhatChanges(Recommendation("Change", held, growth)))),
            ("Recommendations", "PortfolioId of a recommendation must be an active portfolio.", Body(Recommendation("Assign", null, disabled)))
        };
        var record = await OpenAsync(token, customer, TitleOnly());

        foreach (var (key, message, body) in bodies)
        {
            var before = await SaveAsync(token, customer, record, body);
            await ShouldBeRefusedAsync(await ActAsync(token, customer, record, "give", GiveBody()), key, message);
            var after = await GetAsync(token, customer, record);
            after.GetRawText().ShouldBe(before.GetRawText(), message);
        }

        await SaveAsync(token, customer, record, Body());
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "give", GiveBody("2026-12-20")),
            "GivenOn",
            "GivenOn is required and must be a date from the day the nature and scope was explained to the day after the current UTC day.");
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "give", GiveBody(channel: "Pigeon")),
            "Channel",
            "Channel is required and must be InPerson, Phone, VideoCall, Email, Post or Other.");
        await ShouldBeRefusedAsync(
            await Send(HttpMethod.Post, $"{Path(customer, record)}/give", token, GiveBody()), "RowVersion", "RowVersion is required.");
        var stale = GiveBody();
        stale["rowVersion"] = StaleRowVersion;
        await ActAsync(token, customer, record, "give", stale).ShouldBeAsync(HttpStatusCode.Conflict);
        TextOf(await GetAsync(token, customer, record), "status").ShouldBe("InPreparation");
    }

    [Test]
    public async Task TheAdviserOfAGive_IsOneOfTheFirm_AndAnAdviserNamesOnlyThemself()
    {
        const string message = "AdviserId must be an Adviser of the firm. An Adviser names only themself.";
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (admin, adviser) = (world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken);
        var customer = world.Customer.PublicId;
        var bob = await DisclosureHttp.PublicIdAsync(world.OtherCustomer.AdviserId!.Value);
        // R25: it is looked at before what the record still needs, which here is nearly everything.
        var record = await OpenAsync(admin, customer, TitleOnly());
        var before = (await GetAsync(admin, customer, record)).GetRawText();

        foreach (var (token, named) in new[]
                 {
                     (admin, south.Adviser.PublicId), (admin, customer), (admin, Guid.NewGuid()), (adviser, bob),
                     (adviser, south.Adviser.PublicId)
                 })
        {
            await ShouldBeRefusedAsync(
                await ActAsync(token, customer, record, "give", GiveBody(adviserId: named)), "AdviserId", message);
        }

        (await GetAsync(admin, customer, record)).GetRawText().ShouldBe(before);
        await SaveAsync(admin, customer, record, Body());
        var item = await GiveAsync(adviser, customer, record, adviserId: world.Adviser.PublicId);
        item.GetProperty("given").GetProperty("adviser").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        await ShouldBeRefusedAsync(
            await ActAsync(admin, customer, record, "give", GiveBody(adviserId: south.Adviser.PublicId)),
            "Status",
            "The advice record is given and cannot be given.");
    }

    [Test]
    public async Task ADeparture_AndAPortfolioWithNothingStated_AreGivenWithAReason_AndNoRiskProfileAsksForNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var (balanced, unstated) = (await PortfolioAsync(token, "Balanced model"), await PortfolioAsync(token, "Unstated"));
        await StatePurposeAsync(token, balanced, "Balanced");

        // No fact find and no assessment: given, and the read says so with null.
        var none = await GiveAsync(token, customer, await OpenAsync(token, customer, Body(Recommendation("Assign", null, balanced))));
        TextOf(RecommendationsOf(none)[0], "profileMatch").ShouldBe("NoProfile");
        none.GetProperty("factFind").ValueKind.ShouldBe(JsonValueKind.Null);
        none.GetProperty("riskProfile").ValueKind.ShouldBe(JsonValueKind.Null);

        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var item = await GiveAsync(token, customer, await OpenAsync(token, customer, Body(
            Departure(Recommendation("Assign", null, balanced), "The money is needed in four years."),
            Departure(Recommendation("Assign", null, unstated), "The model is new, and we have not said whom it suits."))));

        RecommendationsOf(item).Select(row => (TextOf(row, "profileMatch"), TextOf(row, "departureReason"))).ShouldBe(
        [
            ("NotNamed", "The money is needed in four years."),
            ("NotStated", "The model is new, and we have not said whom it suits.")
        ]);
    }

    /// <summary>Portfolio-purpose R20, R29: an Adviser may state the profile, give the advice and take the profile off again, and is
    /// asked for no reason. The record says for good who stated it and when.</summary>
    [Test]
    public async Task AGivenRecord_KeepsWhoStatedWhatThePortfolioSuits_WhenTheStatementIsTakenBack()
    {
        var world = await NominatedWorld.CreateAsync();
        var (token, admin) = (world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken);
        var customer = world.Customer.PublicId;
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var portfolio = await PortfolioAsync(admin, "Balanced model");
        await StatePurposeAsync(admin, portfolio, "Balanced");
        await StatePurposeAsync(token, portfolio, "Balanced", "Growth");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio)));
        var given = RecommendationsOf(await GiveAsync(token, customer, record))[0].GetProperty("portfolio");

        await StatePurposeAsync(admin, portfolio, "Balanced");

        var row = RecommendationsOf(await GetAsync(admin, customer, record))[0];
        TextOf(row, "profileMatch").ShouldBe("Named");
        row.GetProperty("portfolio").GetRawText().ShouldBe(given.GetRawText());
        given.GetProperty("purposeStatedAt").ValueKind.ShouldBe(JsonValueKind.String);
        var by = given.GetProperty("purposeStatedBy");
        by.ValueKind.ShouldBe(JsonValueKind.Object);
        (by.GetProperty("id").GetGuid(), TextOf(by, "name")).ShouldBe((world.Adviser.PublicId, world.Adviser.Name));

        // A record that was given before the person was kept has no such field in its JSON.
        await InDatabaseAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE AdviceRecommendations SET PortfolioJson = JSON_MODIFY(PortfolioJson, '$.purposeStatedBy', NULL)"));
        RecommendationsOf(await GetAsync(admin, customer, record))[0].GetProperty("portfolio").GetProperty("purposeStatedBy")
            .ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AGive_KeepsThePortfoliosTheAccountsFollow_AndMovesNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var (kept, changed, removed) =
            (await AccountAsync(world, name: "Kept"), await AccountAsync(world, name: "Changed"), await AccountAsync(world, name: "Removed"));
        var (growth, balanced) = (await PortfolioAsync(token, "Growth 80/20"), await PortfolioAsync(token, "Balanced model"));
        foreach (var account in new[] { kept, changed, removed })
        {
            await FollowAsync(account, balanced);
        }

        var record = await OpenAsync(token, customer, Body(
            Recommendation("Keep", kept),
            WhatChanges(Recommendation("Change", changed, growth)),
            WhatChanges(Recommendation("Remove", removed))));
        var before = await StateAsync();

        var rows = RecommendationsOf(await GiveAsync(token, customer, record));

        rows.Select(row => (PortfolioName(row, "portfolio"), PortfolioName(row, "heldPortfolio"))).ShouldBe(
            [("Balanced model", "Balanced model"), ("Growth 80/20", "Balanced model"), (null, "Balanced model")]);
        rows[2].GetProperty("profileMatch").ValueKind.ShouldBe(JsonValueKind.Null);
        (await StateAsync()).ShouldBe(before, "a give raises no event but its own, and touches no account, assignment or rebalance");

        static string? PortfolioName(JsonElement row, string field) =>
            row.GetProperty(field).ValueKind == JsonValueKind.Null ? null : TextOf(row.GetProperty(field), "name");

        static Task<string> StateAsync() => InDatabaseAsync(async db => string.Join('|',
            await db.OutboxMessages.IgnoreQueryFilters().CountAsync(row => !row.Type.Contains("AdviceRecordGiven")),
            await db.Rebalances.IgnoreQueryFilters().CountAsync(),
            string.Join(',', (await db.AccountPortfolioAssignments.IgnoreQueryFilters().OrderBy(row => row.Id).ToListAsync())
                .Select(row => Convert.ToBase64String(row.RowVersion))),
            string.Join(',', (await db.Accounts.IgnoreQueryFilters().OrderBy(row => row.Id).ToListAsync())
                .Select(row => Convert.ToBase64String(row.RowVersion)))));
    }

    [Test]
    public async Task NothingThatChangesLater_ChangesAGivenRecord()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var factFind = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        var goal = FactFindHttp.GoalsOf(factFind)[0].Id;
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var account = await AccountAsync(world);
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        await StatePurposeAsync(token, portfolio, "Growth");
        await FollowAsync(account, portfolio);
        var record = await OpenAsync(token, customer, Body(Recommendation("Keep", account, null, null, goal)));
        var given = await GiveAsync(token, customer, record);

        await StatePurposeAsync(token, portfolio, "Conservative");
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Kiri, statedOn: "2026-12-22"));
        factFind = await FactFindHttp.GetAsync(token, customer);
        await FactFindHttp.SaveAsync(
            token, customer, FactFindHttp.GoalsBody(FactFindHttp.RowVersionOf(factFind), FactFindHttp.Goal("Retire at 60", goal)));
        await InDatabaseAsync(async db =>
        {
            await db.Database.ExecuteSqlAsync($"UPDATE Users SET Name = 'Renamed Adviser' WHERE Id = {world.Adviser.Id}");
            await db.Database.ExecuteSqlAsync($"UPDATE Portfolios SET Name = 'Renamed portfolio', IsActive = 0 WHERE PublicId = {portfolio}");
            await db.Database.ExecuteSqlAsync($"UPDATE Users SET AdviserId = {world.OtherCustomer.AdviserId} WHERE Id = {world.Customer.Id}");
        });

        var later = await GetAsync(world.TenantAdmin.AccessToken, customer, record);

        // updatedBy is who last wrote while it was in preparation, with the name of the moment (R37).
        TextOf(later.GetProperty("updatedBy"), "name").ShouldBe("Renamed Adviser");
        foreach (var field in Names(given).Where(name => name != "updatedBy"))
        {
            later.GetProperty(field).GetRawText().ShouldBe(given.GetProperty(field).GetRawText(), field);
        }
    }

    [Test]
    public async Task AGivenRecord_RefusesASaveADiscardAndAnotherGive()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(token, customer, Body());
        var given = await GiveAsync(token, customer, record);
        var save = TitleOnly("Another title");
        save["rowVersion"] = RowVersionOf(given);

        await ShouldBeRefusedAsync(
            await Send(HttpMethod.Put, Path(customer, record), token, save), "Status", "The advice record is given and cannot be saved.");
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "discard"), "Status", "The advice record is given and cannot be discarded.");
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "give", GiveBody()), "Status", "The advice record is given and cannot be given.");

        (await GetAsync(token, customer, record)).GetRawText().ShouldBe(given.GetRawText());
    }

    private static JsonObject Without(string field, string? part = null)
    {
        var body = Body();
        if (part is null)
        {
            body.Remove(field);
        }
        else
        {
            ((JsonObject)body[field]!).Remove(part);
        }

        return body;
    }

    private static JsonObject Lacking(string text, JsonObject recommendation)
    {
        recommendation.Remove(text);
        return Body(recommendation);
    }

    private static JsonObject WhatChanges(JsonObject recommendation)
    {
        recommendation["whatChanges"] = "About a quarter of the bonds are sold.";
        return recommendation;
    }
}
