using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R16, R25, R29, R34, R35: a later record replaces a given one, and a record that was given by mistake
/// is withdrawn.</summary>
[Parallelizable]
public class ReplaceAndWithdrawTests : TestBase
{
    private const string ReplacedMessage = "A later advice record replaces this one. Withdraw that one first.";

    private const string ReplacesAtTheGive = "Replaces must be an advice record that is still given and that no other given advice record replaces.";

    [Test]
    public async Task ALaterRecord_ReplacesTheEarlierOne_UntilItIsWithdrawn()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var first = await OpenAsync(token, customer, Body());
        var earlier = await GiveAsync(token, customer, first);
        var second = await OpenAsync(token, customer, Replacing(first, "Less in shares."));
        var third = await OpenAsync(token, customer, Replacing(first, "More in bonds."));

        // A record in preparation that names it replaces nothing yet.
        (await GetAsync(token, customer, first)).GetRawText().ShouldBe(earlier.GetRawText());
        await GiveAsync(token, customer, second);

        var replaced = await GetAsync(token, customer, first);
        ShouldName(replaced.GetProperty("replacedBy"), second);
        TextOf(replaced, "status").ShouldBe("Given");
        foreach (var field in Names(earlier).Where(name => name != "replacedBy"))
        {
            replaced.GetProperty(field).GetRawText().ShouldBe(earlier.GetProperty(field).GetRawText(), field);
        }

        var later = await GetAsync(token, customer, second);
        ShouldName(later.GetProperty("replaces"), first);
        TextOf(later, "changeFromEarlier").ShouldBe("Less in shares.");

        // R16: at most one given record replaces it.
        Missing(await GetAsync(token, customer, third)).ShouldBe(["Replaces"]);
        await ShouldBeRefusedAsync(await ActAsync(token, customer, third, "give", GiveBody()), "Replaces", ReplacesAtTheGive);

        await ActAsync(token, customer, second, "withdraw", Note("Given before it was finished.")).ShouldBeAsync(HttpStatusCode.NoContent);

        (await GetAsync(token, customer, first)).GetRawText().ShouldBe(earlier.GetRawText(), "it is in force again");
        Missing(await GetAsync(token, customer, third)).ShouldBeEmpty();
        ShouldName((await GiveAsync(token, customer, third)).GetProperty("replaces"), first);
        ShouldName((await GetAsync(token, customer, first)).GetProperty("replacedBy"), third);
    }

    /// <summary>R35: with the middle of a chain gone, the first and the last would both be in force.</summary>
    [Test]
    public async Task AReplacedRecord_CannotBeWithdrawn_SoAChainIsTakenBackFromItsEnd()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var first = await OpenAsync(token, customer, Body());
        await GiveAsync(token, customer, first);
        var second = await OpenAsync(token, customer, Replacing(first, "Less in shares."));
        await GiveAsync(token, customer, second);
        var third = await OpenAsync(token, customer, Replacing(second, "More in bonds."));
        await GiveAsync(token, customer, third);

        foreach (var replaced in new[] { first, second })
        {
            await ShouldBeRefusedAsync(
                await ActAsync(token, customer, replaced, "withdraw", Note("A mistake.")), "Status", ReplacedMessage);
        }

        (await InForceAsync()).ShouldBe([third]);
        await ActAsync(token, customer, third, "withdraw", Note("A mistake.")).ShouldBeAsync(HttpStatusCode.NoContent);
        (await InForceAsync()).ShouldBe([second]);
        await ActAsync(token, customer, second, "withdraw", Note("A mistake.")).ShouldBeAsync(HttpStatusCode.NoContent);
        (await InForceAsync()).ShouldBe([first]);

        async Task<Guid[]> InForceAsync()
        {
            var records = new List<Guid>();
            foreach (var id in new[] { first, second, third })
            {
                var item = await GetAsync(token, customer, id);
                if (TextOf(item, "status") == "Given" && item.GetProperty("replacedBy").ValueKind == JsonValueKind.Null)
                {
                    records.Add(id);
                }
            }

            return [.. records];
        }
    }

    /// <summary>R35: the withdrawal takes the lock of the give.</summary>
    [Test]
    public async Task AWithdrawal_AndAGiveThatReplacesTheRecord_AtOnce_DoNotBothPass()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        for (var round = 0; round < 3; round++)
        {
            var earlier = await OpenAsync(token, customer, Body());
            var withdrawal = Note("A mistake.");
            withdrawal["rowVersion"] = RowVersionOf(await GiveAsync(token, customer, earlier));
            var later = await OpenAsync(token, customer, Replacing(earlier, "Less in shares."));
            var give = GiveBody();
            give["rowVersion"] = RowVersionOf(await GetAsync(token, customer, later));

            var answers = await Task.WhenAll(
                Send(HttpMethod.Post, $"{Path(customer, later)}/give", token, give),
                Send(HttpMethod.Post, $"{Path(customer, earlier)}/withdraw", token, withdrawal));

            answers.Select(answer => answer.StatusCode).ShouldBe(
                [HttpStatusCode.NoContent, HttpStatusCode.BadRequest], ignoreOrder: true);
        }
    }

    [Test]
    public async Task ARecordThatReplaces_NeedsAChange_AndAGivenRecordOfThisCustomer()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var others = await OpenAsync(token, world.OtherCustomer.PublicId, Body());
        await GiveAsync(token, world.OtherCustomer.PublicId, others);
        var draft = await OpenAsync(token, customer, Body());
        foreach (var id in new[] { others, draft })
        {
            await ShouldBeRefusedAsync(
                await Send(HttpMethod.Post, Path(customer), token, Replacing(id, "Less.")),
                "Replaces", "Replaces must be a given advice record of the customer.");
        }

        await GiveAsync(token, customer, draft);
        var later = await OpenAsync(token, customer, Replacing(draft, null));
        Missing(await GetAsync(token, customer, later)).ShouldBe(["ChangeFromEarlier"]);
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, later, "give", GiveBody()),
            "ChangeFromEarlier", "ChangeFromEarlier is required for an advice record that replaces another one.");

        await SaveAsync(token, customer, later, Replacing(draft, "Less in shares."));
        await ActAsync(token, customer, draft, "withdraw", Note("Given twice.")).ShouldBeAsync(HttpStatusCode.NoContent);

        Missing(await GetAsync(token, customer, later)).ShouldBe(["Replaces"]);
        await ShouldBeRefusedAsync(await ActAsync(token, customer, later, "give", GiveBody()), "Replaces", ReplacesAtTheGive);
        await ShouldBeRefusedAsync(
            await Send(HttpMethod.Post, Path(customer), token, Replacing(draft, "Less.")),
            "Replaces", "Replaces must be a given advice record of the customer.");
    }

    [Test]
    public async Task AWithdrawnRecord_KeepsEverything_AndTakesNoFurtherWrite()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(token, customer, Body());
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "withdraw", Note("A mistake.")),
            "Status", "The advice record is in preparation and cannot be withdrawn.");
        await GiveAsync(token, customer, record);
        await ActAsync(token, customer, record, "decisions", DecisionBody()).ShouldBeAsync(HttpStatusCode.NoContent);
        var given = await GetAsync(token, customer, record);
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "withdraw", Note(" ")), "Note", "Note is required and must be at most 1000 characters.");
        await ShouldBeRefusedAsync(
            await Send(HttpMethod.Post, $"{Path(customer, record)}/withdraw", token, Note("A mistake.")),
            "RowVersion", "RowVersion is required.");
        var stale = Note("A mistake.");
        stale["rowVersion"] = StaleRowVersion;
        await ActAsync(token, customer, record, "withdraw", stale).ShouldBeAsync(HttpStatusCode.Conflict);

        await ActAsync(world.TenantAdmin.AccessToken, customer, record, "withdraw", Note(" Given under the wrong customer. "))
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var item = await GetAsync(token, customer, record);
        TextOf(item, "status").ShouldBe("Withdrawn");
        Names(item.GetProperty("withdrawn")).ShouldBe(["by", "at", "note"]);
        TextOf(item.GetProperty("withdrawn"), "note").ShouldBe("Given under the wrong customer.");
        TextOf(item.GetProperty("withdrawn").GetProperty("by"), "name").ShouldNotBe(world.Adviser.Name);
        foreach (var field in Names(given).Except(["status", "withdrawn", "rowVersion"]))
        {
            item.GetProperty(field).GetRawText().ShouldBe(given.GetProperty(field).GetRawText(), field);
        }

        foreach (var (action, body, done) in new[]
                 {
                     ("withdraw", Note("Again."), "withdrawn"), ("decisions", DecisionBody(), "decided on"), ("give", GiveBody(), "given"),
                     ("discard", [], "discarded")
                 })
        {
            await ShouldBeRefusedAsync(
                await ActAsync(token, customer, record, action, body), "Status", $"The advice record is withdrawn and cannot be {done}.");
        }
    }

    [Test]
    public async Task AWithdrawal_HasTheAccessOfAWrite()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.OtherCustomer.PublicId;
        var record = await OpenAsync(admin, customer, Body());
        var body = Note("A mistake.");
        body["rowVersion"] = RowVersionOf(await GiveAsync(admin, customer, record));
        var path = $"{Path(customer, record)}/withdraw";

        await Send(HttpMethod.Post, path, null, body).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { (await AccountHttp.SignInSystemAdmin()).AccessToken, world.OtherCustomerToken.AccessToken, officer })
        {
            await Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { south.TenantAdmin.AccessToken, world.AdviserToken.AccessToken })
        {
            await Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        TextOf(await GetAsync(admin, customer, record), "status").ShouldBe("Given");
    }

    [Test]
    public async Task TheAssessmentAGivenRecordRestsOn_CanStillBeWithdrawn_AndTheRecordSaysSo()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var assessment = await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        await StatePurposeAsync(token, portfolio, "Growth");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio)));
        var given = await GiveAsync(token, customer, record);

        await Send(HttpMethod.Post, RiskProfileHttp.WithdrawPath(customer, assessment), token, new { note = "Wrong answers." })
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var item = await GetAsync(token, customer, record);
        item.GetProperty("riskProfile").GetProperty("withdrawn").GetBoolean().ShouldBeTrue();
        TextOf(item.GetProperty("riskProfile"), "profile").ShouldBe("Growth");
        item.GetProperty("recommendations").GetRawText().ShouldBe(given.GetProperty("recommendations").GetRawText());
        RowVersionOf(item).ShouldBe(RowVersionOf(given));
    }

    private static JsonObject Replacing(Guid earlier, string? change)
    {
        var body = Body();
        body["replaces"] = earlier;
        body["changeFromEarlier"] = change;
        return body;
    }

    private static JsonObject Note(string note) => new() { ["note"] = note };

    private static void ShouldName(JsonElement reference, Guid record)
    {
        Names(reference).ShouldBe(["id", "title", "givenOn"]);
        reference.GetProperty("id").GetGuid().ShouldBe(record);
        TextOf(reference, "title").ShouldBe(Title);
        TextOf(reference, "givenOn").ShouldBe("2026-12-22");
    }
}
