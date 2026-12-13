using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DecisionHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-decision R5, R11, R12, R14, R22, R39 to R41: start and discard, the change beside an approval,
/// and the reads of a record and its submissions, with what only the people who decide read.</summary>
[Parallelizable]
public class DueDiligenceSubmissionsTests : TestBase
{
    [Test]
    public async Task TheStaffRead_OfACustomerWithNoRecord_IsNone()
    {
        var world = await NominatedBankAccounts.NominatedWorld.CreateAsync();

        var item = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        item.GetProperty("status").GetString().ShouldBe("None");
        item.GetProperty("ready").GetBoolean().ShouldBeFalse();
        foreach (var field in new[] { "change", "since", "submission", "approved" })
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        var list = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(
            HttpMethod.Get, SubmissionsPath(world.Customer.PublicId), world.TenantAdmin.AccessToken));
        list.GetProperty("items").GetArrayLength().ShouldBe(0);
        list.GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await DueDiligenceHttp.Send(HttpMethod.Get, $"{SubmissionsPath(world.Customer.PublicId)}/1", world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheStaffRead_SaysTheStatus_Ready_AndTheSubmission_ThroughSubmitAndReturn()
    {
        var (world, _, _) = await ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;

        var ready = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);
        ready.GetProperty("status").GetString().ShouldBe("InPreparation");
        ready.GetProperty("ready").GetBoolean().ShouldBeTrue();
        ready.GetProperty("since").GetString()!.ShouldEndWith("Z");
        ready.GetProperty("submission").GetProperty("number").GetInt32().ShouldBe(1);
        ready.GetProperty("submission").GetProperty("status").GetString().ShouldBe("InPreparation");
        ready.GetProperty("submission").GetProperty("submittedBy").ValueKind.ShouldBe(JsonValueKind.Null);

        await SubmitAsync(token, world.Customer.PublicId);
        var submitted = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);
        submitted.GetProperty("status").GetString().ShouldBe("Submitted");
        var by = submitted.GetProperty("submission").GetProperty("submittedBy");
        by.GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        by.GetProperty("name").GetString().ShouldBe(world.Adviser.Name);

        await ReturnAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Please add the second line.");
        var returned = (await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)).GetProperty("submission").GetProperty("returned");
        returned.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        returned.GetProperty("note").GetString().ShouldBe("Please add the second line.");
        returned.GetProperty("at").GetString()!.ShouldEndWith("Z");
    }

    [Test]
    public async Task AnAdviser_ReadsNoRatingReasonOrApprovalNote_AndATenantAdminReadsAll()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, note: "Seen in person.");

        var admin = (await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .GetProperty("approved").GetProperty("decision");
        admin.GetProperty("outcome").GetString().ShouldBe("Approved");
        admin.GetProperty("level").GetString().ShouldBe("Standard");
        admin.GetProperty("note").GetString().ShouldBe("Seen in person.");
        admin.GetProperty("riskRating").GetProperty("name").GetString().ShouldBe("Low");
        admin.GetProperty("riskRating").GetProperty("band").GetString().ShouldBe("Low");
        admin.GetProperty("riskRatingReason").GetString().ShouldBe(RatingReason);
        admin.GetProperty("adviser").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);

        var adviserItem = await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        adviserItem.GetProperty("status").GetString().ShouldBe("Approved");
        var adviser = adviserItem.GetProperty("approved").GetProperty("decision");
        adviser.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        adviser.GetProperty("level").GetString().ShouldBe("Standard");
        foreach (var field in new[] { "note", "riskRating", "riskRatingReason" })
        {
            adviser.TryGetProperty(field, out _).ShouldBeFalse(field);
            adviserItem.GetProperty("submission").GetProperty("decision").TryGetProperty(field, out _).ShouldBeFalse(field);
        }

        var list = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(
            HttpMethod.Get, SubmissionsPath(world.Customer.PublicId), world.AdviserToken.AccessToken));
        list.GetProperty("items")[0].GetProperty("decision").TryGetProperty("riskRating", out _).ShouldBeFalse();
    }

    [Test]
    public async Task AnAdviser_ReadsTheNoteOfADecline()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "The source of funds is not shown.");

        var item = await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        item.GetProperty("status").GetString().ShouldBe("Declined");
        item.GetProperty("approved").ValueKind.ShouldBe(JsonValueKind.Null);
        var decision = item.GetProperty("submission").GetProperty("decision");
        decision.GetProperty("outcome").GetString().ShouldBe("Declined");
        decision.GetProperty("note").GetString().ShouldBe("The source of funds is not shown.");
        decision.GetProperty("level").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Start_AfterAnApproval_CopiesTheContent_AndTheChangeGoesThroughItsStates()
    {
        var (world, party, _) = await ApprovedWorldAsync();
        var adviser = world.AdviserToken.AccessToken;

        (await StartAsync(adviser, world.Customer.PublicId)).ShouldBe(2);
        var started = await DueDiligenceHttp.GetAsync(adviser, world.Customer.PublicId);
        started.GetProperty("status").GetString().ShouldBe("Approved");
        started.GetProperty("change").GetString().ShouldBe("InPreparation");
        started.GetProperty("submission").GetProperty("number").GetInt32().ShouldBe(2);
        started.GetProperty("approved").GetProperty("number").GetInt32().ShouldBe(1);
        DueDiligenceHttp.Missing(started).ShouldBeEmpty();

        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.PersonOf(body)["familyName"] = "Lee-Tane";
        await DueDiligenceHttp.SaveAsync(adviser, world.Customer.PublicId, body);
        var passport = await EvidenceHttp.AddDocumentAsync(adviser, world.Customer.PublicId, party, EvidenceHttp.Passport("LM222222"));
        var name = EvidenceHttp.InPerson(passport);
        name["verifies"] = new[] { "Name" };
        await EvidenceHttp.AddVerificationAsync(adviser, world.Customer.PublicId, party, name);
        await SubmitAsync(adviser, world.Customer.PublicId);
        (await DueDiligenceHttp.GetAsync(adviser, world.Customer.PublicId)).GetProperty("change").GetString().ShouldBe("Submitted");

        await DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Not needed.");
        var declined = await DueDiligenceHttp.GetAsync(adviser, world.Customer.PublicId);
        declined.GetProperty("status").GetString().ShouldBe("Approved");
        declined.GetProperty("change").GetString().ShouldBe("Declined");
        declined.GetProperty("approved").GetProperty("number").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ASecondApproval_KeepsTheFirstSubmissionAsItWas()
    {
        var (world, _, _) = await ApprovedWorldAsync();
        var adviser = world.AdviserToken.AccessToken;
        await StartAsync(adviser, world.Customer.PublicId);
        await SubmitAsync(adviser, world.Customer.PublicId);

        await ApproveAsync(world.SecondTenantAdmin.AccessToken, world.Customer.PublicId, "Medium");

        var item = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        item.GetProperty("change").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("approved").GetProperty("number").GetInt32().ShouldBe(2);
        var first = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(
            HttpMethod.Get, $"{SubmissionsPath(world.Customer.PublicId)}/1", world.TenantAdmin.AccessToken));
        first.GetProperty("status").GetString().ShouldBe("Approved");
        first.GetProperty("decision").GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        first.GetProperty("decision").GetProperty("riskRating").GetProperty("name").GetString().ShouldBe("Low");
        first.GetProperty("parties")[0].GetProperty("person").GetProperty("familyName").GetString()
            .ShouldBe(DueDiligenceHttp.FamilyName);
    }

    [Test]
    public async Task Start_AfterADecline_PreparesTheRecordAgain()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).ShouldBe(2);

        var item = await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        item.GetProperty("status").GetString().ShouldBe("InPreparation");
        item.GetProperty("change").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Start_WhileASubmissionIsOpen_IsRefused()
    {
        var (world, _, _) = await ReadyWorldAsync();

        (await ErrorsAtAsync(await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "start"), "Status"))
            .ShouldBe([DueDiligenceRecord.StartMessage]);
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        (await ErrorsAtAsync(await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "start"), "Status"))
            .ShouldBe([DueDiligenceRecord.StartMessage]);
    }

    [Test]
    public async Task Discard_FallsBackToTheApproval_ClearsTheContent_AndNumbersAreNotUsedAgain()
    {
        var (world, _, _) = await ApprovedWorldAsync();
        var adviser = world.AdviserToken.AccessToken;
        await StartAsync(adviser, world.Customer.PublicId);

        await DiscardAsync(adviser, world.Customer.PublicId);

        var item = await DueDiligenceHttp.GetAsync(adviser, world.Customer.PublicId);
        item.GetProperty("change").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("submission").GetProperty("number").GetInt32().ShouldBe(1);
        var list = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, SubmissionsPath(world.Customer.PublicId), adviser));
        var items = list.GetProperty("items").EnumerateArray().ToArray();
        items.Select(entry => entry.GetProperty("number").GetInt32()).ShouldBe([2, 1]);
        items[0].GetProperty("status").GetString().ShouldBe("Discarded");
        items[0].GetProperty("discarded").GetProperty("by").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        items[1].GetProperty("discarded").ValueKind.ShouldBe(JsonValueKind.Null);
        var discarded = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(
            HttpMethod.Get, $"{SubmissionsPath(world.Customer.PublicId)}/2", adviser));
        var person = discarded.GetProperty("parties")[0].GetProperty("person");
        person.GetProperty("familyName").ValueKind.ShouldBe(JsonValueKind.Null);
        discarded.GetProperty("relationship").GetProperty("purpose").ValueKind.ShouldBe(JsonValueKind.Null);

        (await StartAsync(adviser, world.Customer.PublicId)).ShouldBe(3);
    }

    [Test]
    public async Task Discard_OfTheFirstSubmission_IsRefused()
    {
        var (world, _, _) = await ReadyWorldAsync();

        (await ErrorsAtAsync(await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "discard"), "Status"))
            .ShouldBe([DueDiligenceRecord.DiscardFirstMessage]);
    }

    [Test]
    public async Task OneSubmission_SaysWhatItRestsOn_AndAnUnknownNumberIs404()
    {
        var (world, _, verification) = await ApprovedWorldAsync();
        var path = SubmissionsPath(world.Customer.PublicId);

        var one = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, $"{path}/1", world.AdviserToken.AccessToken));

        one.GetProperty("number").GetInt32().ShouldBe(1);
        one.GetProperty("restsOn").EnumerateArray().Select(id => id.GetGuid()).ShouldBe([verification]);
        one.GetProperty("parties")[0].GetProperty("role").GetString().ShouldBe("Customer");
        one.GetProperty("relationship").GetProperty("purpose").GetString().ShouldBe(DueDiligenceHttp.Purpose);
        (await DueDiligenceHttp.Send(HttpMethod.Get, $"{path}/9", world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AVerificationWithdrawnAfterTheApproval_IsSaid_AndStopsNothing()
    {
        var (world, _, verification) = await ApprovedWorldAsync();

        (await EvidenceHttp.WithdrawAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, verification))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        item.GetProperty("status").GetString().ShouldBe("Approved");
        item.GetProperty("approved").GetProperty("evidenceWithdrawn").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task TheNewRoutes_Are403ForASystemAdminAndACustomer_401WithoutBearer_And404AcrossTenants()
    {
        var (world, _, _) = await ApprovedWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        var south = await NominatedBankAccounts.NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId));
        var path = SubmissionsPath(world.Customer.PublicId);
        var calls = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Post, path, new { rowVersion }),
            (HttpMethod.Post, ActionPath(world.Customer.PublicId, "discard"), new { rowVersion }),
            (HttpMethod.Get, path, null),
            (HttpMethod.Get, $"{path}/1", null)
        };

        foreach (var (method, route, body) in calls)
        {
            (await DueDiligenceHttp.Send(method, route, system.AccessToken, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, route);
            (await DueDiligenceHttp.Send(method, route, world.CustomerToken.AccessToken, body)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden, route);
            (await DueDiligenceHttp.Send(method, route, null, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, route);
            (await DueDiligenceHttp.Send(method, route, south.TenantAdmin.AccessToken, body)).StatusCode
                .ShouldBe(HttpStatusCode.NotFound, route);
        }

        (await DueDiligenceHttp.Send(HttpMethod.Get, SubmissionsPath(world.OtherCustomer.PublicId), world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StoredRecordAsync(world.Customer.PublicId))!.Submissions.Count.ShouldBe(1);
    }
}
