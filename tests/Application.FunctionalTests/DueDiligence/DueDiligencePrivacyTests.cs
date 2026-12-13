using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R27, R28, due-diligence-evidence R37, R38: nothing of a record or of its evidence in a
/// log, an event or another item.</summary>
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

    /// <summary>A JPEG whose bytes carry a marker a log could show.</summary>
    private static byte[] MarkedJpeg() => [.. EvidenceHttp.Jpeg, .. "EVIDENCE-BYTES"u8.ToArray()];

    private static void ShouldHoldNoEvidenceValue(IReadOnlyList<string> lines)
    {
        foreach (var value in EvidenceValues)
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
