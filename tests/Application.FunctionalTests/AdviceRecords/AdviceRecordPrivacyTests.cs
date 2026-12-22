using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R45, R46: no text of a record, a decision or a withdrawal in a log or a problem, and nothing of a
/// record in a read of due diligence.</summary>
[Parallelizable]
public class AdviceRecordPrivacyTests : TestBase
{
    private const string Withdrawal = "Given under the wrong customer.";
    private const string DecisionNote = "The first recommendation only.";

    private static readonly string[] Values =
    [
        Title, "An investment plan for the savings", "no advice on the mortgage", "three months of spending", "earns its advisory fee",
        "We met twice", "need this money for 25 years", "fall by a third or more", "described the fall of a third", DecisionNote, Withdrawal
    ];

    [Test]
    public async Task EachWriteThatSucceeds_LogsTheCommandAndTheCustomer_AndNoText()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        Logs().Clear();

        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio)));
        await SaveAsync(token, customer, record, Body(Recommendation("Assign", null, portfolio)));
        await GiveAsync(token, customer, record);
        await ActAsync(token, customer, record, "decisions", DecisionBody("AcceptedInPart", DecisionNote)).ShouldBeAsync(HttpStatusCode.NoContent);
        await ReadAsync(await Send(HttpMethod.Get, $"/users/me/advice-records/{record}", world.CustomerToken.AccessToken));
        await ActAsync(token, customer, record, "withdraw", Note(Withdrawal)).ShouldBeAsync(HttpStatusCode.NoContent);
        await ActAsync(token, customer, await OpenAsync(token, customer, Body()), "discard").ShouldBeAsync(HttpStatusCode.NoContent);

        var lines = Logs().Lines;
        foreach (var command in new[]
                 {
                     "OpenAdviceRecordCommand", "SaveAdviceRecordCommand", "GiveAdviceRecordCommand", "RecordAdviceDecisionCommand",
                     "WithdrawAdviceRecordCommand", "DiscardAdviceRecordCommand"
                 })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(customer.ToString()), command);
        }

        ShouldHoldNoText(lines);
    }

    [Test]
    public async Task WritesThatFail_LogNoText_AndTheirProblemsHoldNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(token, customer, Body());
        var tooLong = Body(Recommendation("ACTION-SECRET", null, null));
        tooLong["title"] = Title + new string('x', 100);
        tooLong["rowVersion"] = RowVersionOf(await GetAsync(token, customer, record));
        var stale = Body();
        stale["rowVersion"] = StaleRowVersion;
        var unknownField = Body();
        unknownField["employer"] = "EMPLOYER-SECRET";
        var wrongType = Body();
        wrongType["replaces"] = "ID-SECRET";
        Logs().Clear();

        var responses = new List<HttpResponseMessage>
        {
            await Send(HttpMethod.Post, Path(customer), token, unknownField),
            await Send(HttpMethod.Post, Path(customer), token, wrongType),
            await Send(HttpMethod.Put, Path(customer, record), token, tooLong),
            await Send(HttpMethod.Put, Path(customer, record), token, stale),
            await ActAsync(token, customer, record, "give", GiveBody(channel: "CHANNEL-SECRET")),
            await ActAsync(token, customer, record, "decisions", DecisionBody("AcceptedInPart", DecisionNote)),
            await ActAsync(token, customer, record, "withdraw", Note(Withdrawal))
        };

        responses.Select(response => (int)response.StatusCode).ShouldBe([400, 400, 400, 409, 400, 400, 400]);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            ShouldHoldNoText([content]);
            content.ShouldNotContain("SECRET");
        }

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoText(lines);
        lines.ShouldAllBe(line => !line.Contains("SECRET"));
    }

    [Test]
    public async Task TheCustomerItem_AndTheDueDiligenceRecordAndItsFile_HoldNothingOfARecord()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DueDiligenceHttp.SaveAsync(admin, customer);
        await DueDiligenceFixture.ApproveAsync(customer);
        var record = await OpenAsync(admin, customer, Body());
        var given = await GiveAsync(admin, customer, record);

        foreach (var path in new[] { "/users/customers", $"/users/customers/{customer}", DueDiligenceHttp.Path(customer) })
        {
            var text = (await ReadAsync(await Send(HttpMethod.Get, path, admin))).GetRawText();
            ShouldHoldNoText([text]);
            text.ShouldNotContain("advice", Case.Insensitive);
        }

        ShouldHoldNoText([await FileHttp.PdfTextAsync(admin, customer)]);

        // And the record holds nothing of the due diligence.
        foreach (var value in new[]
                 {
                     DueDiligenceHttp.FamilyName, DueDiligenceHttp.DateOfBirth, DueDiligenceHttp.AddressLine, DueDiligenceHttp.Purpose,
                     DueDiligenceHttp.SourceOfFunds, DueDiligenceHttp.ExpectedActivity
                 })
        {
            given.GetRawText().ShouldNotContain(value);
        }
    }

    private static JsonObject Note(string note) => new() { ["note"] = note };

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoText(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }
}
