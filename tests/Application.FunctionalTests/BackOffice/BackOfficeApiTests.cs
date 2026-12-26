extern alias BackOfficeHost;

using System.Net;
using System.Text;
using System.Text.Json;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

public partial class BackOfficeApiTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PersonId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ReportId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    [Test]
    public async Task TenantCalls_UseTheExistingShapes()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        api.Enqueue(HttpStatusCode.OK, TenantJson());
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{TenantId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.ListTenantsAsync(1, 20, true, "north");
        var item = await platform.GetTenantAsync(TenantId);
        await platform.CreateTenantAsync("North", "north", "nzd", ["External"]);
        await platform.UpdateTenantAsync(TenantId, "North Ltd", "AUD", ["Custodial"], "rv1");
        await platform.DisableTenantAsync(TenantId, "rv1");
        await platform.EnableTenantAsync(TenantId, "rv2");

        AssertRequest(api.Requests[0], "GET", "/tenants?page=1&pageSize=20&isEnabled=true&search=north");
        AssertRequest(api.Requests[1], "GET", $"/tenants/{TenantId}");
        AssertRequest(api.Requests[2], "POST", "/tenants");
        Body(api.Requests[2]).GetProperty("name").GetString().ShouldBe("North");
        Body(api.Requests[2]).GetProperty("code").GetString().ShouldBe("north");
        Body(api.Requests[2]).GetProperty("reportingCurrency").GetString().ShouldBe("nzd");
        Modes(Body(api.Requests[2])).ShouldBe(["External"]);
        item.AllowedCustodyModes.ShouldBe(["External", "Custodial"]);
        AssertRequest(api.Requests[3], "PUT", $"/tenants/{TenantId}");
        Body(api.Requests[3]).GetProperty("name").GetString().ShouldBe("North Ltd");
        Body(api.Requests[3]).GetProperty("reportingCurrency").GetString().ShouldBe("AUD");
        Body(api.Requests[3]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        Modes(Body(api.Requests[3])).ShouldBe(["Custodial"]);
        Body(api.Requests[3]).TryGetProperty("code", out _).ShouldBeFalse();
        AssertRequest(api.Requests[4], "POST", $"/tenants/{TenantId}/disable");
        Body(api.Requests[4]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        Body(api.Requests[4]).TryGetProperty("code", out _).ShouldBeFalse();
        AssertRequest(api.Requests[5], "POST", $"/tenants/{TenantId}/enable");
        Body(api.Requests[5]).GetProperty("rowVersion").GetString().ShouldBe("rv2");
    }

    /// <summary>Customer-statement R30, R36: the firm details are read from the item and sent with create and update,
    /// a field left empty as an empty text.</summary>
    [Test]
    public async Task TenantCalls_CarryTheFirmDetails()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$$"""
            {"id":"{{{TenantId}}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External"],"isActive":true,"rowVersion":"rv1","firmDetails":{"name":"North Ltd","address":"1 Street\nTown","contact":null,"note":"FSP1"}}
            """);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{TenantId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);
        await platform.CreateTenantAsync("North", "north", "NZD", ["External"], firmDetails: new FirmDetailsItem("North Ltd", "", "Ask us", ""));
        await platform.UpdateTenantAsync(TenantId, "North", "NZD", ["External"], "rv1", firmDetails: new FirmDetailsItem("", "1 Street", "", "FSP1"));

        item.FirmDetails.ShouldBe(new FirmDetailsItem("North Ltd", "1 Street\nTown", null, "FSP1"));
        var created = Body(api.Requests[1]).GetProperty("firmDetails");
        (created.GetProperty("name").GetString(), created.GetProperty("address").GetString(), created.GetProperty("contact").GetString(),
            created.GetProperty("note").GetString()).ShouldBe(("North Ltd", "", "Ask us", ""));
        var updated = Body(api.Requests[2]).GetProperty("firmDetails");
        (updated.GetProperty("name").GetString(), updated.GetProperty("address").GetString(), updated.GetProperty("contact").GetString(),
            updated.GetProperty("note").GetString()).ShouldBe(("", "1 Street", "", "FSP1"));
    }

    [Test]
    public async Task TenantAdminCalls_UseTheExistingShapes()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        api.Enqueue(HttpStatusCode.OK, AdminJson());
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{PersonId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.ListTenantAdminsAsync(1, 20, TenantId, true, "alex");
        await platform.GetTenantAdminAsync(PersonId);
        await platform.CreateTenantAdminAsync(TenantId, "Alex", "alex@firm", "Password1!");
        await platform.UpdateTenantAdminAsync(PersonId, "Alex B", "rv1");
        await platform.DisableTenantAdminAsync(PersonId, "rv1");
        await platform.EnableTenantAdminAsync(PersonId, "rv2");

        AssertRequest(
            api.Requests[0],
            "GET",
            $"/users/tenant-admins?page=1&pageSize=20&tenantId={TenantId}&enabledOnly=true&search=alex");
        AssertRequest(api.Requests[1], "GET", $"/users/tenant-admins/{PersonId}");
        AssertRequest(api.Requests[2], "POST", "/users/tenant-admins");
        Body(api.Requests[2]).GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        Body(api.Requests[2]).GetProperty("name").GetString().ShouldBe("Alex");
        Body(api.Requests[2]).GetProperty("email").GetString().ShouldBe("alex@firm");
        Body(api.Requests[2]).GetProperty("password").GetString().ShouldBe("Password1!");
        Body(api.Requests[2]).TryGetProperty("isActive", out _).ShouldBeFalse();
        AssertRequest(api.Requests[3], "PUT", $"/users/tenant-admins/{PersonId}");
        Body(api.Requests[3]).GetProperty("name").GetString().ShouldBe("Alex B");
        Body(api.Requests[3]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        Body(api.Requests[3]).TryGetProperty("email", out _).ShouldBeFalse();
        Body(api.Requests[3]).TryGetProperty("tenantId", out _).ShouldBeFalse();
        AssertRequest(api.Requests[4], "POST", $"/users/tenant-admins/{PersonId}/disable");
        Body(api.Requests[4]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        AssertRequest(api.Requests[5], "POST", $"/users/tenant-admins/{PersonId}/enable");
        Body(api.Requests[5]).GetProperty("rowVersion").GetString().ShouldBe("rv2");
    }

    [Test]
    public async Task TheTenantCalls_ReadAndSendCompliance_AndTheCreateSendsNone()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$$"""
            {"id":"{{{TenantId}}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External"],"isActive":true,"rowVersion":"rv1","compliance":{"reserved":true}}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{TenantId}}"}""");
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);
        await platform.UpdateTenantAsync(TenantId, "North", "NZD", ["External"], "rv1", compliance: new ComplianceItem(false));
        await platform.CreateTenantAsync("North", "north", "NZD", ["External"]);

        item.Compliance.ShouldBe(new ComplianceItem(true));
        var sent = Body(api.Requests[1]);
        sent.GetProperty("compliance").GetProperty("reserved").GetBoolean().ShouldBeFalse();
        sent.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        sent.GetProperty("name").GetString().ShouldBe("North");
        Body(api.Requests[2]).TryGetProperty("compliance", out _).ShouldBeFalse();
    }

    /// <summary>Back-office-due-diligence S1: the six due diligence members are read from the tenant item.</summary>
    [Test]
    public async Task TenantItem_ReadsTheSixDueDiligenceMembers()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, DueDiligenceTenantJson());
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);

        item.RiskRatings.ShouldBe([
            new RiskRatingItem("Low", "Low", false, null),
            new RiskRatingItem("High", "High", true, 12)
        ]);
        item.Screening.ShouldBe(new ScreeningSettingsItem("simulator", true, 30, "NZ", "New Zealand"));
        item.IdentityChecks.ShouldBe(new IdentityChecksItem(null, null, null));
        item.Review!.Changes.ShouldBe(["TaxResidencyChanged", "BankAccountName"]);
        item.Review.EnhancedReviewMonths.ShouldBe(12);
        item.Monitoring!.Rules.ShouldBe(["PayerName", "OwnerChange"]);
        item.Monitoring.ExpectedDepositsPercent.ShouldBe(new BandNumbersItem(200, 150, 100));
        item.Monitoring.InAndOutDays.ShouldBe(new BandNumbersItem(7, 14, 30));
        item.Monitoring.InAndOutPercent.ShouldBe(50);
        item.Monitoring.NewPayeeDays.ShouldBe(new BandNumbersItem(7, 14, 30));
        item.RecordKeeping.ShouldBe(new RecordKeepingItem(5, 30));
    }

    /// <summary>Back-office-due-diligence S2, S6 (BO-D2): a Save sends the name as read, the rowVersion and its own
    /// group whole, with every member of it, and nothing else of the tenant.</summary>
    [Test]
    public async Task UpdateTenantDueDiligence_SendsTheNameTheRowVersionAndOneGroup_AndNothingElse()
    {
        var api = new ScriptedHandler();
        for (var i = 0; i < 6; i++)
            api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);
        var bands = new BandNumbersItem(200, 150, 100);

        await platform.UpdateTenantDueDiligenceAsync(TenantId, "North", "rv1", new TenantDueDiligenceUpdate(
            RiskRatings: [new RiskRatingItem("Low", "Low", false, null), new RiskRatingItem("High", "High", true, 12)]));
        await platform.UpdateTenantDueDiligenceAsync(TenantId, "North", "rv2", new TenantDueDiligenceUpdate(
            Review: new ReviewSettingsItem([], null)));
        await platform.UpdateTenantDueDiligenceAsync(TenantId, "North", "rv3", new TenantDueDiligenceUpdate(
            Screening: new ScreeningSettingsInput(null, true, null)));
        await platform.UpdateTenantDueDiligenceAsync(TenantId, "North", "rv4", new TenantDueDiligenceUpdate(
            IdentityChecks: new IdentityChecksInput("simulator")));
        await platform.UpdateTenantDueDiligenceAsync(TenantId, "North", "rv5", new TenantDueDiligenceUpdate(
            Monitoring: new MonitoringSettingsItem([], bands, new BandNumbersItem(7, 14, 30), 50, new BandNumbersItem(1, 2, 3))));
        await platform.UpdateTenantDueDiligenceAsync(TenantId, "North", "rv6", new TenantDueDiligenceUpdate(
            RecordKeeping: new RecordKeepingItem(7, 45)));

        api.Requests.Count.ShouldBe(6);
        string[] members = ["riskRatings", "review", "screening", "identityChecks", "monitoring", "recordKeeping"];
        for (var i = 0; i < 6; i++)
        {
            AssertRequest(api.Requests[i], "PUT", $"/tenants/{TenantId}");
            var body = Body(api.Requests[i]);
            body.EnumerateObject().Select(member => member.Name).OrderBy(name => name, StringComparer.Ordinal)
                .ShouldBe(new[] { "name", "rowVersion", members[i] }.OrderBy(name => name, StringComparer.Ordinal));
            body.GetProperty("name").GetString().ShouldBe("North");
            body.GetProperty("rowVersion").GetString().ShouldBe($"rv{i + 1}");
        }

        var ratings = Body(api.Requests[0]).GetProperty("riskRatings").EnumerateArray().ToList();
        ratings.Count.ShouldBe(2);
        ratings[0].GetProperty("name").GetString().ShouldBe("Low");
        ratings[0].GetProperty("band").GetString().ShouldBe("Low");
        ratings[0].GetProperty("requiresEnhanced").GetBoolean().ShouldBeFalse();
        ratings[0].GetProperty("reviewMonths").ValueKind.ShouldBe(JsonValueKind.Null);
        ratings[1].GetProperty("requiresEnhanced").GetBoolean().ShouldBeTrue();
        ratings[1].GetProperty("reviewMonths").GetInt32().ShouldBe(12);

        var review = Body(api.Requests[1]).GetProperty("review");
        review.GetProperty("changes").GetArrayLength().ShouldBe(0);
        review.GetProperty("enhancedReviewMonths").ValueKind.ShouldBe(JsonValueKind.Null);

        var screening = Body(api.Requests[2]).GetProperty("screening");
        screening.EnumerateObject().Select(member => member.Name).ShouldBe(["connection", "approvalWaits", "repeatDays"]);
        screening.GetProperty("connection").ValueKind.ShouldBe(JsonValueKind.Null);
        screening.GetProperty("approvalWaits").GetBoolean().ShouldBeTrue();
        screening.GetProperty("repeatDays").ValueKind.ShouldBe(JsonValueKind.Null);

        var identityChecks = Body(api.Requests[3]).GetProperty("identityChecks");
        identityChecks.EnumerateObject().Select(member => member.Name).ShouldBe(["connection"]);
        identityChecks.GetProperty("connection").GetString().ShouldBe("simulator");

        var monitoring = Body(api.Requests[4]).GetProperty("monitoring");
        monitoring.EnumerateObject().Select(member => member.Name)
            .ShouldBe(["rules", "expectedDepositsPercent", "inAndOutDays", "inAndOutPercent", "newPayeeDays"]);
        monitoring.GetProperty("rules").GetArrayLength().ShouldBe(0);
        monitoring.GetProperty("expectedDepositsPercent").GetProperty("medium").GetInt32().ShouldBe(150);
        monitoring.GetProperty("inAndOutPercent").GetInt32().ShouldBe(50);
        monitoring.GetProperty("newPayeeDays").GetProperty("high").GetInt32().ShouldBe(3);

        var recordKeeping = Body(api.Requests[5]).GetProperty("recordKeeping");
        recordKeeping.GetProperty("retentionYears").GetInt32().ShouldBe(7);
        recordKeeping.GetProperty("reviewOverdueDays").GetInt32().ShouldBe(45);
    }

    /// <summary>Back-office-advice BO-A2: the advice settings are read from the item, and a Save sends the name as read, the
    /// rowVersion and <c>advice</c>, and nothing else of the tenant.</summary>
    [Test]
    public async Task AdviceSettings_AreReadFromTheItem_AndSentAlone()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$$"""
            {"id":"{{{TenantId}}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External"],"isActive":true,"rowVersion":"rv1",
             "advice":{"assignmentNeedsAdvice":true,"adviceMonths":18}}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);
        await platform.UpdateTenantAdviceAsync(TenantId, "North", "rv1", new AdviceSettingsItem(false, 6));

        item.Advice.ShouldBe(new AdviceSettingsItem(true, 18));
        api.Requests.Count.ShouldBe(2);
        AssertRequest(api.Requests[1], "PUT", $"/tenants/{TenantId}");
        var body = Body(api.Requests[1]);
        body.EnumerateObject().Select(member => member.Name).ShouldBe(["name", "rowVersion", "advice"], ignoreOrder: true);
        body.GetProperty("name").GetString().ShouldBe("North");
        body.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        body.GetProperty("advice").EnumerateObject().Select(member => member.Name)
            .ShouldBe(["assignmentNeedsAdvice", "adviceMonths"], ignoreOrder: true);
        body.GetProperty("advice").GetProperty("assignmentNeedsAdvice").GetBoolean().ShouldBeFalse();
        body.GetProperty("advice").GetProperty("adviceMonths").GetInt32().ShouldBe(6);
    }

    /// <summary>Back-office-advice BO-A20, BO-A21: the group Review of advice, whole, with null for an empty number.</summary>
    [Test]
    public async Task AdviceReviewSettings_AreReadFromTheItem_AndSentAlone()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$$"""
            {"id":"{{{TenantId}}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External"],"isActive":true,"rowVersion":"rv1",
             "adviceReview":{"reviewMonths":6,"riskProfileMonths":null,"kinds":["FactFindChanged"]}}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);
        await platform.UpdateTenantAdviceReviewAsync(
            TenantId, "North", "rv1", new AdviceReviewSettingsItem(null, 24, ["AssignedWithoutAdvice"]));

        (item.AdviceReview!.ReviewMonths, item.AdviceReview.RiskProfileMonths).ShouldBe((6, null));
        item.AdviceReview.Kinds.ShouldBe(["FactFindChanged"]);
        api.Requests.Count.ShouldBe(2);
        AssertRequest(api.Requests[1], "PUT", $"/tenants/{TenantId}");
        var body = Body(api.Requests[1]);
        body.EnumerateObject().Select(member => member.Name).ShouldBe(["name", "rowVersion", "adviceReview"], ignoreOrder: true);
        body.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        body.GetProperty("adviceReview").GetRawText()
            .ShouldBe("""{"reviewMonths":null,"riskProfileMonths":24,"kinds":["AssignedWithoutAdvice"]}""");
    }

    /// <summary>Back-office-advice BO-A5, BO-A7: the current version and one by its number.</summary>
    [Test]
    public async Task RiskQuestionnaire_IsRead_TheCurrentOneAndAVersion()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"version":2,"starting":false,"name":"Our questions","createdAt":"2026-12-22T02:13:00Z",
             "profiles":[{"name":"Low","description":null,"scoreFrom":0},{"name":"High","description":"More","scoreFrom":null}],
             "questions":[{"number":1,"kind":"Tolerance","text":"First?","answers":[{"number":1,"text":"No","score":0,"ceiling":null},{"number":2,"text":"Yes","score":4,"ceiling":null}]},
                          {"number":2,"kind":"Capacity","text":"Second?","answers":[{"number":1,"text":"Soon","score":null,"ceiling":"Low"},{"number":2,"text":"Later","score":null,"ceiling":null}]}],
             "lowestScore":0,"highestScore":4}
            """);
        api.Enqueue(HttpStatusCode.OK, """
            {"version":1,"starting":true,"name":"Starting example","createdAt":null,"profiles":[],"questions":[],"lowestScore":0,"highestScore":28}
            """);
        var platform = Create(api);

        var current = await platform.GetRiskQuestionnaireAsync(TenantId);
        var first = await platform.GetRiskQuestionnaireVersionAsync(TenantId, 1);

        api.Requests.Count.ShouldBe(2);
        AssertRequest(api.Requests[0], "GET", $"/tenants/{TenantId}/risk-questionnaire");
        AssertRequest(api.Requests[1], "GET", $"/tenants/{TenantId}/risk-questionnaire/versions/1");
        (current.Version, current.Starting, current.Name, current.LowestScore, current.HighestScore).ShouldBe((2, false, "Our questions", 0, 4));
        current.CreatedAt.ShouldBe(new DateTimeOffset(2026, 12, 22, 2, 13, 0, TimeSpan.Zero));
        current.Profiles.ShouldBe([new RiskProfileItem("Low", null, 0), new RiskProfileItem("High", "More", null)]);
        current.Questions.Select(question => (question.Number, question.Kind, question.Text))
            .ShouldBe([(1, "Tolerance", "First?"), (2, "Capacity", "Second?")]);
        current.Questions[1].Answers.ShouldBe([new RiskAnswerItem(1, "Soon", null, "Low"), new RiskAnswerItem(2, "Later", null, null)]);
        (first.Starting, first.CreatedAt).ShouldBe((true, (DateTimeOffset?)null));
    }

    /// <summary>Back-office-advice BO-A13: the whole document with <c>replaces</c>, and no member the server does not
    /// name.</summary>
    [Test]
    public async Task WriteRiskQuestionnaire_SendsTheWholeDocument_WithTheVersionItReplaces()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.WriteRiskQuestionnaireAsync(TenantId, new RiskQuestionnaireInput(
            "Our questions",
            [new RiskProfileItem("Low", null, 0), new RiskProfileItem("High", "More", 3)],
            [
                new RiskQuestionInput("Tolerance", "First?", [new RiskAnswerInput("No", 0, null), new RiskAnswerInput("Yes", 4, null)]),
                new RiskQuestionInput("Capacity", "Second?", [new RiskAnswerInput("Soon", null, "Low"), new RiskAnswerInput("Later", null, null)])
            ],
            4));

        api.Requests.Count.ShouldBe(1);
        AssertRequest(api.Requests[0], "PUT", $"/tenants/{TenantId}/risk-questionnaire");
        api.Requests[0].Body.ShouldBe(
            """{"name":"Our questions","profiles":[{"name":"Low","description":null,"scoreFrom":0},{"name":"High","description":"More","scoreFrom":3}],"questions":[{"kind":"Tolerance","text":"First?","answers":[{"text":"No","score":0,"ceiling":null},{"text":"Yes","score":4,"ceiling":null}]},{"kind":"Capacity","text":"Second?","answers":[{"text":"Soon","score":null,"ceiling":"Low"},{"text":"Later","score":null,"ceiling":null}]}],"replaces":4}""");
    }

    /// <summary>Back-office-advice BO-A17 to BO-A19: the current assumptions, one version of them, and a write.</summary>
    [Test]
    public async Task ProjectionAssumptions_AreReadAndWritten()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"version":2,"starting":false,"createdAt":"2026-12-22T02:13:00Z","basis":"Our view.","inflationPercent":2.00,
             "contributionGrowthPercent":3.00,"spendingReturnPercent":2.50,
             "returns":[{"profile":"Low","percent":2.25,"onList":true},{"profile":"Gone","percent":4.00,"onList":false}],
             "profilesWithoutReturn":["High"]}
            """);
        api.Enqueue(HttpStatusCode.OK, """
            {"version":1,"starting":true,"createdAt":null,"basis":null,"inflationPercent":2,"contributionGrowthPercent":3.5,
             "spendingReturnPercent":2.5,"returns":[],"profilesWithoutReturn":[]}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var current = await platform.GetProjectionAssumptionsAsync(TenantId);
        var first = await platform.GetProjectionAssumptionsVersionAsync(TenantId, 1);
        await platform.WriteProjectionAssumptionsAsync(
            TenantId, new ProjectionAssumptionsInput(2, null, 2m, 3m, 2.5m, [new ProfileReturnInput("Low", 2.25m)]));

        api.Requests.Count.ShouldBe(3);
        AssertRequest(api.Requests[0], "GET", $"/tenants/{TenantId}/projection-assumptions");
        AssertRequest(api.Requests[1], "GET", $"/tenants/{TenantId}/projection-assumptions/versions/1");
        AssertRequest(api.Requests[2], "PUT", $"/tenants/{TenantId}/projection-assumptions");
        (current.Version, current.Starting, current.Basis, current.InflationPercent, current.ContributionGrowthPercent, current.SpendingReturnPercent)
            .ShouldBe((2, false, "Our view.", 2m, 3m, 2.5m));
        current.Returns.ShouldBe([new ProfileReturnItem("Low", 2.25m, true), new ProfileReturnItem("Gone", 4m, false)]);
        current.ProfilesWithoutReturn.ShouldBe(["High"]);
        (first.Starting, first.CreatedAt).ShouldBe((true, (DateTimeOffset?)null));
        api.Requests[2].Body.ShouldBe(
            """{"replaces":2,"basis":null,"inflationPercent":2,"contributionGrowthPercent":3,"spendingReturnPercent":2.5,"returns":[{"profile":"Low","percent":2.25}]}""");
    }

    /// <summary>Back-office-disclosure BO-DS6: the disclosure setting is read from the item and sent alone.</summary>
    [Test]
    public async Task DisclosureSetting_IsReadFromTheItem_AndSentAlone()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$$"""
            {"id":"{{{TenantId}}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External"],"isActive":true,"rowVersion":"rv1",
             "disclosure":{"adviceNeedsDisclosure":true}}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);
        await platform.UpdateTenantDisclosureAsync(TenantId, "North", "rv1", new DisclosureSettingsItem(false));

        item.Disclosure.ShouldBe(new DisclosureSettingsItem(true));
        api.Requests.Count.ShouldBe(2);
        AssertRequest(api.Requests[1], "PUT", $"/tenants/{TenantId}");
        var body = Body(api.Requests[1]);
        body.EnumerateObject().Select(member => member.Name).ShouldBe(["name", "rowVersion", "disclosure"], ignoreOrder: true);
        body.GetProperty("name").GetString().ShouldBe("North");
        body.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        body.GetProperty("disclosure").GetRawText().ShouldBe("""{"adviceNeedsDisclosure":false}""");
    }

    /// <summary>Back-office-disclosure BO-DS8: no other write of a tenant says anything of its disclosure setting.</summary>
    [Test]
    public async Task OtherWritesOfATenant_SendNoDisclosure()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.UpdateTenantAdviceAsync(TenantId, "North", "rv1", new AdviceSettingsItem(true, 12));
        await platform.UpdateTenantAdviceReviewAsync(TenantId, "North", "rv1", new AdviceReviewSettingsItem(12, 36, []));

        api.Requests.Count.ShouldBe(2);
        api.Requests.ShouldAllBe(request => !Body(request).EnumerateObject().Any(member => member.Name == "disclosure"));
    }

    /// <summary>Back-office-disclosure BO-DS1 to BO-DS5, BO-DS9, BO-DS14: the current statement with its fee schedules and its
    /// versions, one version with neither, and a write of the whole document.</summary>
    [Test]
    public async Task DisclosureStatement_IsReadAndWritten()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"version":2,"writtenAt":"2027-03-10T01:50:00Z","changeNote":"The fee rises.",
             "sections":[{"section":"Products","stage":"NatureAndScope","text":"Our own portfolios.","changedIn":1},
                         {"section":"Fees","stage":"NatureAndScope","text":"No fee for the advice.","changedIn":2},
                         {"section":"Duties","stage":"Advice","text":null,"changedIn":null}],
             "advisoryFeeSchedules":[{"currency":"NZD","effectiveFrom":"2026-01-18","bands":[{"from":0,"ratePercent":1.0},{"from":500000,"ratePercent":0.75}]}],
             "versions":[{"version":2,"writtenAt":"2027-03-10T01:50:00Z","materialChanges":["Fees"],"changeNote":"The fee rises."},
                         {"version":1,"writtenAt":"2026-12-21T03:00:00Z","materialChanges":["Products","Fees"],"changeNote":null}]}
            """);
        api.Enqueue(HttpStatusCode.OK, """
            {"version":1,"writtenAt":"2026-12-21T03:00:00Z","changeNote":null,
             "sections":[{"section":"Products","stage":"NatureAndScope","text":"Our own portfolios.","changedIn":1}]}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var current = await platform.GetDisclosureStatementAsync(TenantId);
        var first = await platform.GetDisclosureStatementVersionAsync(TenantId, 1);
        await platform.WriteDisclosureStatementAsync(
            TenantId, new DisclosureStatementInput(2, [new DisclosureSectionInput("Products", "Our own portfolios.")], ["Products"], null));

        api.Requests.Count.ShouldBe(3);
        AssertRequest(api.Requests[0], "GET", $"/tenants/{TenantId}/disclosure-statement");
        AssertRequest(api.Requests[1], "GET", $"/tenants/{TenantId}/disclosure-statement/versions/1");
        AssertRequest(api.Requests[2], "PUT", $"/tenants/{TenantId}/disclosure-statement");
        (current.Version, current.WrittenAt, current.ChangeNote)
            .ShouldBe((2, new DateTimeOffset(2027, 3, 10, 1, 50, 0, TimeSpan.Zero), "The fee rises."));
        current.Sections.ShouldBe(
        [
            new DisclosureSectionItem("Products", "NatureAndScope", "Our own portfolios.", 1),
            new DisclosureSectionItem("Fees", "NatureAndScope", "No fee for the advice.", 2),
            new DisclosureSectionItem("Duties", "Advice", null, null)
        ]);
        var schedule = current.AdvisoryFeeSchedules!.ShouldHaveSingleItem();
        (schedule.Currency, schedule.EffectiveFrom).ShouldBe(("NZD", new DateOnly(2026, 1, 18)));
        schedule.Bands.ShouldBe([new DisclosureFeeBandItem(0m, 1m), new DisclosureFeeBandItem(500_000m, 0.75m)]);
        current.Versions!.Select(version => (version.Version, string.Join(",", version.MaterialChanges), version.ChangeNote))
            .ShouldBe([(2, "Fees", "The fee rises."), (1, "Products,Fees", null)]);
        (first.Version, first.AdvisoryFeeSchedules, first.Versions).ShouldBe((1, null, null));
        api.Requests[2].Body.ShouldBe(
            """{"replaces":2,"sections":[{"section":"Products","text":"Our own portfolios."}],"materialChanges":["Products"],"changeNote":null}""");
    }

    /// <summary>Back-office-advice BO-A12: every portfolio of the tenant, page after page, with its suited
    /// profiles.</summary>
    [Test]
    public async Task ListPortfolios_ReadsEveryPageOfTheTenant()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{PersonId}}","name":"Growth 80/20","suitedProfiles":[{"name":"Growth","onList":true},{"name":"Bold","onList":false}]}],"page":1,"pageSize":100,"totalCount":2}
            """);
        api.Enqueue(HttpStatusCode.OK, $$"""{"items":[{"id":"{{ReportId}}","name":"Income","suitedProfiles":[]}],"page":2,"pageSize":100,"totalCount":2}""");
        var platform = Create(api);

        var portfolios = await platform.ListPortfoliosAsync(TenantId);

        api.Requests.Count.ShouldBe(2);
        AssertRequest(api.Requests[0], "GET", $"/portfolios?tenantId={TenantId}&page=1&pageSize=100");
        AssertRequest(api.Requests[1], "GET", $"/portfolios?tenantId={TenantId}&page=2&pageSize=100");
        portfolios.Select(portfolio => portfolio.Name).ShouldBe(["Growth 80/20", "Income"]);
        portfolios[0].SuitedProfiles.ShouldBe([new SuitedProfileItem("Growth", true), new SuitedProfileItem("Bold", false)]);
    }

    /// <summary>Due-diligence-screening R7, due-diligence-identity-checks R7 (BO-D18): the two lists of providers.</summary>
    [Test]
    public async Task ProviderConnections_ReadTheTwoLists_WithTheirChecks()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[
              {"name":"simulator","adapter":"Simulator","country":"NZ","countryName":"New Zealand",
               "checks":{"lastSucceededAt":"2026-12-18T02:13:00Z","lastFailedAt":null,"lastFailure":null}},
              {"name":"other","adapter":"Simulator","country":"XK","countryName":null,"checks":null}
            ],"page":1,"pageSize":20,"totalCount":2}
            """);
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[
              {"name":"simulator","adapter":"Simulator","country":"NZ","countryName":"New Zealand",
               "checks":{"lastSucceededAt":null,"lastFailedAt":"2026-12-18T02:14:00Z","lastFailure":"Timeout"}}
            ],"page":1,"pageSize":20,"totalCount":1}
            """);
        var platform = Create(api);

        var screening = await platform.ListScreeningConnectionsAsync();
        var identityChecks = await platform.ListIdentityCheckConnectionsAsync();

        screening.ShouldBe([
            new ScreeningConnectionItem("simulator", "Simulator", "NZ", "New Zealand",
                new ProviderChecksItem(new DateTimeOffset(2026, 12, 18, 2, 13, 0, TimeSpan.Zero), null, null)),
            new ScreeningConnectionItem("other", "Simulator", "XK", null, null)
        ]);
        identityChecks.ShouldBe([
            new IdentityCheckConnectionItem("simulator", "Simulator", "NZ", "New Zealand",
                new ProviderChecksItem(null, new DateTimeOffset(2026, 12, 18, 2, 14, 0, TimeSpan.Zero), "Timeout"))
        ]);
        AssertRequest(api.Requests[0], "GET", "/screening-connections");
        AssertRequest(api.Requests[1], "GET", "/identity-check-connections");
    }

    [Test]
    public async Task ComplianceOfficerCalls_UseTheirRoutes_WithTheRowVersion()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        api.Enqueue(HttpStatusCode.OK, AdminJson());
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{PersonId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.ListComplianceOfficersAsync(1, 20, TenantId, true, "morgan");
        var item = await platform.GetComplianceOfficerAsync(PersonId);
        await platform.CreateComplianceOfficerAsync(TenantId, "Morgan", "morgan@firm", "Password1!");
        await platform.UpdateComplianceOfficerAsync(PersonId, "Morgan R", "rv1");
        await platform.DisableComplianceOfficerAsync(PersonId, "rv1");
        await platform.EnableComplianceOfficerAsync(PersonId, "rv2");

        item.Id.ShouldBe(PersonId);
        AssertRequest(
            api.Requests[0],
            "GET",
            $"/users/compliance-officers?page=1&pageSize=20&tenantId={TenantId}&enabledOnly=true&search=morgan");
        AssertRequest(api.Requests[1], "GET", $"/users/compliance-officers/{PersonId}");
        AssertRequest(api.Requests[2], "POST", "/users/compliance-officers");
        Body(api.Requests[2]).GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        Body(api.Requests[2]).GetProperty("name").GetString().ShouldBe("Morgan");
        Body(api.Requests[2]).GetProperty("email").GetString().ShouldBe("morgan@firm");
        Body(api.Requests[2]).GetProperty("password").GetString().ShouldBe("Password1!");
        AssertRequest(api.Requests[3], "PUT", $"/users/compliance-officers/{PersonId}");
        Body(api.Requests[3]).GetProperty("name").GetString().ShouldBe("Morgan R");
        Body(api.Requests[3]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        Body(api.Requests[3]).TryGetProperty("email", out _).ShouldBeFalse();
        AssertRequest(api.Requests[4], "POST", $"/users/compliance-officers/{PersonId}/disable");
        Body(api.Requests[4]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        AssertRequest(api.Requests[5], "POST", $"/users/compliance-officers/{PersonId}/enable");
        Body(api.Requests[5]).GetProperty("rowVersion").GetString().ShouldBe("rv2");
    }

    [Test]
    public async Task ReportGrantCalls_UseTheExistingShapes()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, "[]");
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{ReportId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        (await platform.ListReportGrantsAsync(TenantId)).ShouldBeEmpty();
        await platform.GrantReportAsync(TenantId, ReportId);
        await platform.RevokeReportAsync(TenantId, ReportId);

        AssertRequest(api.Requests[0], "GET", $"/tenants/{TenantId}/reports");
        AssertRequest(api.Requests[1], "POST", $"/tenants/{TenantId}/reports");
        Body(api.Requests[1]).GetProperty("reportId").GetGuid().ShouldBe(ReportId);
        AssertRequest(api.Requests[2], "DELETE", $"/tenants/{TenantId}/reports/{ReportId}");
        api.Requests[2].Body.ShouldBeNullOrEmpty();
    }

    [Test]
    public async Task ClientMoneyAccountCalls_UseTheTenantRoutes_AndSendTheRowVersion()
    {
        var rowId = Guid.Parse("88888888-8888-8888-8888-888888888888");
        var item = $$"""
            {"id":"{{rowId}}","tenantId":"{{TenantId}}","currency":"USD","bankName":"Simulator Bank","accountName":"North Trust","accountNumber":"02-0100","bankConnection":"simulator","isActive":true,"bankFeed":{"lastSucceededAt":"2026-11-20T02:01:07Z","lastFailedAt":null,"lastFailure":null},"rowVersion":"rv1","created":"2026-11-19T03:00:00+00:00"}
            """;
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""{"items":[{{item}}],"page":1,"pageSize":100,"totalCount":1}""");
        api.Enqueue(HttpStatusCode.OK, item);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{rowId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var listed = (await platform.ListClientMoneyAccountsAsync(TenantId)).ShouldHaveSingleItem();
        var fetched = await platform.GetClientMoneyAccountAsync(TenantId, rowId);
        var created = await platform.CreateClientMoneyAccountAsync(TenantId, "USD", "Simulator Bank", "North Trust", "02-0100", "simulator");
        await platform.DisableClientMoneyAccountAsync(TenantId, rowId, "rv1");
        await platform.EnableClientMoneyAccountAsync(TenantId, rowId, "rv2");

        listed.Id.ShouldBe(rowId);
        listed.Currency.ShouldBe("USD");
        listed.BankName.ShouldBe("Simulator Bank");
        listed.AccountName.ShouldBe("North Trust");
        listed.AccountNumber.ShouldBe("02-0100");
        listed.IsActive.ShouldBeTrue();
        listed.RowVersion.ShouldBe("rv1");
        listed.BankConnection.ShouldBe("simulator");
        listed.BankFeed.ShouldNotBeNull().LastSucceededAt.ShouldBe(new DateTimeOffset(2026, 11, 20, 2, 1, 7, TimeSpan.Zero));
        listed.BankFeed.LastFailure.ShouldBeNull();
        fetched.Id.ShouldBe(rowId);
        created.ShouldBe(rowId);
        AssertRequest(api.Requests[0], "GET", $"/tenants/{TenantId}/client-money-accounts?pageSize=100");
        AssertRequest(api.Requests[1], "GET", $"/tenants/{TenantId}/client-money-accounts/{rowId}");
        AssertRequest(api.Requests[2], "POST", $"/tenants/{TenantId}/client-money-accounts");
        var body = Body(api.Requests[2]);
        body.GetProperty("currency").GetString().ShouldBe("USD");
        body.GetProperty("bankName").GetString().ShouldBe("Simulator Bank");
        body.GetProperty("accountName").GetString().ShouldBe("North Trust");
        body.GetProperty("accountNumber").GetString().ShouldBe("02-0100");
        body.GetProperty("bankConnection").GetString().ShouldBe("simulator");
        body.EnumerateObject().Count().ShouldBe(5);
        AssertRequest(api.Requests[3], "POST", $"/tenants/{TenantId}/client-money-accounts/{rowId}/disable");
        Body(api.Requests[3]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        AssertRequest(api.Requests[4], "POST", $"/tenants/{TenantId}/client-money-accounts/{rowId}/enable");
        Body(api.Requests[4]).GetProperty("rowVersion").GetString().ShouldBe("rv2");
    }

    [Test]
    public async Task SafekeepingAccountCalls_UseTheTenantRoutes_AndSendTheRowVersion()
    {
        // In-kind transfers BO30.
        var rowId = Guid.Parse("88888888-8888-8888-8888-8888888888bb");
        var item = $$"""
            {"id":"{{rowId}}","currency":"USD","custodianName":"Simulator Custody","accountName":"Demo Advisory Nominees","accountNumber":"SIM-DEMO-CUSTODY-USD","custodianConnection":"simulator","isActive":true,"custodianFeed":{"lastSucceededAt":"2026-11-24T02:01:07Z","lastFailedAt":null,"lastFailure":null,"positionsAt":"2026-11-24T02:01:00Z"},"rowVersion":"rv1"}
            """;
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""{"items":[{{item}}],"page":1,"pageSize":100,"totalCount":1}""");
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{rowId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var listed = (await platform.ListSafekeepingAccountsAsync(TenantId)).ShouldHaveSingleItem();
        var created = await platform.CreateSafekeepingAccountAsync(
            TenantId, "USD", "Simulator Custody", "Demo Advisory Nominees", "SIM-DEMO-CUSTODY-USD", "simulator");
        await platform.DisableSafekeepingAccountAsync(TenantId, rowId, "rv1");
        await platform.EnableSafekeepingAccountAsync(TenantId, rowId, "rv2");

        listed.Id.ShouldBe(rowId);
        listed.CustodianName.ShouldBe("Simulator Custody");
        listed.AccountNumber.ShouldBe("SIM-DEMO-CUSTODY-USD");
        listed.CustodianConnection.ShouldBe("simulator");
        listed.RowVersion.ShouldBe("rv1");
        listed.CustodianFeed.ShouldNotBeNull().PositionsAt.ShouldBe(new DateTimeOffset(2026, 11, 24, 2, 1, 0, TimeSpan.Zero));
        created.ShouldBe(rowId);
        AssertRequest(api.Requests[0], "GET", $"/tenants/{TenantId}/safekeeping-accounts?pageSize=100");
        AssertRequest(api.Requests[1], "POST", $"/tenants/{TenantId}/safekeeping-accounts");
        var body = Body(api.Requests[1]);
        body.GetProperty("currency").GetString().ShouldBe("USD");
        body.GetProperty("custodianName").GetString().ShouldBe("Simulator Custody");
        body.GetProperty("accountName").GetString().ShouldBe("Demo Advisory Nominees");
        body.GetProperty("accountNumber").GetString().ShouldBe("SIM-DEMO-CUSTODY-USD");
        body.GetProperty("custodianConnection").GetString().ShouldBe("simulator");
        body.EnumerateObject().Count().ShouldBe(5);
        AssertRequest(api.Requests[2], "POST", $"/tenants/{TenantId}/safekeeping-accounts/{rowId}/disable");
        Body(api.Requests[2]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        AssertRequest(api.Requests[3], "POST", $"/tenants/{TenantId}/safekeeping-accounts/{rowId}/enable");
        Body(api.Requests[3]).GetProperty("rowVersion").GetString().ShouldBe("rv2");
    }

    [Test]
    public async Task CustodianConnections_ReadsTheList()
    {
        // In-kind transfers BO31.
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """{"items":[{"name":"simulator","adapter":"Simulator"}],"page":1,"pageSize":20,"totalCount":1}""");
        var platform = Create(api);

        var connections = await platform.ListCustodianConnectionsAsync();

        connections.ShouldBe([new CustodianConnectionItem("simulator", "Simulator")]);
        AssertRequest(api.Requests[0], "GET", "/custodian-connections");
    }

    [Test]
    public async Task BankConnections_ReadsTheList()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """{"items":[{"name":"simulator","adapter":"Simulator"}],"page":1,"pageSize":20,"totalCount":1}""");
        var platform = Create(api);

        var connections = await platform.ListBankConnectionsAsync();

        connections.ShouldBe([new BankConnectionItem("simulator", "Simulator")]);
        AssertRequest(api.Requests[0], "GET", "/bank-connections");
    }

    [Test]
    public async Task Tenant_CarriesTheBrokerConnection_OnTheItem_OnCreate_AndOnUpdateOnlyWhenGiven()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, TenantJson().Replace("\"isActive\"", "\"brokerConnection\":\"simulator\",\"isActive\""));
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{TenantId}}"}""");
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{TenantId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetTenantAsync(TenantId);
        await platform.CreateTenantAsync("North", "north", "NZD", ["Custodial"], "simulator");
        await platform.CreateTenantAsync("South", "south", "NZD", ["Custodial"]);
        await platform.UpdateTenantAsync(TenantId, "North Ltd", "NZD", ["Custodial"], "rv1", "other-broker");
        await platform.UpdateTenantAsync(TenantId, "North Ltd", "NZD", ["Custodial"], "rv2");

        item.BrokerConnection.ShouldBe("simulator");
        Body(api.Requests[1]).GetProperty("brokerConnection").GetString().ShouldBe("simulator");
        Body(api.Requests[2]).GetProperty("brokerConnection").ValueKind.ShouldBe(JsonValueKind.Null);
        Body(api.Requests[3]).GetProperty("brokerConnection").GetString().ShouldBe("other-broker");
        Body(api.Requests[3]).GetProperty("rowVersion").GetString().ShouldBe("rv1");
        Body(api.Requests[4]).GetProperty("brokerConnection").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task BrokerConnections_ReadsTheListWithTheReportsState()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[
              {"name":"simulator","adapter":"Simulator",
               "reports":{"lastSucceededAt":"2026-11-23T02:13:00Z","lastFailedAt":"2026-11-23T02:14:00Z","lastFailure":"InvalidItem"}},
              {"name":"other","adapter":"Simulator","reports":null}
            ],"page":1,"pageSize":20,"totalCount":2}
            """);
        var platform = Create(api);

        var connections = await platform.ListBrokerConnectionsAsync();

        connections.ShouldBe([
            new BrokerConnectionItem("simulator", "Simulator", new BrokerFeedState(
                new DateTimeOffset(2026, 11, 23, 2, 13, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 23, 2, 14, 0, TimeSpan.Zero), "InvalidItem")),
            new BrokerConnectionItem("other", "Simulator", null)
        ]);
        AssertRequest(api.Requests[0], "GET", "/broker-connections");
    }

    [Test]
    public async Task ExecutionReports_ReadsTheNewestTwenty_WithTheStatusFilter()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[{"id":"5a1c0000-0000-0000-0000-0000000000c7","connection":"simulator","outsideId":"w-X1","kind":null,
              "clientOrderId":"2c0c8e1e-7c7c-4d55-9b53-0b8f5d3f6a11","brokerOrderId":"w-O1","quantity":4,"price":100.12,
              "tradeDate":"2026-11-23","settlementDate":"2026-11-25","contractNote":"CN-1","fillOutsideId":null,"settledDate":null,
              "reason":null,"receivedAt":"2026-11-23T02:13:00Z","status":"Skipped","skipReason":"UnsupportedKind",
              "processedAt":"2026-11-23T02:13:01Z"}],"page":1,"pageSize":20,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        var platform = Create(api);

        var items = await platform.ListExecutionReportsAsync(null);
        await platform.ListExecutionReportsAsync("Skipped");

        var item = items.ShouldHaveSingleItem();
        (item.OutsideId, item.Kind, item.Quantity, item.Price, item.TradeDate, item.Status, item.SkipReason).ShouldBe(
            ("w-X1", (string?)null, (decimal?)4m, (decimal?)100.12m, (DateOnly?)new DateOnly(2026, 11, 23), "Skipped", (string?)"UnsupportedKind"));
        AssertRequest(api.Requests[0], "GET", "/execution-reports?page=1&pageSize=20");
        AssertRequest(api.Requests[1], "GET", "/execution-reports?page=1&pageSize=20&status=Skipped");
    }

    [Test]
    public async Task MarketDataConnections_ReadsTheListWithTheFeedState()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[
              {"name":"simulator","adapter":"Simulator","symbolSuffix":".SIM",
               "prices":{"lastSucceededAt":"2026-11-22T03:15:01Z","lastFailedAt":null,"lastFailure":null},
               "corporateActions":{"lastSucceededAt":null,"lastFailedAt":"2026-11-22T03:15:01Z","lastFailure":"InvalidItem"}},
              {"name":"other","adapter":"Simulator","symbolSuffix":".OTH","prices":null,"corporateActions":null}
            ],"page":1,"pageSize":20,"totalCount":2}
            """);
        var platform = Create(api);

        var connections = await platform.ListMarketDataConnectionsAsync();

        connections.ShouldBe([
            new MarketDataConnectionItem("simulator", "Simulator", ".SIM",
                new MarketDataFeed(new DateTimeOffset(2026, 11, 22, 3, 15, 1, TimeSpan.Zero), null, null),
                new MarketDataFeed(null, new DateTimeOffset(2026, 11, 22, 3, 15, 1, TimeSpan.Zero), "InvalidItem")),
            new MarketDataConnectionItem("other", "Simulator", ".OTH", null, null)
        ]);
        AssertRequest(api.Requests[0], "GET", "/market-data-connections");
    }

    [Test]
    public async Task CorporateActionAnnouncements_ReadsTheNewestTwenty_WithTheStatusFilter()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[{"id":"5a1c0000-0000-0000-0000-0000000000c7","connection":"simulator","outsideId":"w-CA1-V1","partyActionId":"w-CA1",
              "version":1,"partyStatus":"Announced","symbol":"ACME.SIM","currency":"USD","kind":null,"ratioNew":2,"ratioHeld":1,
              "exDate":"2026-11-24","recordDate":null,"paymentDate":null,"receivedAt":"2026-11-22T03:15:02Z","status":"Skipped",
              "skipReason":"UnsupportedKind","processedAt":"2026-11-22T03:15:03Z"}],"page":1,"pageSize":20,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        var platform = Create(api);

        var items = await platform.ListCorporateActionAnnouncementsAsync(null);
        await platform.ListCorporateActionAnnouncementsAsync("Skipped");

        var item = items.ShouldHaveSingleItem();
        (item.OutsideId, item.Kind, item.Status, item.SkipReason, item.ExDate).ShouldBe(
            ("w-CA1-V1", (string?)null, "Skipped", (string?)"UnsupportedKind", new DateOnly(2026, 11, 24)));
        AssertRequest(api.Requests[0], "GET", "/corporate-action-announcements?page=1&pageSize=20");
        AssertRequest(api.Requests[1], "GET", "/corporate-action-announcements?page=1&pageSize=20&status=Skipped");
    }

    [Test]
    public async Task InstrumentCalls_ListUsesTenantAndFilters()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{instrumentId}}","tenantId":"{{TenantId}}","symbol":"VTI","name":"Vanguard","quoteCurrency":"USD","isActive":true,"rowVersion":"rv1"}],"page":1,"pageSize":20,"totalCount":1}
            """);
        var platform = Create(api);

        var page = await platform.ListInstrumentsAsync(1, 20, TenantId, true, "vti");

        var item = page.Items.ShouldHaveSingleItem();
        item.Id.ShouldBe(instrumentId);
        item.TenantId.ShouldBe(TenantId);
        item.Symbol.ShouldBe("VTI");
        item.Name.ShouldBe("Vanguard");
        item.QuoteCurrency.ShouldBe("USD");
        item.IsActive.ShouldBeTrue();
        item.RowVersion.ShouldBe("rv1");
        page.Page.ShouldBe(1);
        page.PageSize.ShouldBe(20);
        page.TotalCount.ShouldBe(1);
        AssertRequest(
            api.Requests[0],
            "GET",
            $"/instruments?tenantId={TenantId}&page=1&pageSize=20&enabledOnly=true&search=vti");
    }

    [Test]
    public async Task InstrumentCalls_CreateSendsTenantSymbolNameAndQuoteCurrency()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{instrumentId}}"}""");
        var platform = Create(api);

        var id = await platform.CreateInstrumentAsync(TenantId, "vti", "Vanguard", "usd");

        id.ShouldBe(instrumentId);
        AssertRequest(api.Requests[0], "POST", "/instruments");
        var body = Body(api.Requests[0]);
        body.GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        body.GetProperty("symbol").GetString().ShouldBe("vti");
        body.GetProperty("name").GetString().ShouldBe("Vanguard");
        body.GetProperty("quoteCurrency").GetString().ShouldBe("usd");
        body.EnumerateObject().Count().ShouldBe(4);
    }

    [Test]
    public async Task InstrumentCalls_GetAndRenameUseTheInstrumentIdOnly()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, InstrumentJson(instrumentId));
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetInstrumentAsync(instrumentId);
        await platform.UpdateInstrumentAsync(instrumentId, "VOO", "Vanguard 500", "rv1");

        item.Symbol.ShouldBe("VTI");
        item.QuoteCurrency.ShouldBe("USD");
        item.RowVersion.ShouldBe("rv1");
        AssertRequest(api.Requests[0], "GET", $"/instruments/{instrumentId}");
        api.Requests[0].Path.ShouldNotContain("tenantId");
        AssertRequest(api.Requests[1], "PUT", $"/instruments/{instrumentId}");
        var body = Body(api.Requests[1]);
        body.GetProperty("symbol").GetString().ShouldBe("VOO");
        body.GetProperty("name").GetString().ShouldBe("Vanguard 500");
        body.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        body.TryGetProperty("quoteCurrency", out _).ShouldBeFalse();
        body.TryGetProperty("tenantId", out _).ShouldBeFalse();
        body.TryGetProperty("isActive", out _).ShouldBeFalse();
        body.EnumerateObject().Count().ShouldBe(3);
    }

    [Test]
    public async Task InstrumentCalls_GetReadsTheTaxAttributes()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"id":"{{instrumentId}}","tenantId":"{{TenantId}}","symbol":"BHP","name":"BHP Group","quoteCurrency":"AUD","isActive":true,"marketDataConnection":null,"issuerCountry":"AU","fifTreatments":[{"taxYear":2027,"treatment":"ExemptAsxListed","note":"Checked."}],"rowVersion":"rv1"}
            """);
        var platform = Create(api);

        var item = await platform.GetInstrumentAsync(instrumentId);

        item.IssuerCountry.ShouldBe("AU");
        item.FifTreatments.ShouldNotBeNull().ShouldBe([new FifTreatmentItem(2027, "ExemptAsxListed", "Checked.")]);
    }

    // Portfolio-purpose BO-I13, BO-I15: the rows and the note are read, and sent with the rowVersion and nothing else.
    [Test]
    public async Task InstrumentCalls_ReadAndSetTheAssetCategories()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"id":"{{instrumentId}}","tenantId":"{{TenantId}}","symbol":"BAL","name":"Balanced Fund","quoteCurrency":"NZD","isActive":true,"assetCategories":[{"category":"InternationalEquities","percent":60},{"category":"Other","percent":40}],"assetCategoryNote":"Forestry.","rowVersion":"rv1"}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var item = await platform.GetInstrumentAsync(instrumentId);
        await platform.SetInstrumentAssetCategoriesAsync(instrumentId,
            [new AssetCategoryItem("InternationalEquities", 60), new AssetCategoryItem(null, null)], "Forestry.", "rv1");
        await platform.SetInstrumentAssetCategoriesAsync(instrumentId, [], null, "rv2");

        item.AssetCategories.ShouldNotBeNull()
            .ShouldBe([new AssetCategoryItem("InternationalEquities", 60), new AssetCategoryItem("Other", 40)]);
        item.AssetCategoryNote.ShouldBe("Forestry.");
        api.Requests.Count.ShouldBe(3);
        AssertRequest(api.Requests[1], "PUT", $"/instruments/{instrumentId}/asset-categories");
        var body = Body(api.Requests[1]);
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["assetCategories", "assetCategoryNote", "rowVersion"]);
        body.GetProperty("assetCategoryNote").GetString().ShouldBe("Forestry.");
        body.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        var rows = body.GetProperty("assetCategories").EnumerateArray().ToList();
        rows.Count.ShouldBe(2);
        rows[0].EnumerateObject().Select(property => property.Name).ShouldBe(["category", "percent"]);
        rows[0].GetProperty("category").GetString().ShouldBe("InternationalEquities");
        rows[0].GetProperty("percent").GetDecimal().ShouldBe(60m);
        rows[1].GetProperty("percent").ValueKind.ShouldBe(JsonValueKind.Null);

        var cleared = Body(api.Requests[2]);
        cleared.GetProperty("assetCategories").GetArrayLength().ShouldBe(0);
        cleared.GetProperty("assetCategoryNote").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    // Instrument-tax-attributes BO-I11: the country, every line and the rowVersion, and nothing else.
    [Test]
    public async Task InstrumentCalls_SetTaxAttributesSendsTheCountryEveryLineAndTheRowVersion()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.SetInstrumentTaxAttributesAsync(instrumentId, "AU",
        [
            new FifTreatmentItem(2027, "ExemptAsxListed", "Checked."),
            new FifTreatmentItem(2028, "ExemptOther", null)
        ], "rv1");
        await platform.SetInstrumentTaxAttributesAsync(instrumentId, null, [], "rv2");

        api.Requests.Count.ShouldBe(2);
        AssertRequest(api.Requests[0], "PUT", $"/instruments/{instrumentId}/tax-attributes");
        var body = Body(api.Requests[0]);
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["issuerCountry", "fifTreatments", "rowVersion"]);
        body.GetProperty("issuerCountry").GetString().ShouldBe("AU");
        body.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        var rows = body.GetProperty("fifTreatments").EnumerateArray().ToList();
        rows.Count.ShouldBe(2);
        rows[0].GetProperty("taxYear").GetInt32().ShouldBe(2027);
        rows[0].GetProperty("treatment").GetString().ShouldBe("ExemptAsxListed");
        rows[0].GetProperty("note").GetString().ShouldBe("Checked.");
        rows[1].GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        rows[0].EnumerateObject().Count().ShouldBe(3);

        var cleared = Body(api.Requests[1]);
        cleared.GetProperty("issuerCountry").ValueKind.ShouldBe(JsonValueKind.Null);
        cleared.GetProperty("fifTreatments").GetArrayLength().ShouldBe(0);
        cleared.GetProperty("rowVersion").GetString().ShouldBe("rv2");
    }

    [Test]
    public async Task CountryCalls_ListTheCountries()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """[{"code":"AU","name":"Australia"},{"code":"NZ","name":"New Zealand"}]""");
        var platform = Create(api);

        var countries = await platform.ListCountriesAsync();

        countries.ShouldBe([new CountryItem("AU", "Australia"), new CountryItem("NZ", "New Zealand")]);
        api.Requests.Count.ShouldBe(1);
        AssertRequest(api.Requests[0], "GET", "/countries");
    }

    [Test]
    public async Task InstrumentCalls_DisableAndEnableSendRowVersionOnly()
    {
        var instrumentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        await platform.DisableInstrumentAsync(instrumentId, "rv1");
        await platform.EnableInstrumentAsync(instrumentId, "rv2");

        AssertRequest(api.Requests[0], "POST", $"/instruments/{instrumentId}/disable");
        var disable = Body(api.Requests[0]);
        disable.GetProperty("rowVersion").GetString().ShouldBe("rv1");
        disable.TryGetProperty("tenantId", out _).ShouldBeFalse();
        disable.EnumerateObject().Count().ShouldBe(1);
        AssertRequest(api.Requests[1], "POST", $"/instruments/{instrumentId}/enable");
        var enable = Body(api.Requests[1]);
        enable.GetProperty("rowVersion").GetString().ShouldBe("rv2");
        enable.EnumerateObject().Count().ShouldBe(1);
    }

    [Test]
    public async Task InterestRunCalls_ReadTheNewestTenOfTheTenant_AndStartARunForADate()
    {
        var runId = Guid.Parse("77777777-7777-7777-7777-777777777777");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{runId}}","asOfDate":"2026-12-31","postingDate":"2026-12-31","trigger":"Scheduled","ranBy":null,"accountId":null,
              "startedAt":"2027-01-01T00:30:02Z","completedAt":"2027-01-01T00:30:09Z","accountsProcessed":42,"accountsFailed":1,"postingCount":37,
              "totals":[{"currency":"USD","postingCount":25,"grossAmount":410.55,"taxAmount":93.40}]}],"page":1,"pageSize":10,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{runId}}"}""");
        var platform = Create(api);

        var run = (await platform.ListInterestRunsAsync(TenantId)).ShouldHaveSingleItem();
        var started = await platform.StartInterestRunAsync(TenantId, new DateOnly(2026, 12, 31));

        run.Id.ShouldBe(runId);
        run.AsOfDate.ShouldBe(new DateOnly(2026, 12, 31));
        run.Trigger.ShouldBe("Scheduled");
        (run.AccountsProcessed, run.AccountsFailed, run.PostingCount).ShouldBe((42, 1, 37));
        run.Totals.ShouldHaveSingleItem().ShouldBe(new InterestRunTotal("USD", 25, 410.55m, 93.40m));
        started.ShouldBe(runId);
        AssertRequest(api.Requests[0], "GET", $"/interest/runs?tenantId={TenantId}&pageSize=10");
        AssertRequest(api.Requests[1], "POST", "/interest/runs");
        var body = Body(api.Requests[1]);
        body.GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        body.GetProperty("asOfDate").GetString().ShouldBe("2026-12-31");
        body.EnumerateObject().Count().ShouldBe(2);
    }

    [Test]
    public async Task ValuationRunCalls_ReadTheNewestTenOfTheTenant_AndStartARunThroughADate()
    {
        var runId = Guid.Parse("88888888-8888-8888-8888-888888888888");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{runId}}","throughDate":"2026-03-04","trigger":"Scheduled","ranBy":null,
              "startedAt":"2026-03-06T13:00:01Z","completedAt":"2026-03-06T13:00:03Z","accountsProcessed":1,"accountsFailed":0,
              "daysValued":2,"daysIncomplete":0}],"page":1,"pageSize":10,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{runId}}"}""");
        var platform = Create(api);

        var run = (await platform.ListValuationRunsAsync(TenantId)).ShouldHaveSingleItem();
        var started = await platform.StartValuationRunAsync(TenantId, new DateOnly(2026, 3, 11));

        run.ShouldBe(new ValuationRunItem(runId, new DateOnly(2026, 3, 4), "Scheduled", 1, 0, 2, 0));
        started.ShouldBe(runId);
        AssertRequest(api.Requests[0], "GET", $"/valuation-runs?tenantId={TenantId}&pageSize=10");
        AssertRequest(api.Requests[1], "POST", "/valuation-runs");
        var body = Body(api.Requests[1]);
        body.GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        body.GetProperty("throughDate").GetString().ShouldBe("2026-03-11");
        body.EnumerateObject().Count().ShouldBe(2);
    }

    [Test]
    public async Task AdvisoryFeeRunCalls_ReadTheNewestTenDailyRunsOrEveryTrigger_AndStartARunThroughADate()
    {
        var runId = Guid.Parse("99999999-8888-8888-8888-888888888888");
        var accountId = Guid.Parse("99999999-7777-7777-7777-777777777777");
        var personId = Guid.Parse("99999999-6666-6666-6666-666666666666");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{runId}}","throughDate":"2027-04-30","billingDate":"2027-04-30","trigger":"Scheduled","ranBy":null,
              "accountId":null,"startedAt":"2027-05-02T13:30:01Z","completedAt":"2027-05-02T13:30:04Z","accountsProcessed":6,
              "accountsFailed":1,"daysAccrued":6,"daysIncomplete":2,"chargesCreated":3,"collectionsPosted":2,
              "totals":[{"currency":"NZD","daysAccrued":6,"amount":119.17808220,"chargedAmount":842.46,"collectedAmount":500.00}]}],
              "page":1,"pageSize":10,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{runId}}","throughDate":"2027-05-18","billingDate":"2027-05-18","trigger":"AccountClosure",
              "ranBy":{"id":"{{personId}}","name":"Tina Admin"},"accountId":"{{accountId}}","startedAt":"2027-05-20T01:10:00Z",
              "completedAt":"2027-05-20T01:10:01Z","accountsProcessed":1,"accountsFailed":0,"daysAccrued":1,"daysIncomplete":0,
              "chargesCreated":1,"collectionsPosted":1,"totals":[]}],"page":1,"pageSize":10,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{runId}}"}""");
        var platform = Create(api);

        var daily = (await platform.ListAdvisoryFeeRunsAsync(TenantId, includeClosures: false)).ShouldHaveSingleItem();
        var closure = (await platform.ListAdvisoryFeeRunsAsync(TenantId, includeClosures: true)).ShouldHaveSingleItem();
        var started = await platform.StartAdvisoryFeeRunAsync(TenantId, new DateOnly(2027, 5, 18));

        (daily.ThroughDate, daily.BillingDate, daily.Trigger, daily.RanBy, daily.AccountId).ShouldBe(
            (new DateOnly(2027, 4, 30), new DateOnly(2027, 4, 30), "Scheduled", (AdvisoryFeeRunPerson?)null, (Guid?)null));
        (daily.AccountsProcessed, daily.AccountsFailed, daily.DaysAccrued, daily.DaysIncomplete, daily.ChargesCreated, daily.CollectionsPosted)
            .ShouldBe((6, 1, 6, 2, 3, 2));
        daily.Totals.ShouldHaveSingleItem().ShouldBe(new AdvisoryFeeRunTotal("NZD", 6, 119.17808220m, 842.46m, 500.00m));
        closure.RanBy.ShouldBe(new AdvisoryFeeRunPerson(personId, "Tina Admin"));
        closure.AccountId.ShouldBe(accountId);
        started.ShouldBe(runId);
        AssertRequest(api.Requests[0], "GET", $"/fees/advisory-runs?tenantId={TenantId}&trigger=Scheduled,Manual&pageSize=10");
        AssertRequest(api.Requests[1], "GET", $"/fees/advisory-runs?tenantId={TenantId}&pageSize=10");
        AssertRequest(api.Requests[2], "POST", "/fees/advisory-runs");
        var body = Body(api.Requests[2]);
        body.GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        body.GetProperty("throughDate").GetString().ShouldBe("2027-05-18");
        body.EnumerateObject().Count().ShouldBe(2);
    }

    [Test]
    public async Task AdvisoryFeeScheduleList_ReadsTheRowsOfTheTenant()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, """
            {"items":[{"id":"a0000000-0000-0000-0000-000000000001","currency":"USD","effectiveFrom":"2026-01-01",
              "bands":[{"from":0,"ratePercent":1}],"inEffect":true,"rowVersion":"AAAA"}],"page":1,"pageSize":100,"totalCount":1}
            """);
        var platform = Create(api);

        var row = (await platform.ListAdvisoryFeeSchedulesAsync(TenantId)).ShouldHaveSingleItem();

        row.ShouldBe(new AdvisoryFeeScheduleItem(Guid.Parse("a0000000-0000-0000-0000-000000000001"), "USD", new DateOnly(2026, 1, 1)));
        AssertRequest(api.Requests[0], "GET", $"/fees/advisory-schedules?tenantId={TenantId}&pageSize=100");
    }

    [Test]
    public async Task ReportGrantList_ReadsGranted()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            [{"id":"{{ReportId}}","code":"adviser-balances","name":"Adviser Balances Report","scope":"Book","isActive":true,"granted":true}]
            """);
        var platform = Create(api);

        var item = (await platform.ListReportGrantsAsync(TenantId)).ShouldHaveSingleItem();
        item.Code.ShouldBe("adviser-balances");
        item.Granted.ShouldBeTrue();
    }

    private static PlatformApi Create(ScriptedHandler api) =>
        new(
            new HttpClient(api) { BaseAddress = new Uri("http://webapi") },
            new MemoryTokens(),
            new BackOfficeTokenRefresh(
                new HttpClient(new ScriptedHandler()),
                () => "http://identity/connect/token",
                BackOfficeTestSecret.Value,
                TimeProvider.System));

    [Test]
    public async Task TenantItem_ReadsClosedThrough()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, TenantJson().Replace("\"isActive\":true", "\"isActive\":true,\"closedThrough\":\"2026-03-31\""));
        api.Enqueue(HttpStatusCode.OK, TenantJson().Replace("\"isActive\":true", "\"isActive\":true,\"closedThrough\":null"));
        var platform = Create(api);

        var closed = await platform.GetTenantAsync(TenantId);
        var open = await platform.GetTenantAsync(TenantId);

        closed.ClosedThrough.ShouldBe(new DateOnly(2026, 3, 31));
        open.ClosedThrough.ShouldBeNull();
    }

    [Test]
    public async Task LedgerCheck_IsReadForTheTenant_OrForOneAccount()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, LedgerCheckJson(accountId: null));
        api.Enqueue(HttpStatusCode.OK, LedgerCheckJson(LedgerAccountId));
        var platform = Create(api);

        var whole = await platform.GetLedgerCheckAsync(TenantId, null);
        var one = await platform.GetLedgerCheckAsync(TenantId, LedgerAccountId);

        api.Requests.Select(request => $"{request.Method} {request.Path}").ShouldBe([
            $"GET /tenants/{TenantId}/ledger-check",
            $"GET /tenants/{TenantId}/ledger-check?accountId={LedgerAccountId}"
        ]);
        whole.AccountId.ShouldBeNull();
        whole.LedgerReadAt.ShouldBe(new DateTimeOffset(2026, 11, 29, 2, 10, 0, TimeSpan.Zero));
        whole.Checked.ShouldBe(new LedgerCheckCounts(4, 4));
        whole.Agrees.ShouldBeFalse();
        var holding = whole.Holdings.ShouldHaveSingleItem();
        holding.Account.Name.ShouldBe("E3");
        holding.Account.CustodyMode.ShouldBe("External");
        holding.Account.Currency.ShouldBe("USD");
        holding.Instrument.Symbol.ShouldBe("CCC");
        holding.Status.ShouldBe("Fault");
        holding.Walk.ShouldBe(new LedgerFigure(30m, null));
        holding.Projection.ShouldBeNull();
        holding.Fault!.Kind.ShouldBe("ReleaseFromNothing");
        holding.Fault.Sequence.ShouldBe(1);
        var step = holding.Steps.ShouldHaveSingleItem();
        step.ExpectedCost.ShouldBeNull();
        step.CostAfter.ShouldBeNull();
        step.Quantity.ShouldBe(-30m);
        var cash = whole.Accounts.ShouldHaveSingleItem();
        cash.Balance.ShouldBe(-400m);
        cash.FirstBelowZero.BalanceAfter.ShouldBe(-400m);
        one.AccountId.ShouldBe(LedgerAccountId);
    }

    [Test]
    public async Task RepairLedger_PostsTheThreeScopes_WithNullMembers_AndNoIdempotencyKey()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, RepairJson());
        api.Enqueue(HttpStatusCode.OK, RepairJson());
        api.Enqueue(HttpStatusCode.OK, RepairJson());
        var platform = Create(api);

        var result = await platform.RepairLedgerAsync(TenantId, null, null);
        await platform.RepairLedgerAsync(TenantId, LedgerAccountId, null);
        await platform.RepairLedgerAsync(TenantId, LedgerAccountId, LedgerInstrumentId);

        api.Requests.Select(request => $"{request.Method} {request.Path}").ShouldBe([
            "POST /ledger-replays", "POST /ledger-replays", "POST /ledger-replays"
        ]);
        api.Requests.ShouldAllBe(request => !request.Headers.Contains("Idempotency-Key"));
        var tenant = Body(api.Requests[0]);
        tenant.GetProperty("tenantId").GetGuid().ShouldBe(TenantId);
        tenant.GetProperty("accountId").ValueKind.ShouldBe(JsonValueKind.Null);
        tenant.GetProperty("instrumentId").ValueKind.ShouldBe(JsonValueKind.Null);
        var account = Body(api.Requests[1]);
        account.GetProperty("accountId").GetGuid().ShouldBe(LedgerAccountId);
        account.GetProperty("instrumentId").ValueKind.ShouldBe(JsonValueKind.Null);
        var holding = Body(api.Requests[2]);
        holding.GetProperty("accountId").GetGuid().ShouldBe(LedgerAccountId);
        holding.GetProperty("instrumentId").GetGuid().ShouldBe(LedgerInstrumentId);
        result.Checked.ShouldBe(4);
        result.Unchanged.ShouldBe(0);
        var rebuilt = result.Rebuilt.ShouldHaveSingleItem();
        rebuilt.Id.ShouldBe(LedgerReplayId);
        rebuilt.CostCurrency.ShouldBe("USD");
        rebuilt.CostBefore.ShouldBe(1581.25m);
        rebuilt.CostAfter.ShouldBe(1495m);
        rebuilt.RestatedLegs.ShouldBe(2);
        var notRebuilt = result.NotRebuilt.ShouldHaveSingleItem();
        notRebuilt.Reason.ShouldBe("Fault");
        notRebuilt.Fault!.Kind.ShouldBe("ReleaseFromNothing");
    }

    [Test]
    public async Task LedgerReplays_AreListedWithTheirFiltersAndPaging_AndReadOneByOne()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""{"items":[{{ReplayJson(legs: false)}}],"page":1,"pageSize":20,"totalCount":1}""");
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":2,"pageSize":20,"totalCount":21}""");
        api.Enqueue(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        api.Enqueue(HttpStatusCode.OK, ReplayJson(legs: true));
        var platform = Create(api);

        var listed = await platform.ListLedgerReplaysAsync(TenantId, 1, 20, null, null);
        await platform.ListLedgerReplaysAsync(TenantId, 2, 20, LedgerAccountId, LedgerInstrumentId);
        await platform.ListLedgerReplaysAsync(TenantId, 1, 20, null, LedgerInstrumentId);
        var item = await platform.GetLedgerReplayAsync(LedgerReplayId);

        api.Requests.Select(request => $"{request.Method} {request.Path}").ShouldBe([
            $"GET /ledger-replays?tenantId={TenantId}&page=1&pageSize=20",
            $"GET /ledger-replays?tenantId={TenantId}&page=2&pageSize=20&accountId={LedgerAccountId}&instrumentId={LedgerInstrumentId}",
            $"GET /ledger-replays?tenantId={TenantId}&page=1&pageSize=20&instrumentId={LedgerInstrumentId}",
            $"GET /ledger-replays/{LedgerReplayId}"
        ]);
        var row = listed.Items.ShouldHaveSingleItem();
        row.Cause.ShouldBe("Repair");
        row.RanBy!.Name.ShouldBe("Platform Admin");
        row.ProjectionBefore.ShouldBe(new LedgerReplayFigure(230m, 1581.25m));
        row.Legs.ShouldBeNull();
        listed.TotalCount.ShouldBe(1);
        item.TenantId.ShouldBe(TenantId);
        item.CauseTransactionId.ShouldBeNull();
        var leg = item.Legs.ShouldNotBeNull().ShouldHaveSingleItem();
        leg.Type.ShouldBe("Sell");
        leg.CostBefore.ShouldBe(-400m);
        leg.CostAfter.ShouldBe(-520m);
    }

    /// <summary>Back-office-managed-funds BO-F12.</summary>
    [Test]
    public async Task Instrument_ReadsTheFundOfAUnit()
    {
        var id = Guid.Parse("33333333-ffff-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, InstrumentJson(id).Replace(
            "\"isActive\":true", $"\"isActive\":true,\"managedFundId\":\"{ManagedFundId}\",\"managedFundName\":\"North Balanced Fund\""));

        var unit = await Create(api).GetInstrumentAsync(id);

        unit.ManagedFundId.ShouldBe(ManagedFundId);
        unit.ManagedFundName.ShouldBe("North Balanced Fund");
    }

    /// <summary>Back-office-managed-funds BO-F11.</summary>
    [Test]
    public async Task LedgerCheck_ReadsTheUnitRegisters()
    {
        var instrumentId = Guid.Parse("33333333-ffff-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"tenantId":"{{TenantId}}","accountId":null,"ledgerReadAt":"2026-11-29T02:10:00Z","checked":{"holdings":4,"accounts":4,"unitRegisters":1},
             "agrees":false,"holdings":[],"accounts":[],
             "unitRegisters":[{"managedFund":{"id":"{{ManagedFundId}}","name":"North Balanced Fund"},"instrument":{"id":"{{instrumentId}}","symbol":"NBF"},
               "account":{{AccountRefJson()}},"registerUnits":1000.5,"holdingQuantity":990.25,"difference":-10.25}]}
            """);

        var check = await Create(api).GetLedgerCheckAsync(TenantId, null);

        check.Checked.ShouldBe(new LedgerCheckCounts(4, 4, 1));
        var register = check.UnitRegisters.ShouldNotBeNull().ShouldHaveSingleItem();
        register.ManagedFund.ShouldBe(new LedgerManagedFundRef(ManagedFundId, "North Balanced Fund"));
        register.Instrument.ShouldBe(new LedgerUnitRef(instrumentId, "NBF"));
        register.Account.Id.ShouldBe(LedgerAccountId);
        (register.RegisterUnits, register.HoldingQuantity, register.Difference).ShouldBe((1000.5m, 990.25m, -10.25m));
    }

    /// <summary>Back-office-managed-funds BO-F10: an account of a managed fund has no Customer, and names its fund.</summary>
    [Test]
    public async Task LedgerReads_TakeAnAccountOfAManagedFund_WithNoCustomerAndWithTheNameOfItsFund()
    {
        var api = new ScriptedHandler();
        foreach (var json in new[]
                 {
                     LedgerCheckJson(accountId: null),
                     RepairJson(),
                     $$"""{"items":[{{ReplayJson(legs: false)}}],"page":1,"pageSize":20,"totalCount":1}""",
                     ReplayJson(legs: true)
                 })
        {
            json.ShouldContain(AccountRefJson());
            api.Enqueue(HttpStatusCode.OK, json.Replace(AccountRefJson(), FundAccountRefJson()));
        }

        var platform = Create(api);
        var accounts = new List<LedgerAccountRef>();

        await Should.NotThrowAsync(async () =>
        {
            var check = await platform.GetLedgerCheckAsync(TenantId, null);
            accounts.AddRange([check.Holdings[0].Account, check.Accounts[0].Account]);
        });
        await Should.NotThrowAsync(async () =>
        {
            var result = await platform.RepairLedgerAsync(TenantId, null, null);
            accounts.AddRange([result.Rebuilt[0].Account, result.NotRebuilt[0].Account]);
        });
        await Should.NotThrowAsync(async () => accounts.Add((await platform.ListLedgerReplaysAsync(TenantId, 1, 20, null, null)).Items[0].Account));
        await Should.NotThrowAsync(async () => accounts.Add((await platform.GetLedgerReplayAsync(LedgerReplayId)).Account));

        accounts.Count.ShouldBe(6);
        accounts.Select(account => account.CustomerId).ShouldAllBe(customer => customer == null);
        accounts.ShouldAllBe(account => account.Name == "North Balanced Fund NZD");
        accounts.ShouldAllBe(account => account.ManagedFundId == ManagedFundId && account.ManagedFundName == "North Balanced Fund");
    }

    private static readonly Guid ManagedFundId = Guid.Parse("5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10");
    private static readonly Guid LedgerAccountId = Guid.Parse("e3e3e3e3-0000-0000-0000-000000000003");
    private static readonly Guid LedgerInstrumentId = Guid.Parse("cccccccc-0000-0000-0000-000000000003");
    private static readonly Guid LedgerReplayId = Guid.Parse("abababab-0000-0000-0000-000000000001");
    private static readonly Guid LedgerTransactionId = Guid.Parse("dededede-0000-0000-0000-000000000001");

    private static string AccountRefJson() =>
        $$"""{"id":"{{LedgerAccountId}}","name":"E3","customerId":"{{PersonId}}","custodyMode":"External","currency":"USD"}""";

    private static string FundAccountRefJson() =>
        $$"""{"id":"{{LedgerAccountId}}","name":"North Balanced Fund NZD","customerId":null,"managedFundId":"{{ManagedFundId}}","managedFundName":"North Balanced Fund","custodyMode":"Custodial","currency":"NZD"}""";

    private static string InstrumentRefJson() =>
        $$"""{"id":"{{LedgerInstrumentId}}","symbol":"CCC","name":"Charlie","quoteCurrency":"USD"}""";

    private static string FaultJson() =>
        $$"""{"kind":"ReleaseFromNothing","sequence":1,"transactionId":"{{LedgerTransactionId}}","bookedAt":"2026-06-01T01:00:00Z"}""";

    private static string LedgerCheckJson(Guid? accountId) =>
        $$"""
        {"tenantId":"{{TenantId}}","accountId":{{(accountId is null ? "null" : $"\"{accountId}\"")}},"ledgerReadAt":"2026-11-29T02:10:00Z",
         "checked":{"holdings":4,"accounts":4},"agrees":false,
         "holdings":[{"account":{{AccountRefJson()}},"instrument":{{InstrumentRefJson()}},"status":"Fault",
           "legs":{"quantity":0,"cost":0},"projection":null,"projectionAgrees":true,"walk":{"quantity":30,"cost":null},
           "costDifference":null,"differingLegs":0,"leftOutLegs":0,"fault":{{FaultJson()}},
           "steps":[{"sequence":1,"transactionId":"{{LedgerTransactionId}}","bookedAt":"2026-06-01T01:00:00Z","type":"Sell","releases":true,
             "quantity":-30,"cost":-300,"expectedCost":null,"differs":false,"quantityAfter":-30,"costAfter":null}]}],
         "accounts":[{"account":{{AccountRefJson()}},"balance":-400,
           "firstBelowZero":{"transactionId":"{{LedgerTransactionId}}","bookedAt":"2026-06-01T01:00:00Z","type":"Buy","amount":-400,"balanceAfter":-400} }]}
        """;

    private static string RepairJson() =>
        $$"""
        {"tenantId":"{{TenantId}}","accountId":null,"instrumentId":null,"checked":4,"unchanged":0,
         "rebuilt":[{"id":"{{LedgerReplayId}}","account":{{AccountRefJson()}},"instrument":{{InstrumentRefJson()}},"quantity":230,
           "costCurrency":"USD","costBefore":1581.25,"costAfter":1495.00,"restatedLegs":2}],
         "notRebuilt":[{"account":{{AccountRefJson()}},"instrument":{{InstrumentRefJson()}},"reason":"Fault","fault":{{FaultJson()}} }]}
        """;

    private static string ReplayJson(bool legs)
    {
        var legList = legs
            ? $$""","legs":[{"transactionId":"{{LedgerTransactionId}}","bookedAt":"2026-03-10T01:00:00Z","type":"Sell","quantity":-40,"costBefore":-400.00,"costAfter":-520.00}]"""
            : "";
        return $$"""
            {"id":"{{LedgerReplayId}}","tenantId":"{{TenantId}}","account":{{AccountRefJson()}},"instrument":{{InstrumentRefJson()}},
             "cause":"Repair","causeTransactionId":null,"replayedAt":"2026-11-29T02:15:00Z","ranBy":{"id":"{{PersonId}}","name":"Platform Admin"},
             "quantity":230,"costCurrency":"USD","costBefore":1581.25,"costAfter":1495.00,"projectionBefore":{"quantity":230,"cost":1581.25},
             "restatedLegs":2{{legList}} }
            """;
    }

    private static void AssertRequest(CapturedRequest request, string method, string path)
    {
        request.Method.ShouldBe(method);
        request.Path.ShouldBe(path);
    }

    private static JsonElement Body(CapturedRequest request)
    {
        using var document = JsonDocument.Parse(request.Body);
        return document.RootElement.Clone();
    }

    private static string?[] Modes(JsonElement body) =>
        body.TryGetProperty("allowedCustodyModes", out var modes)
            ? modes.EnumerateArray().Select(mode => mode.GetString()).ToArray()
            : [];

    private static string TenantJson() =>
        $$"""
        {"id":"{{TenantId}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External","Custodial"],"isActive":true,"rowVersion":"rv1","created":"2026-10-25T00:00:00+00:00"}
        """;

    private static string DueDiligenceTenantJson() =>
        $$$"""
        {"id":"{{{TenantId}}}","name":"North","code":"north","reportingCurrency":"NZD","allowedCustodyModes":["External"],"isActive":true,"rowVersion":"rv1",
         "riskRatings":[{"name":"Low","band":"Low","requiresEnhanced":false,"reviewMonths":null},{"name":"High","band":"High","requiresEnhanced":true,"reviewMonths":12}],
         "screening":{"connection":"simulator","approvalWaits":true,"repeatDays":30,"country":"NZ","countryName":"New Zealand"},
         "identityChecks":{"connection":null,"country":null,"countryName":null},
         "review":{"changes":["TaxResidencyChanged","BankAccountName"],"enhancedReviewMonths":12},
         "monitoring":{"rules":["PayerName","OwnerChange"],"expectedDepositsPercent":{"low":200,"medium":150,"high":100},
           "inAndOutDays":{"low":7,"medium":14,"high":30},"inAndOutPercent":50,"newPayeeDays":{"low":7,"medium":14,"high":30}},
         "recordKeeping":{"retentionYears":5,"reviewOverdueDays":30}}
        """;

    private static string InstrumentJson(Guid id) =>
        $$"""
        {"id":"{{id}}","tenantId":"{{TenantId}}","symbol":"VTI","name":"Vanguard","quoteCurrency":"USD","isActive":true,"rowVersion":"rv1"}
        """;

    private static string AdminJson() =>
        $$"""
        {"id":"{{PersonId}}","tenantId":"{{TenantId}}","name":"Alex","email":"alex@firm","status":"active","isActive":true,"rowVersion":"rv1","created":"2026-10-25T00:00:00+00:00"}
        """;

    private sealed class MemoryTokens : IAccessTokens
    {
        public string? AccessToken { get; private set; } = "access";

        public string? RefreshToken { get; private set; } = "refresh";

        public void Store(string accessToken, string refreshToken, DateTimeOffset expiresAt)
        {
            AccessToken = accessToken;
            RefreshToken = refreshToken;
            _ = expiresAt;
        }
    }

    private sealed record CapturedRequest(string Method, string Path, string Body, IReadOnlyList<string>? HeaderNames = null)
    {
        public IReadOnlyList<string> Headers => HeaderNames ?? [];
    }

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

        public List<CapturedRequest> Requests { get; } = [];

        public void Enqueue(HttpStatusCode status, string body) => _responses.Enqueue((status, body));

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? ""
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(
                request.Method.Method,
                request.RequestUri!.PathAndQuery,
                body,
                request.Headers.Select(header => header.Key).ToList()));
            if (_responses.Count == 0)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
            }

            var next = _responses.Dequeue();
            return new HttpResponseMessage(next.Status)
            {
                Content = new StringContent(next.Body, Encoding.UTF8, "application/json")
            };
        }
    }
}
