using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Disclosure;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.AdviceDocuments.AdviceDocumentHttp;
using TradeConfirmationHttp = MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>Advice-document R16, R40: from the give to the download, no text of the record, of the fact find or of a statement
/// is in a log, and a refusal names no value.</summary>
[Parallelizable]
public class AdviceDocumentPrivacyTests : TestBase
{
    private static readonly string[] Values =
    [
        AdviceHttp.Title, "An investment plan for the savings", "no advice on the mortgage", "three months of spending",
        "earns its advisory fee", "We met twice", "need this money for 25 years", "fall by a third or more", "Growth 80/20",
        FactFindHttp.Note, FactFindHttp.Needs, FactFindHttp.Experience, FactFindHttp.GoalName, "95000", "95,000",
        "own model portfolios of listed shares"
    ];

    [Test]
    public async Task TheGive_TheHandler_TheGeneration_AndTheTwoRoutes_LogIdsAndNoText()
    {
        var world = await GrantedAsync();
        var (token, customer) = (world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DisclosureHttp.WriteStatementAsync(world.Tenant.PublicId, 0);
        await DisclosureHttp.WrittenOnAsync(world.Tenant.Id, 1, new DateOnly(2026, 12, 20));
        var factFind = await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        var portfolio = await AdviceHttp.PortfolioAsync(token, "Growth 80/20");
        var goal = FactFindHttp.GoalsOf(factFind)[0].Id;
        Logs().Clear();

        var record = await GivenAsync(
            world, recommendations: AdviceHttp.Recommendation("Assign", null, portfolio, null, goal));
        await TradeConfirmationHttp.DeliverEventsAsync();
        var first = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        await BatchHttp.SetExecutionStatusAsync(first, "Failed");
        await AdviceHttp.Send(HttpMethod.Post, $"{AdviceHttp.Path(customer, record)}/document", token)
            .ShouldBeAsync(HttpStatusCode.Accepted);
        await RunAsync((await ExecutionsAsync(world.Tenant.Id)).Last().PublicId);
        (await ExecutionsAsync(world.Tenant.Id)).Last().Status.ShouldBe("Succeeded");
        await AdviceHttp.Send(HttpMethod.Get, $"/users/me/advice-records/{record}/document", world.CustomerToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.OK);

        var lines = Logs().Lines;
        foreach (var request in new[] { "GiveAdviceRecordCommand", "MakeAdviceDocumentCommand", "GetMyAdviceDocumentQuery" })
        {
            lines.ShouldContain(line => line.Contains(request) && line.Contains(record.ToString()), request);
        }

        ShouldHoldNoText(lines);
        ShouldHoldNoText((await StoredAsync(world.Tenant.Id)).ToArray());
    }

    [Test]
    public async Task ARefusedGeneration_AndRefusedRequests_SayNoValue()
    {
        var world = await GrantedAsync();
        var (token, customer) = (world.AdviserToken.AccessToken, world.Customer.PublicId);
        var record = await GivenAsync(world);
        await TradeConfirmationHttp.DeliverEventsAsync();
        var execution = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        Logs().Clear();

        var exists = await AdviceHttp.Send(HttpMethod.Post, $"{AdviceHttp.Path(customer, record)}/document", token);
        await WithdrawAsync(world, record);
        await RunAsync(execution);
        var withdrawn = await AdviceHttp.Send(HttpMethod.Post, $"{AdviceHttp.Path(customer, record)}/document", token);
        var unknownField = await AdviceHttp.Send(
            HttpMethod.Post, $"{AdviceHttp.Path(customer, record)}/document", token, new JsonObject { ["note"] = "NOTE-SECRET" });

        var responses = new[] { exists, withdrawn, unknownField };
        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.BadRequest);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            ShouldHoldNoText([content]);
            content.ShouldNotContain("SECRET");
        }

        ReportExecution refused = (await ExecutionsAsync(world.Tenant.Id)).Single();
        (refused.Status, refused.ErrorMessage).ShouldBe(("Failed", "This advice record was withdrawn."));
        ShouldHoldNoText(Logs().Lines);
        Logs().Lines.ShouldAllBe(line => !line.Contains("SECRET"));
    }

    /// <summary>The stored event and the stored executions, which carry ids.</summary>
    private static Task<List<string>> StoredAsync(int tenantId) => AdviceHttp.InDatabaseAsync(async db =>
    {
        var events = await db.OutboxMessages.Where(row => row.Type.Contains("AdviceRecordGiven")).Select(row => row.Payload).ToListAsync();
        events.ShouldNotBeEmpty();
        return events.Concat((await ExecutionsAsync(tenantId)).Select(row => row.ParametersJson)).ToList();
    });

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoText(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }
}
