using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R27, R28, due-diligence-evidence R37, R38, due-diligence-enhanced R38, R40,
/// due-diligence-entities R46: nothing of
/// a record or of its evidence in a log, an event or another item.</summary>
[Parallelizable]
public class DueDiligencePrivacyTests : TestBase
{
    private static readonly string[] Values =
        [FamilyName, DateOfBirth, AddressLine, Purpose, SourceOfFunds, ExpectedActivity, "Mere"];

    [Test]
    public async Task AWriteThatSucceeds_LogsTheCommandTheCallerAndTheCustomer_AndNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        Logs().Clear();

        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await GetMineAsync(world.CustomerToken.AccessToken);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("SaveCustomerDueDiligenceCommand")
                                    && line.Contains(world.Customer.PublicId.ToString()));
        ShouldHoldNoValue(lines);
    }

    [Test]
    public async Task WritesThatFail_LogNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);
        Logs().Clear();
        var invalid = Body(RowVersionOf(await GetAsync(token, world.Customer.PublicId)));
        DepositsOf(invalid)["currency"] = "XYZ";
        PersonOf(invalid)["dateOfBirth"] = "2999-01-01";
        var stale = Body(StaleRowVersion);
        var unknownField = Body();
        PersonOf(unknownField)["occupation"] = Purpose;

        (await PutAsync(token, world.Customer.PublicId, invalid)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PutAsync(token, world.Customer.PublicId, stale)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await PutAsync(token, world.Customer.PublicId, unknownField)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoValue(lines);
        lines.ShouldAllBe(line => !line.Contains("2999") && !line.Contains("XYZ"));
    }

    [Test]
    public async Task AWrite_RaisesNoOutboxMessage()
    {
        var world = await NominatedWorld.CreateAsync();
        var before = await OutboxCountAsync();

        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task TheCustomerListAndTheCustomerItem_HoldNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);

        foreach (var path in new[] { "/users/customers", $"/users/customers/{world.Customer.PublicId}", "/users/me" })
        {
            var response = await Send(HttpMethod.Get, path, path == "/users/me" ? world.CustomerToken.AccessToken : token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
            foreach (var value in Values)
            {
                content.ShouldNotContain(value, customMessage: path);
            }
        }
    }

    /// <summary>Due-diligence-evidence R38: what no log line, message or problem detail may hold.</summary>
    private static readonly string[] EvidenceValues =
    [
        EvidenceHttp.Number, "Photo page of the passport", "Alex Referee", "Justice of the peace", "Example Identity Service",
        "CHK-0000123", "Linked by a first payment", "recorded for the wrong Customer", FamilyName, DateOfBirth, "Mere",
        "EVIDENCE-BYTES"
    ];

    [Test]
    public async Task EvidenceWritesThatSucceed_LogTheCommandAndTheCustomer_AndNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var party = await EvidenceHttp.RecordAsync(token, world.Customer.PublicId);
        Logs().Clear();

        var passport = EvidenceHttp.Passport();
        passport["description"] = "Photo page of the passport";
        var document = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, passport);
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.CertifiedLicence());
        await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, document, MarkedJpeg());
        var verification = await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, party, EvidenceHttp.ElectronicCheck());
        (await EvidenceHttp.WithdrawAsync(token, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await EvidenceHttp.ReadAsync(await Send(
            HttpMethod.Get, EvidenceHttp.DocumentPath(world.Customer.PublicId, document), token));

        var lines = Logs().Lines;
        foreach (var command in new[]
                 {
                     "RecordIdentityDocumentCommand", "UploadIdentityDocumentFileCommand", "RecordIdentityVerificationCommand",
                     "WithdrawIdentityVerificationCommand"
                 })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(world.Customer.PublicId.ToString()), command);
        }

        ShouldHoldNoEvidenceValue(lines);
    }

    [Test]
    public async Task EvidenceWritesThatFail_LogNoValue_AndTheirProblemsHoldNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var party = await EvidenceHttp.RecordAsync(token, world.Customer.PublicId);
        var document = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var verification = await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, party, EvidenceHttp.ElectronicCheck());
        Logs().Clear();
        var bank = EvidenceHttp.Passport();
        bank["type"] = "BankDocument";
        bank["description"] = "Photo page of the passport";
        var longNumber = EvidenceHttp.Passport(EvidenceHttp.Number + new string('9', 50));
        var certification = EvidenceHttp.CertifiedLicence();
        ((Dictionary<string, object?>)certification["certification"]!)["certifiedOn"] = "Alex Referee";
        var stale = EvidenceHttp.ElectronicCheck();
        stale["rowVersion"] = StaleRowVersion;
        var noteTooLong = EvidenceHttp.ElectronicCheck();
        noteTooLong["note"] = "Linked by a first payment " + new string('x', 1000);
        var sourceForOther = EvidenceHttp.ElectronicCheck();
        sourceForOther["method"] = "Other";

        var responses = new[]
        {
            await EvidenceHttp.PostDocumentAsync(token, world.Customer.PublicId, party, bank),
            await EvidenceHttp.PostDocumentAsync(token, world.Customer.PublicId, party, longNumber),
            await EvidenceHttp.PostDocumentAsync(token, world.Customer.PublicId, party, certification),
            await EvidenceHttp.UploadAsync(token, world.Customer.PublicId, document, MarkedJpeg(), "application/pdf"),
            await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, stale),
            await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, noteTooLong),
            await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, sourceForOther),
            await EvidenceHttp.WithdrawAsync(token, world.Customer.PublicId, verification, " ")
        };

        responses.ShouldAllBe(response => !response.IsSuccessStatusCode);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            foreach (var value in EvidenceValues)
            {
                content.ShouldNotContain(value, customMessage: content);
            }
        }

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoEvidenceValue(lines);
    }

    [Test]
    public async Task EvidenceWrites_RaiseNoOutboxMessage_AndNoOtherItemHoldsTheirValues()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var party = await EvidenceHttp.RecordAsync(token, world.Customer.PublicId);
        var before = await OutboxCountAsync();

        var passport = EvidenceHttp.Passport();
        passport["description"] = "Photo page of the passport";
        var document = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, passport);
        await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.CertifiedLicence());
        await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, document, MarkedJpeg());
        var verification = await EvidenceHttp.AddVerificationAsync(
            token, world.Customer.PublicId, party, EvidenceHttp.ElectronicCheck());
        (await EvidenceHttp.WithdrawAsync(token, world.Customer.PublicId, verification)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OutboxCountAsync()).ShouldBe(before);
        foreach (var path in new[] { "/users/customers", $"/users/customers/{world.Customer.PublicId}" })
        {
            var response = await Send(HttpMethod.Get, path, token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
            foreach (var value in EvidenceValues.Append("4321").Append("3456"))
            {
                content.ShouldNotContain(value, customMessage: path);
            }
        }
    }

    /// <summary>Due-diligence-decision R45, R46: what no log line, problem or other item may hold.</summary>
    private static readonly string[] DecisionValues =
    [
        "KESTREL-RATING", "RATING-REASON-SECRET", "APPROVAL-NOTE-SECRET", "DECLINE-NOTE-SECRET", "RETURN-NOTE-SECRET",
        "RESTRICTION-REASON-SECRET", "LIFT-NOTE-SECRET"
    ];

    /// <summary>The ready world of the decision tests, on a firm whose only risk rating is <c>KESTREL-RATING</c>.</summary>
    private static async Task<NominatedWorld> DecisionWorldAsync()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var system = (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;
        var tenant = await EvidenceHttp.ReadAsync(await Tenants.TenantHttp.Send(HttpMethod.Get, $"/tenants/{world.Tenant.PublicId}", system));
        var update = await Tenants.TenantHttp.Send(HttpMethod.Put, $"/tenants/{world.Tenant.PublicId}", system, new
        {
            name = world.Tenant.Name,
            riskRatings = new[] { new { name = "KESTREL-RATING", band = "Medium" } },
            rowVersion = tenant.GetProperty("rowVersion").GetString()
        });
        update.StatusCode.ShouldBe(HttpStatusCode.NoContent, await update.Content.ReadAsStringAsync());
        return world;
    }

    private static Dictionary<string, object?> SecretApproval() => new()
    {
        ["level"] = "Standard",
        ["riskRating"] = "KESTREL-RATING",
        ["riskRatingReason"] = "RATING-REASON-SECRET",
        ["note"] = "APPROVAL-NOTE-SECRET"
    };

    [Test]
    public async Task DecisionsAndRestrictionsThatSucceed_LogTheCommandAndTheCustomer_AndNoText_AndRaiseNoOutboxMessage()
    {
        var world = await DecisionWorldAsync();
        var adviser = world.AdviserToken.AccessToken;
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var before = await OutboxCountAsync();
        Logs().Clear();

        await DecisionHttp.SubmitAsync(adviser, customer);
        await DecisionHttp.ReturnAsync(admin, customer, "RETURN-NOTE-SECRET");
        await DecisionHttp.SubmitAsync(adviser, customer);
        await DecisionHttp.DeclineAsync(admin, customer, "DECLINE-NOTE-SECRET");
        await DecisionHttp.StartAsync(adviser, customer);
        await DecisionHttp.SubmitAsync(adviser, customer);
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(admin, customer, "approve", SecretApproval()));
        await DecisionHttp.StartAsync(adviser, customer);
        await DecisionHttp.DiscardAsync(adviser, customer);
        var restriction = await EvidenceHttp.CreatedIdAsync(await Send(
            HttpMethod.Post, RestrictionHttp.Path(customer), admin, new { reason = "RESTRICTION-REASON-SECRET" }));
        (await Send(HttpMethod.Post, $"{RestrictionHttp.Path(customer)}/{restriction}/lift", admin, new { note = "LIFT-NOTE-SECRET" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var lines = Logs().Lines;
        foreach (var command in new[]
                 {
                     "SubmitDueDiligenceCommand", "ReturnDueDiligenceCommand", "DeclineDueDiligenceCommand",
                     "StartDueDiligenceSubmissionCommand", "ApproveDueDiligenceCommand", "DiscardDueDiligenceSubmissionCommand",
                     "RestrictCustomerCommand", "LiftCustomerRestrictionCommand"
                 })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(customer.ToString()), command);
        }

        ShouldHoldNoDecisionValue(lines);
        (await OutboxCountAsync()).ShouldBe(before);
        foreach (var (path, token) in new[]
                 {
                     ("/users/customers", admin), ($"/users/customers/{customer}", admin), ("/users/me", world.CustomerToken.AccessToken),
                     (MePath, world.CustomerToken.AccessToken), ($"/accounts?customerId={customer}", admin)
                 })
        {
            var response = await Send(HttpMethod.Get, path, token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
            foreach (var value in DecisionValues)
            {
                content.ShouldNotContain(value, customMessage: path);
            }
        }
    }

    [Test]
    public async Task DecisionsAndRestrictionsThatFail_LogNoText_AndTheirProblemsHoldNone()
    {
        var world = await DecisionWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(admin, customer);
        var restriction = await RestrictionHttp.RestrictAsync(admin, customer);
        await RestrictionHttp.LiftAsync(admin, customer, restriction);
        Logs().Clear();
        var longReason = SecretApproval();
        longReason["riskRatingReason"] = "RATING-REASON-SECRET" + new string('r', 1000);
        var stale = SecretApproval();
        stale["rowVersion"] = StaleRowVersion;
        var unknown = SecretApproval();
        unknown["riskRating"] = "KESTREL-RATING-UNKNOWN";

        var responses = new[]
        {
            await DecisionHttp.PostAsync(admin, customer, "approve", SecretApproval()),
            await DecisionHttp.PostAsync(world.SecondTenantAdmin.AccessToken, customer, "approve", longReason),
            await DecisionHttp.PostAsync(world.SecondTenantAdmin.AccessToken, customer, "approve", stale),
            await DecisionHttp.PostAsync(world.SecondTenantAdmin.AccessToken, customer, "approve", unknown),
            await DecisionHttp.PostAsync(admin, customer, "decline", new() { ["note"] = "DECLINE-NOTE-SECRET" }),
            await DecisionHttp.PostAsync(admin, customer, "return", new() { ["note"] = "RETURN-NOTE-SECRET", ["rowVersion"] = StaleRowVersion }),
            await Send(HttpMethod.Post, RestrictionHttp.Path(customer), admin, new { reason = "RESTRICTION-REASON-SECRET" + new string('r', 1000) }),
            await Send(HttpMethod.Post, $"{RestrictionHttp.Path(customer)}/{restriction}/lift", admin, new { note = "LIFT-NOTE-SECRET" })
        };

        responses.ShouldAllBe(response => !response.IsSuccessStatusCode);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            foreach (var value in DecisionValues)
            {
                content.ShouldNotContain(value, customMessage: content);
            }
        }

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoDecisionValue(lines);
    }

    private static void ShouldHoldNoDecisionValue(IReadOnlyList<string> lines)
    {
        foreach (var value in DecisionValues)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    /// <summary>A JPEG whose bytes carry a marker a log could show.</summary>
    private static byte[] MarkedJpeg() => [.. EvidenceHttp.Jpeg, .. "EVIDENCE-BYTES"u8.ToArray()];

    private static void ShouldHoldNoEvidenceValue(IReadOnlyList<string> lines)
    {
        foreach (var value in EvidenceValues)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static readonly string[] EnhancedValues =
        [EnhancedHttp.Reason, EnhancedHttp.SourceOfWealth, EnhancedHttp.SourcesNote, "Bill received by email", EnhancedHttp.HighReason];

    [Test]
    public async Task EnhancedWritesThatSucceed_LogNoReasonSourceOrNote_AndRaiseNoOutboxMessage()
    {
        var enhanced = await EnhancedHttp.PreparedWorldAsync();
        var world = enhanced.World;
        var customer = world.Customer.PublicId;
        var before = await OutboxCountAsync();
        Logs().Clear();

        await SaveAsync(world.AdviserToken.AccessToken, customer, EnhancedHttp.Body());
        await EnhancedHttp.VerifyAddressAndSourcesAsync(enhanced);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.ShouldBeNoContent(
            await DecisionHttp.PostAsync(world.TenantAdmin.AccessToken, customer, "approve", EnhancedHttp.ApproveBody()));
        await GetAsync(world.TenantAdmin.AccessToken, customer);
        await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, customer);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("RecordIdentityVerificationCommand") && line.Contains(customer.ToString()));
        ShouldHoldNoEnhancedValue(lines);
        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task EnhancedWritesThatFail_LogNoText_AndTheirProblemsHoldNone()
    {
        var enhanced = await EnhancedHttp.PreparedWorldAsync();
        var world = enhanced.World;
        var customer = world.Customer.PublicId;
        var token = world.AdviserToken.AccessToken;
        Logs().Clear();
        var tooLong = EnhancedHttp.Body();
        tooLong["rowVersion"] = RowVersionOf(await GetAsync(token, customer));
        ((Dictionary<string, object?>)tooLong["enhanced"]!)["reason"] = EnhancedHttp.Reason + new string('r', 1000);
        RelationshipOf(tooLong)["sourceOfWealth"] = EnhancedHttp.SourceOfWealth + new string('w', 1000);
        var withoutNote = EnhancedHttp.SourcesVerification(enhanced.Agreement);
        withoutNote["method"] = "InPerson";
        withoutNote["note"] = null;
        var notOnRecord = EnhancedHttp.Verification(["SourceOfWealth"], enhanced.Agreement);
        notOnRecord["documents"] = new[] { Guid.NewGuid() };

        var responses = new List<HttpResponseMessage>
        {
            await PutAsync(token, customer, tooLong),
            await EvidenceHttp.PostVerificationAsync(token, customer, enhanced.Party, withoutNote),
            await EvidenceHttp.PostVerificationAsync(token, customer, enhanced.Party, notOnRecord)
        };
        await EnhancedHttp.VerifyAddressAndSourcesAsync(enhanced);
        await DecisionHttp.SubmitAsync(token, customer);
        responses.Add(await DecisionHttp.PostAsync(world.TenantAdmin.AccessToken, customer, "approve", EnhancedHttp.ApproveBody(level: "Standard")));

        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
            foreach (var value in EnhancedValues)
            {
                content.ShouldNotContain(value);
            }
        }

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoEnhancedValue(lines);
    }

    [Test]
    public async Task TheCustomerListAndTheCustomerItem_HoldNothingOfTheEnhancedLevel()
    {
        var enhanced = await EnhancedHttp.SubmittedWorldAsync();
        var world = enhanced.World;
        var customer = world.Customer.PublicId;
        var admin = world.TenantAdmin.AccessToken;
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(admin, customer, "approve", EnhancedHttp.ApproveBody()));

        foreach (var (path, token) in new[]
                 {
                     ("/users/customers", admin), ($"/users/customers/{customer}", admin),
                     ($"/users/customers/{customer}", world.AdviserToken.AccessToken), ("/users/me", world.CustomerToken.AccessToken)
                 })
        {
            var response = await Send(HttpMethod.Get, path, token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
            foreach (var value in EnhancedValues.Append("Enhanced").Append("AssessedRisk"))
            {
                content.ShouldNotContain(value, customMessage: path);
            }
        }
    }

    private static void ShouldHoldNoEnhancedValue(IReadOnlyList<string> lines)
    {
        foreach (var value in EnhancedValues)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static readonly string[] ScreeningValues =
    [
        "SEARCH-TEXT-SECRET", "HIT-NAME-SECRET", "HIT-LIST-SECRET", "HIT-DETAIL-SECRET", "ANSWER-NAME-SECRET",
        "ANSWER-LIST-SECRET", "ANSWER-DETAIL-SECRET", "MATCH-NOTE-SECRET", "DISMISS-NOTE-SECRET", "CONFIRM-NOTE-SECRET",
        "REOPEN-NOTE-SECRET", "1961-05-02"
    ];

    private static void ShouldHoldNoScreeningValue(IReadOnlyList<string> lines)
    {
        ShouldHoldNoValue(lines);
        foreach (var value in ScreeningValues)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static Dictionary<string, object?> SecretEntry(string kind = "PoliticallyExposedPerson")
    {
        var entry = ScreeningHttp.Entry(kind, "HIT-NAME-SECRET", "HIT-LIST-SECRET", "HIT-DETAIL-SECRET");
        entry["dateOfBirth"] = "1961-05-02";
        return entry;
    }

    private static async Task<HttpResponseMessage> HitActionAsync(
        string token, Guid customer, Guid hit, string action, string? note, string? rowVersion = null)
    {
        rowVersion ??= ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer))
            .Single(item => item.GetProperty("id").GetGuid() == hit).GetProperty("rowVersion").GetString();
        return await Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hit, action), token, new { note, rowVersion });
    }

    [Test]
    public async Task ScreeningWritesAndASendThatSucceed_LogTheCommandAndTheCustomer_AndNoText_AndRaiseNoOutboxMessage()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        var admin = world.TenantAdmin.AccessToken;
        var second = world.SecondTenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        FunctionalTestSetup.WebApiServices.GetRequiredService<InMemoryScreeningChecks>().Script(FamilyName,
            MyWealthV2.Application.DueDiligence.ScreeningCheckResult.Answered(new MyWealthV2.Application.DueDiligence.ScreeningAnswer(
                "w-SC1",
                [new MyWealthV2.Application.DueDiligence.ScreeningAnswerHit(
                    "w-SE1", "Sanctions", "ANSWER-NAME-SECRET", "1961-05-02", null, "ANSWER-LIST-SECRET", "ANSWER-DETAIL-SECRET", 40)],
                false)));
        var before = await OutboxCountAsync();
        Logs().Clear();

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await ScreeningHttp.SendAsync();
        var search = await ScreeningHttp.PostOwnSearchAsync(admin, customer, party, [SecretEntry(), SecretEntry()]);
        search.StatusCode.ShouldBe(HttpStatusCode.Created, await search.Content.ReadAsStringAsync());
        var request = await Send(HttpMethod.Post, ScreeningHttp.RequestPath(customer, party), admin,
            new { rowVersion = RowVersionOf(await GetAsync(admin, customer)) });
        request.StatusCode.ShouldBe(HttpStatusCode.Created, await request.Content.ReadAsStringAsync());
        var hits = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(admin, customer))
            .Where(hit => hit.GetProperty("source").GetString() == "OwnSearch").Select(hit => hit.GetProperty("id").GetGuid()).ToArray();
        await DecisionHttp.ShouldBeNoContent(await HitActionAsync(admin, customer, hits[0], "match", "MATCH-NOTE-SECRET"));
        await DecisionHttp.ShouldBeNoContent(await HitActionAsync(admin, customer, hits[1], "dismiss", "DISMISS-NOTE-SECRET"));
        await DecisionHttp.ShouldBeNoContent(await HitActionAsync(second, customer, hits[1], "confirm", "CONFIRM-NOTE-SECRET"));
        await DecisionHttp.ShouldBeNoContent(await HitActionAsync(admin, customer, hits[0], "reopen", "REOPEN-NOTE-SECRET"));

        var lines = Logs().Lines;
        foreach (var command in new[]
                 {
                     "RecordOwnSearchCommand", "RequestPartyScreeningCommand", "MatchScreeningHitCommand", "DismissScreeningHitCommand",
                     "ConfirmScreeningHitCommand", "ReopenScreeningHitCommand"
                 })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(customer.ToString()), command);
        }

        ShouldHoldNoScreeningValue(lines);
        (await OutboxCountAsync()).ShouldBe(before);
        foreach (var (path, token) in new[]
                 {
                     ("/users/customers", admin), ($"/users/customers/{customer}", admin), ("/users/me", world.CustomerToken.AccessToken),
                     (MePath, world.CustomerToken.AccessToken), ($"/accounts?customerId={customer}", admin),
                     (Path(customer), admin), (Path(customer), world.AdviserToken.AccessToken),
                     ($"{Path(customer)}/submissions", admin), ($"{Path(customer)}/evidence", admin)
                 })
        {
            var response = await Send(HttpMethod.Get, path, token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
            foreach (var value in ScreeningValues)
            {
                content.ShouldNotContain(value, customMessage: path);
            }
        }
    }

    [Test]
    public async Task ScreeningWritesAndASendThatFail_LogNoText_AndTheirProblemsHoldNone()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(admin, customer, party, [SecretEntry()]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(admin, customer)).Single().GetProperty("id").GetGuid();
        await DecisionHttp.ShouldBeNoContent(await HitActionAsync(admin, customer, hit, "dismiss", "DISMISS-NOTE-SECRET"));
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await ScreeningHttp.AddPendingAsync(customer, MyWealthV2.Domain.Enums.ScreeningTrigger.Request);
        FunctionalTestSetup.WebApiServices.GetRequiredService<InMemoryScreeningChecks>().Failure =
            MyWealthV2.Domain.Enums.ScreeningFailure.Unavailable;
        Logs().Clear();
        var rowVersion = RowVersionOf(await GetAsync(admin, customer));
        var longEntry = SecretEntry();
        longEntry["detail"] = "HIT-DETAIL-SECRET " + new string('d', 1000);

        var responses = new[]
        {
            await Send(HttpMethod.Post, ScreeningHttp.OwnSearchPath(customer, party), admin, new Dictionary<string, object?>
            {
                ["searched"] = "SEARCH-TEXT-SECRET " + new string('s', 1000), ["searchedOn"] = ScreeningHttp.Today,
                ["hits"] = new[] { longEntry }, ["rowVersion"] = rowVersion
            }),
            await Send(HttpMethod.Post, ScreeningHttp.OwnSearchPath(customer, party), admin, new Dictionary<string, object?>
            {
                ["searched"] = "SEARCH-TEXT-SECRET", ["searchedOn"] = ScreeningHttp.Today, ["hits"] = new[] { SecretEntry() },
                ["rowVersion"] = StaleRowVersion
            }),
            await HitActionAsync(admin, customer, hit, "match", "MATCH-NOTE-SECRET " + new string('n', 1000)),
            await HitActionAsync(admin, customer, hit, "confirm", "CONFIRM-NOTE-SECRET"),
            await HitActionAsync(admin, customer, hit, "reopen", "REOPEN-NOTE-SECRET", StaleRowVersion),
            await DecisionHttp.PostAsync(world.SecondTenantAdmin.AccessToken, customer, "approve", DecisionHttp.ApproveBody())
        };
        await ScreeningHttp.SendAsync();

        responses.Select(response => (int)response.StatusCode).ShouldBe([400, 409, 400, 400, 409, 400]);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            foreach (var value in ScreeningValues)
            {
                content.ShouldNotContain(value);
            }
        }

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("Unavailable"));
        ShouldHoldNoScreeningValue(lines);
    }

    private static readonly string[] EntityValues =
        ["LEGAL-NAME-SECRET", "STRUCTURE-SECRET", "AUTHORITY-SECRET", "NOTE-SECRET", "MITIGATED-SECRET"];

    [Test]
    public async Task EntityWritesThatSucceedAndFail_LogNoLegalNameStructureAuthorityNoteOrStatement_AndRaiseNoOutboxMessage()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var before = await OutboxCountAsync();
        Logs().Clear();
        var body = SecretTrust();

        await SaveAsync(token, world.Customer.PublicId, body);
        await GetAsync(token, world.Customer.PublicId);
        await GetMineAsync(world.CustomerToken.AccessToken);
        var invalid = SecretTrust();
        invalid["rowVersion"] = RowVersionOf(await GetAsync(token, world.Customer.PublicId));
        ((Dictionary<string, object?>)EntityHttp.PartiesOf(invalid)[1]!)["authority"] = "AUTHORITY-SECRET" + new string('a', 500);
        EntityHttp.EntityOf(invalid)["structure"] = "STRUCTURE-SECRET" + new string('s', 2000);
        var failed = await PutAsync(token, world.Customer.PublicId, invalid);
        var stale = SecretTrust();
        stale["rowVersion"] = StaleRowVersion;
        var conflict = await PutAsync(token, world.Customer.PublicId, stale);

        failed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await failed.Content.ReadAsStringAsync();
        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("SaveCustomerDueDiligenceCommand"));
        foreach (var value in EntityValues)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
            problem.ShouldNotContain(value);
        }

        (await OutboxCountAsync()).ShouldBe(before);
    }

    /// <summary>The trust of due-diligence-entities §1.1 with a value of each new kind that a test can look for.</summary>
    private static Dictionary<string, object?> SecretTrust()
    {
        var robin = EntityHttp.Robin();
        robin["authority"] = "AUTHORITY-SECRET under the deed.";
        robin["note"] = "NOTE-SECRET about Robin.";
        var body = EntityHttp.TrustBody(robin);
        EntityHttp.EntityOf(body)["legalName"] = "LEGAL-NAME-SECRET Family Trust";
        EntityHttp.EntityOf(body)["structure"] = "STRUCTURE-SECRET: three trustees.";
        body["enhanced"] = EntityHttp.TrustEnhanced("MITIGATED-SECRET: a low risk.");
        return body;
    }

    /// <summary>Due-diligence-identity-checks R46: what no log line, message or problem detail may hold.</summary>
    private static readonly string[] IdentityCheckValues =
    [
        EvidenceHttp.Number, FamilyName, DateOfBirth, "Mere", "CONSENT-SECRET", "SOURCE-SECRET", "DETAIL-SECRET",
        "LINK-NOTE-SECRET", "COMPLETION-NOTE-SECRET"
    ];

    private static void ShouldHoldNoIdentityCheckValue(IEnumerable<string> lines)
    {
        foreach (var value in IdentityCheckValues)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static Dictionary<string, object?> SecretCheck(Guid? document) => new()
    {
        ["document"] = document,
        ["consent"] = new Dictionary<string, object?> { ["givenOn"] = ScreeningHttp.Today, ["how"] = "CONSENT-SECRET: signed form." }
    };

    private static Dictionary<string, object?> SecretLinkedVerification(Guid check) => new()
    {
        ["verifies"] = new[] { "Name", "DateOfBirth" },
        ["method"] = "Electronic",
        ["documents"] = Array.Empty<Guid>(),
        ["identityChecks"] = new[] { check },
        ["link"] = new Dictionary<string, object?>
        {
            ["mechanism"] = "InPersonVisit", ["note"] = "LINK-NOTE-SECRET: will visit.", ["completedOn"] = null
        },
        ["verifiedOn"] = ScreeningHttp.Today
    };

    private static InMemoryIdentityChecks IdentityProvider =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<InMemoryIdentityChecks>();

    private static async Task SendIdentityChecksAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MyWealthV2.Application.DueDiligence.SendIdentityChecks>()
            .RunAsync(FakeIdentityCheckConnections.Simulator);
    }

    [Test]
    public async Task IdentityCheckWritesThatSucceed_AndASend_LogTheCommandAndTheCustomer_AndNoValue_AndRaiseNoOutboxMessage()
    {
        var world = await NominatedWorld.CreateAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var party = await EvidenceHttp.RecordAsync(token, customer);
        var passport = await EvidenceHttp.AddDocumentAsync(token, customer, party);
        IdentityProvider.Script(FamilyName, IdentityProvider.Answer(
            new MyWealthV2.Application.DueDiligence.IdentityCheckAnswerResult(
                "SOURCE-SECRET register", "Matched", "Matched", "Matched", "DETAIL-SECRET: on file.")));
        var before = await OutboxCountAsync();
        Logs().Clear();

        var check = await EvidenceHttp.CreatedIdAsync(await IdentityCheckHttp.PostAsync(token, customer, party, SecretCheck(passport)));
        var cancelled = await EvidenceHttp.CreatedIdAsync(await IdentityCheckHttp.PostAsync(token, customer, party, SecretCheck(null)));
        await DecisionHttp.ShouldBeNoContent(await IdentityCheckHttp.CancelAsync(token, customer, cancelled));
        await SendIdentityChecksAsync();
        var verification = await EvidenceHttp.AddVerificationAsync(token, customer, party, SecretLinkedVerification(check));
        await DecisionHttp.ShouldBeNoContent(await Send(HttpMethod.Post,
            $"{Path(customer)}/verifications/{verification}/link/complete", token,
            new Dictionary<string, object?> { ["completedOn"] = ScreeningHttp.Today, ["note"] = "COMPLETION-NOTE-SECRET: seen." }));
        await EvidenceHttp.GetEvidenceAsync(token, customer);

        var lines = Logs().Lines;
        foreach (var command in new[] { "AskIdentityCheckCommand", "CancelIdentityCheckCommand", "CompleteVerificationLinkCommand" })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(customer.ToString()), command);
        }

        ShouldHoldNoIdentityCheckValue(lines);
        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task IdentityCheckWritesThatFail_AndASendThatFails_LogNoValue_AndTheirProblemsHoldNone()
    {
        var world = await NominatedWorld.CreateAsync();
        await IdentityCheckHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var party = await EvidenceHttp.RecordAsync(token, customer);
        var passport = await EvidenceHttp.AddDocumentAsync(token, customer, party);
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(customer, party);
        var verification = await EvidenceHttp.AddVerificationAsync(token, customer, party, SecretLinkedVerification(check));
        await IdentityCheckHttp.PostAsync(token, customer, party, SecretCheck(passport));
        IdentityProvider.Failure = MyWealthV2.Domain.Enums.IdentityCheckFailure.Unavailable;
        Logs().Clear();
        var longConsent = SecretCheck(passport);
        ((Dictionary<string, object?>)longConsent["consent"]!)["how"] = "CONSENT-SECRET " + new string('c', 500);
        var stale = SecretCheck(null);
        stale["rowVersion"] = StaleRowVersion;
        var unknownField = SecretCheck(null);
        unknownField["number"] = EvidenceHttp.Number;
        var longLink = SecretLinkedVerification(check);
        ((Dictionary<string, object?>)longLink["link"]!)["note"] = "LINK-NOTE-SECRET " + new string('l', 1000);

        var responses = new[]
        {
            await IdentityCheckHttp.PostAsync(token, customer, party, longConsent),
            await IdentityCheckHttp.PostAsync(token, customer, party, stale),
            await IdentityCheckHttp.PostAsync(token, customer, party, unknownField),
            await IdentityCheckHttp.PostAsync(token, customer, party, SecretCheck(passport)),
            await EvidenceHttp.PostVerificationAsync(token, customer, party, longLink),
            await Send(HttpMethod.Post, $"{Path(customer)}/verifications/{verification}/link/complete", token,
                new Dictionary<string, object?> { ["completedOn"] = ScreeningHttp.Today, ["note"] = "COMPLETION-NOTE-SECRET " + new string('n', 1000) }),
            await Send(HttpMethod.Delete, EvidenceHttp.DocumentPath(customer, passport), token)
        };
        await SendIdentityChecksAsync();

        responses.Select(response => (int)response.StatusCode).ShouldBe([400, 409, 400, 400, 400, 400, 409]);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            ShouldHoldNoIdentityCheckValue([content]);
        }

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("Unavailable"));
        ShouldHoldNoIdentityCheckValue(lines);
    }

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoValue(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.OutboxMessages.IgnoreQueryFilters().CountAsync();
    }
}
