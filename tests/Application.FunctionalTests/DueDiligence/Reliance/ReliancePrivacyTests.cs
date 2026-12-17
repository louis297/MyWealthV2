using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.Reliance;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.RelianceFixture;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R35 to R37: a Customer reads nothing new, no value of this slice reaches a log, and no
/// write raises an outbox event.</summary>
[Parallelizable]
public class ReliancePrivacyTests : TestBase
{
    private const string Firm = "Sample Firm 9191 Limited";
    private const string Registration = "SAMPLEREG-5151";
    private const string Note = "Sample note of the arrangement 4242";
    private const string EndNote = "Sample note of the end 6363";
    private const string Reason = "Sample reason of the reliance file 7474";
    private const string Reference = "SAMPLEREF-8282";
    private const string RecordsNote = "Sample note of the records 1313";

    private static readonly string[] Values = [Firm, Registration, Note, EndNote, Reason, Reference, RecordsNote];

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
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutboxMessages.IgnoreQueryFilters().CountAsync();
    }

    private static Dictionary<string, object?> Arrangement(string direction = "Inward")
    {
        var body = Body(direction, firmName: Firm);
        body["registration"] = Registration;
        body["note"] = Note;
        return body;
    }

    private static async Task<string> RowVersionAsync(string token, Guid id) =>
        (await GetAsync(token, id)).GetProperty("rowVersion").GetString()!;

    [Test]
    public async Task WritesThatSucceed_AndTheReads_LogTheCommandsAndTheIds_AndNoValue_AndWriteNoOutboxRow()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var outbox = await OutboxCountAsync();
        Logs().Clear();

        var inward = await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, admin, Arrangement()));
        var change = Arrangement();
        change.Remove("direction");
        change.Remove("basis");
        change["rowVersion"] = await RowVersionAsync(admin, inward);
        (await Send(HttpMethod.Put, ItemPath(inward), admin, change)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ListAsync(admin, $"?search={Uri.EscapeDataString(Firm)}");
        var body = VerificationByRelianceTests.ByReliance(inward);
        body["sourceReference"] = Reference;
        var verification = await EvidenceHttp.AddVerificationAsync(admin, customer, party, body);
        await VerificationRecordsTests.RequestAsync(admin, customer, verification);
        await VerificationRecordsTests.ReceiveAsync(admin, customer, verification, [], RecordsNote);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.ApproveAsync(admin, customer);
        var outward = await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, admin, Arrangement("Outward")));
        await RelianceFileTests.BytesAsync(await RelianceFileTests.MakeAsync(admin, customer, outward, reason: Reason), customer, "pdf");
        await RelianceFileTests.BytesAsync(await RelianceFileTests.MakeAsync(admin, customer, outward, copies: true, reason: Reason), customer, "zip");
        await FileHttp.BytesAsync(await FileHttp.MakeAsync(admin, customer), customer, "pdf");
        (await Send(HttpMethod.Post, EndPath(inward), admin,
            new { endedOn = "2026-09-30", note = EndNote, rowVersion = await RowVersionAsync(admin, inward) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ReviewHttp.CheckAsync(admin, customer);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains(nameof(CreateRelianceArrangementCommand)));
        lines.ShouldContain(line => line.Contains(nameof(ChangeRelianceArrangementCommand)) && line.Contains(inward.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(EndRelianceArrangementCommand)) && line.Contains(inward.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(RecordIdentityVerificationCommand)) && line.Contains(customer.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(RequestVerificationRecordsCommand)) && line.Contains(verification.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(ReceiveVerificationRecordsCommand)) && line.Contains(verification.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(MakeRelianceFileCommand)) && line.Contains(customer.ToString()));
        ShouldHoldNoValue(lines);
        (await OutboxCountAsync()).ShouldBe(outbox);
    }

    [Test]
    public async Task WritesThatFail_LogNoValue()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var inward = await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, admin, Arrangement()));
        var verification = await EvidenceHttp.AddVerificationAsync(admin, customer, party, VerificationByRelianceTests.ByReliance(inward));
        Logs().Clear();

        var tooLong = Arrangement();
        tooLong["note"] = Note + new string('x', 2000);
        (await Send(HttpMethod.Post, ArrangementsPath, admin, tooLong)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var outwardOverseas = Arrangement("Outward");
        outwardOverseas["basis"] = "OverseasEquivalent";
        (await Send(HttpMethod.Post, ArrangementsPath, admin, outwardOverseas)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = VerificationByRelianceTests.ByReliance(Guid.NewGuid());
        body["sourceReference"] = Reference;
        (await EvidenceHttp.PostVerificationAsync(admin, customer, party, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Send(HttpMethod.Post, VerificationRecordsTests.ReceivePath(customer, verification), admin,
            new { receivedOn = "2026-12-07", note = RecordsNote + new string('x', 1000) })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RelianceFileTests.MakeAsync(admin, customer, inward, reason: Reason)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Send(HttpMethod.Post, EndPath(inward), admin,
            new { endedOn = "2026-09-30", note = EndNote + new string('x', 1000), rowVersion = await RowVersionAsync(admin, inward) }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        ShouldHoldNoValue(Logs().Lines);
    }

    [Test]
    public async Task ACustomer_ReadsNothingNew_AndGets403OnEveryRouteOfTheSlice()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var token = world.CustomerToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(admin, customer, party);
        var inPerson = await EvidenceHttp.AddVerificationAsync(admin, customer, party, EvidenceHttp.InPerson(passport));
        var before = await (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.MePath, token)).Content.ReadAsStringAsync();
        (await EvidenceHttp.WithdrawAsync(admin, customer, inPerson)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var inward = await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, admin, Arrangement()));
        var body = VerificationByRelianceTests.ByReliance(inward);
        body["documents"] = new[] { passport };
        var verification = await EvidenceHttp.AddVerificationAsync(admin, customer, party, body);
        await VerificationRecordsTests.RequestAsync(admin, customer, verification);

        var mine = await (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.MePath, token)).Content.ReadAsStringAsync();

        mine.ShouldBe(before);
        foreach (var value in Values.Append("Reliance").Append("reliance"))
        {
            mine.ShouldNotContain(value);
        }

        (await Send(HttpMethod.Get, ArrangementsPath, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, VerificationRecordsTests.RequestPath(customer, verification), token, new { requestedOn = "2026-12-05" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RelianceFileTests.MakeAsync(token, customer, inward)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
