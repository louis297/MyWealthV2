using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.FunctionalTests.AccountMonitoring;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;
using MyWealthV2.Application.FunctionalTests.Users;
using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-file-and-register R19, R53 to R55: what is never in a file, what a Customer reads, and that no
/// text of this slice reaches a log or an event.</summary>
[Parallelizable]
public class DueDiligenceFilePrivacyTests : TestBase
{
    private const string Note = "Sample note about the closed portfolio";
    private const string Reason = "Sample reason naming the inquiry";
    private const string Grounds = "Sample grounds of the hidden kind";
    private const string Reference = "SAMPLEREF-737373";

    private static readonly string[] Values = [Note, Reason, Grounds, Reference, DueDiligenceHttp.FamilyName];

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

    [Test]
    public async Task AFile_HoldsNoSuspicionRecord_NoFullNumber_AndNoNameOfAnotherCustomerWithTheSameNumber()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var document = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(admin, customer))[0].GetProperty("id").GetGuid();
        (await EvidenceHttp.ReadAsync(await EvidenceHttp.Send(HttpMethod.Get, EvidenceHttp.DocumentPath(customer, document), admin)))
            .GetProperty("number").GetString().ShouldBe(EvidenceHttp.Number);
        var otherParty = await EvidenceHttp.RecordAsync(admin, world.OtherCustomer.PublicId);
        await EvidenceHttp.AddDocumentAsync(admin, world.OtherCustomer.PublicId, otherParty);
        var alert = await MonitoringHttp.RaisedAsync(admin, customer, "A sample alert.");
        var record = await MonitoringHttp.IdAsync(await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin,
            new { customerId = customer, formedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), grounds = Grounds, alerts = new[] { alert } }));
        var rowVersion = (await MonitoringHttp.GetAsync(admin, $"/suspicion-records/{record}")).GetProperty("rowVersion").GetString();
        (await MonitoringHttp.Send(HttpMethod.Post, $"/suspicion-records/{record}/decide", admin, new
        {
            decision = "Reported",
            reportedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            reference = Reference,
            note = Note,
            rowVersion
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var text = await FileHttp.PdfTextAsync(admin, customer);

        text.ShouldContain("A sample alert.");
        text.ShouldContain("The same number is recorded for another customer of the firm");
        text.ShouldNotContain(Grounds);
        text.ShouldNotContain(Reference);
        text.ShouldNotContain(record.ToString());
        text.ShouldNotContain(EvidenceHttp.Number);
        text.ShouldNotContain("Olga Other");
        text.ShouldNotContain("suspicion", Case.Insensitive);
    }

    [Test]
    public async Task ACustomer_Gets403OnEveryNewRoute_AndReadsWhatTheyReadBefore()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var token = world.CustomerToken.AccessToken;
        await Reports.CustomerPerformance.PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, RegisterReportHttp.ReportId);
        var mine = await (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.MePath, token)).Content.ReadAsStringAsync();

        await FileHttp.BytesAsync(await FileHttp.MakeAsync(world.TenantAdmin.AccessToken, customer), customer, "pdf");
        await RelationshipFixture.EndAsync(world.TenantAdmin.AccessToken, customer);

        (await FileHttp.MakeAsync(token, customer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DueDiligenceHttp.Send(HttpMethod.Get, FileHttp.ExportsPath(customer), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RelationshipHttp.StateAsync(token, customer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DueDiligenceHttp.Send(HttpMethod.Get, RelationshipHttp.Path(customer), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RelationshipHttp.WithdrawAsync(token, customer, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RegisterReportHttp.RequestAsync(token, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.MePath, token)).Content.ReadAsStringAsync()).ShouldBe(mine);
    }

    [Test]
    public async Task WritesThatSucceed_AFile_AndARegister_LogTheCommandsAndTheIds_AndNoValue_AndWriteNoOutboxRow()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await Reports.CustomerPerformance.PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, RegisterReportHttp.ReportId);
        var outbox = await OutboxCountAsync();
        Logs().Clear();

        await FileHttp.BytesAsync(await FileHttp.MakeAsync(admin, customer, reason: Reason), customer, "pdf");
        await FileHttp.BytesAsync(await FileHttp.MakeAsync(admin, customer, copies: true, reason: Reason), customer, "zip");
        await FileHttp.ExportsAsync(admin, customer);
        await RelationshipFixture.CloseAccountsAsync(customer);
        var end = await EvidenceHttp.CreatedIdAsync(await RelationshipHttp.StateAsync(admin, customer, note: Note));
        (await RelationshipHttp.WithdrawAsync(admin, customer, end, Note)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await RelationshipHttp.ListAsync(admin, customer);
        var execution = await RegisterReportHttp.QueueAsync(admin, new { });
        await FixedClockReportJob.ExecuteAsync(execution, DateTimeOffset.UtcNow);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains(nameof(MakeDueDiligenceFileCommand)) && line.Contains(customer.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(StateRelationshipEndCommand)) && line.Contains(customer.ToString()));
        lines.ShouldContain(line => line.Contains(nameof(WithdrawRelationshipEndCommand)) && line.Contains(end.ToString()));
        ShouldHoldNoValue(lines);
        (await OutboxCountAsync()).ShouldBe(outbox);
    }

    [Test]
    public async Task WritesThatFail_LogNoValue()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await AccountHttp.OpenAccountAsync(admin, customer);
        Logs().Clear();

        (await FileHttp.MakeAsync(admin, customer, reason: Reason + new string('x', 500))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RelationshipHttp.StateAsync(admin, customer, note: Note)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RelationshipHttp.StateAsync(admin, customer, note: Note + new string('x', 1000))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RelationshipHttp.WithdrawAsync(admin, customer, Guid.NewGuid(), Note)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        ShouldHoldNoValue(Logs().Lines);
    }
}
