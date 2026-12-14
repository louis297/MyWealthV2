using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R27, R28, due-diligence-evidence R37, R38, due-diligence-enhanced R38, R40: nothing of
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
