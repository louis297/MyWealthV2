using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.UnitConfirmation;

/// <summary>Fund-dealing R37 to R40 (docs/features/fund-dealing.md): a dealt instruction gets one confirmation, made by the event,
/// and whoever reads the instruction finds it.</summary>
[Parallelizable]
public class UnitConfirmationTests : TestBase
{
    private static readonly Guid UnitReportId = Guid.Parse("9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59");
    private static readonly DateTimeOffset RunAt = new(2027, 2, 17, 13, 10, 0, TimeSpan.Zero);

    private sealed record Dealt(DealingWorld World, Guid Application, Guid Redemption)
    {
        public int TenantId => World.Fund.Tenant.Id;
    }

    /// <summary>1,000.00 in and all the units out at 1.0816, dealt, and their events delivered.</summary>
    private static async Task<Dealt> DealAsync(bool granted = true)
    {
        var world = await DealingWorld.CreateAsync(new { priceMoveLimitPercent = 10m });
        if (granted)
        {
            await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, UnitReportId);
        }

        await world.Units.ChangeAsync(1, 81_600.00m);
        var application = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        var redemption = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.All, null, Day(1));
        (await world.Units.RunAsync(1)).InstructionsDealt.ShouldBe(2);
        await DeliverEventsAsync();
        return new Dealt(world, application, redemption);
    }

    private static async Task<List<ReportExecution>> StoredAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && db.Reports.Any(report => report.Id == row.ReportId && report.PublicId == UnitReportId))
            .OrderBy(row => row.Id).ToListAsync();
    }

    private static async Task<JsonElement> ConfirmationAsync(string token, string path) =>
        (await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, token), HttpStatusCode.OK)) is var item
        && item.TryGetProperty("unitDealing", out var deal)
            ? deal.GetProperty("documents").GetProperty("confirmation")
            : item.GetProperty("documents").GetProperty("confirmation");

    [Test]
    public async Task EachDeal_GetsOneConfirmation_WithTheSnapshotAndTheKey()
    {
        var dealt = await DealAsync();
        await RedeliverAsync<DealingInstructionDealt>();

        var stored = await StoredAsync(dealt.TenantId);

        stored.Select(row => row.EventKey)
            .ShouldBe([$"{dealt.Application:D}:Confirmation", $"{dealt.Redemption:D}:Confirmation"], ignoreOrder: true);
        var execution = stored.Single(row => row.EventKey!.StartsWith(dealt.Application.ToString("D"), StringComparison.Ordinal));
        (execution.TriggerKind, execution.Status, execution.TriggeredByUserId, execution.CreatedBy).ShouldBe(("Event", "Queued", null, "system"));
        using var snapshot = JsonDocument.Parse(execution.ParametersJson);
        snapshot.RootElement.EnumerateObject().Select(field => (field.Name, field.Value.GetString())).ShouldBe([
            ("customerId", dealt.World.Fund.People.Customer.PublicId.ToString()), ("dealingInstructionId", dealt.Application.ToString()),
            ("document", "Confirmation")]);
    }

    /// <summary>R38: nothing for a Tenant without the grant, and nothing for an instruction that was not dealt.</summary>
    [Test]
    public async Task WithoutTheGrant_OrWithoutADeal_ThereIsNone()
    {
        var dealt = await DealAsync(granted: false);
        (await StoredAsync(dealt.TenantId)).ShouldBeEmpty();
        (await ConfirmationAsync(dealt.World.Admin, $"{DealingHttp.Path}/{dealt.Application}")).ValueKind.ShouldBe(JsonValueKind.Null);

        await BatchHttp.GrantAsync(dealt.World.Fund.Tenant.PublicId, UnitReportId);
        var cancelled = await DealingHttp.EnterAsync(dealt.World.Adviser, dealt.World.Application(10m));
        (await DealingHttp.CancelAsync(dealt.World.Adviser, cancelled)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await DeliverEventsAsync();
        (await StoredAsync(dealt.TenantId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheDocuments_AreMade_AndHoldTheFiguresOfTheDeal()
    {
        var dealt = await DealAsync();
        var stored = await StoredAsync(dealt.TenantId);
        stored.Count.ShouldBe(2);
        foreach (var execution in stored)
        {
            await FixedClockReportJob.ExecuteAsync(execution.PublicId, RunAt);
        }

        var world = dealt.World;
        foreach (var (instruction, lines) in new[]
                 {
                     (dealt.Application, new[]
                     {
                         "We issued to you", "924.5562 units of", "Paid from your account", "1,000.00 NZD"
                     }),
                     (dealt.Redemption, new[]
                     {
                         "We redeemed for you", "1,000,000 units of", "Paid into your account", "1,081,600.00 NZD",
                         "This redemption took all the units of this account.",
                         "The money can be withdrawn once the fund has paid it into our client money account."
                     })
                 })
        {
            var execution = stored.Single(row => row.EventKey == $"{instruction:D}:Confirmation");
            var row = await PerformanceReportHttp.ReadExecutionAsync(execution.PublicId);
            (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", null));
            var text = await PdfTextAsync(world.Fund.Tenant.PublicId, execution.PublicId);
            var transaction = (await DealingHttp.GetAsync(world.Admin, instruction)).GetProperty("transactionId").GetGuid();
            foreach (var line in lines.Concat([
                         "North Advisory", "Unit Confirmation", $"Customer: {world.Fund.People.Customer.Name}", $"{world.Fund.Fund.Name} (NBF)",
                         $"Reference: {transaction.ToString("D")[..8]}", "Generated: 2027-02-17 13:10 (UTC)", "Price per unit", "1.0816 NZD",
                         "Pricing day", $"{Day(1):yyyy-MM-dd}", "Fees deducted", "None", "Page 1 of 1"]))
            {
                text.ShouldContain(line);
            }
        }
    }

    /// <summary>R40: the newest execution, on the instruction and on its Transaction, for everybody who reads them.</summary>
    [Test]
    public async Task WhoReadsTheInstruction_FindsItsDocument_AndDownloadsIt()
    {
        var dealt = await DealAsync();
        var stored = await StoredAsync(dealt.TenantId);
        stored.Count.ShouldBe(2);
        var execution = stored.Single(row => row.EventKey == $"{dealt.Application:D}:Confirmation");
        await FixedClockReportJob.ExecuteAsync(execution.PublicId, RunAt);
        var transaction = (await DealingHttp.GetAsync(dealt.World.Admin, dealt.Application)).GetProperty("transactionId").GetGuid();

        foreach (var token in new[] { dealt.World.Admin, dealt.World.Adviser, dealt.World.Customer })
        {
            foreach (var path in new[] { $"{DealingHttp.Path}/{dealt.Application}", $"/transactions/{transaction}" })
            {
                var confirmation = await ConfirmationAsync(token, path);
                (FundHttp.Text(confirmation, "executionId"), FundHttp.Text(confirmation, "status"))
                    .ShouldBe((execution.PublicId.ToString(), "Succeeded"));
            }

            // R41: each row of the list has its own document (adviser-portal-fund-dealing S2).
            foreach (var row in (await DealingHttp.ListAsync(token)).GetProperty("items").EnumerateArray())
            {
                row.TryGetProperty("documents", out var documents).ShouldBeTrue();
                var own = stored.SingleOrDefault(item => item.EventKey == $"{row.GetProperty("id").GetGuid():D}:Confirmation");
                var listed = documents.GetProperty("confirmation");
                (listed.ValueKind == JsonValueKind.Null ? null : listed.GetProperty("executionId").GetString()).ShouldBe(own?.PublicId.ToString());
            }

            (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{execution.PublicId}/download", token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var other = await DealingWorld.CreateAsync(name: "South Advisory", code: "south-advisory");
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{execution.PublicId}", other.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R39: a document of a deal that the Customer does not have is refused.</summary>
    [Test]
    public async Task ADealOfAnotherCustomer_IsRefused()
    {
        var dealt = await DealAsync(granted: false);
        var id = await StoreAsync(dealt, dealt.World.Fund.People.OtherCustomer.PublicId);

        await FixedClockReportJob.ExecuteAsync(id, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(id);
        (row.Status, row.ErrorMessage).ShouldBe(("Failed", "The deal of this document was not found."));
    }

    private static async Task<Guid> StoreAsync(Dealt dealt, Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reportId = await db.Reports.AsNoTracking().Where(row => row.PublicId == UnitReportId).Select(row => row.Id).SingleAsync();
        var parameters = JsonSerializer.Serialize(new { customerId, dealingInstructionId = dealt.Application, document = "Confirmation" });
        var execution = ReportExecution.Queue(
            dealt.TenantId, reportId, ReportTriggerKinds.Event, parameters, null, eventKey: $"{dealt.Application:D}:Confirmation");
        execution.CreatedBy = "system";
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync();
        return execution.PublicId;
    }
}
