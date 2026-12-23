using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using static MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>Advice-disclosure R40: no reliability event and no note in a log or a problem, and nothing of a disclosure in the
/// read of a Customer or of an Adviser (R39).</summary>
[Parallelizable]
public class DisclosurePrivacyTests : TestBase
{
    private const string Reliability = "Censured on 1 March 2026.";
    private const string LineNote = "The customer was in a hurry.";
    private const string AcknowledgementNote = "Answered by a short email.";
    private const string WithdrawalNote = "Recorded under the wrong customer.";

    private static readonly string[] Values =
        [Reliability, LineNote, AcknowledgementNote, WithdrawalNote, "charge no fee for the advice", FeeChange];

    [Test]
    public async Task EachWriteThatSucceeds_LogsTheCommandAndTheIds_AndNoText()
    {
        var world = await WrittenAsync();
        var (alex, customer) = (world.AdviserToken.AccessToken, world.Customer.PublicId);
        Logs().Clear();

        await WriteStatementAsync(world.Tenant.PublicId, 1, materialChanges: ["Fees"], changeNote: FeeChange);
        await WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 1, reliability: Reliability);
        var body = LineBody(["Fees"], 2, world.Adviser.PublicId, 2);
        body["note"] = LineNote;
        var line = await RecordAsync(alex, customer, body);
        await PostAsync("acknowledgement", Acknowledgement($"{Today:yyyy-MM-dd}")).ShouldBeAsync(HttpStatusCode.NoContent);
        await GetAsync(world.CustomerToken.AccessToken, $"/users/me/disclosures/{line}");
        await PostAsync("withdraw", new JsonObject { ["note"] = WithdrawalNote }).ShouldBeAsync(HttpStatusCode.NoContent);

        var lines = Logs().Lines;
        ShouldName("WriteDisclosureStatementCommand", world.Tenant.PublicId);
        ShouldName("WriteAdviserStatementCommand", world.Adviser.PublicId);
        ShouldName("RecordDisclosureLineCommand", customer);
        ShouldName("AcknowledgeDisclosureLineCommand", line);
        ShouldName("WithdrawDisclosureLineCommand", line);
        ShouldHoldNoText(lines);

        void ShouldName(string command, Guid id) =>
            lines.ShouldContain(entry => entry.Contains(command) && entry.Contains(id.ToString()), command);

        Task<HttpResponseMessage> PostAsync(string action, JsonObject sent) =>
            Send(HttpMethod.Post, $"{LinePath(customer, line)}/{action}", alex, sent);
    }

    [Test]
    public async Task WritesThatFail_LogNoText_AndTheirProblemsHoldNone()
    {
        var world = await WrittenAsync();
        var (alex, admin, customer) = (world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var line = await RecordAsync(alex, customer, LineBody(["Fees"]));
        var system = (await Accounts.AccountHttp.SignInSystemAdmin()).AccessToken;
        var wrongStatement = StatementBody(1, ["Fees"], ["SECTION-SECRET"], FeeChange);
        var wrongAdviser = AdviserBody(1, reliability: Reliability + new string('x', 2000));
        var unknownField = AdviserBody(1, reliability: Reliability);
        unknownField["employer"] = "EMPLOYER-SECRET";
        var wrongLine = LineBody(["SECTION-SECRET"]);
        (wrongLine["channel"], wrongLine["note"]) = ("CHANNEL-SECRET", LineNote);
        Logs().Clear();

        var responses = new List<HttpResponseMessage>
        {
            await PutStatementAsync(system, world.Tenant.PublicId, wrongStatement),
            await PutAdviserAsync(admin, world.Adviser.PublicId, wrongAdviser),
            await PutAdviserAsync(admin, world.Adviser.PublicId, unknownField),
            await PutAdviserAsync(admin, world.Adviser.PublicId, AdviserBody(0, reliability: Reliability)),
            await PostLineAsync(alex, customer, wrongLine),
            await Send(HttpMethod.Post, $"{LinePath(customer, line)}/acknowledgement", alex, Acknowledgement("DAY-SECRET")),
            await Send(
                HttpMethod.Post, $"{LinePath(customer, line)}/withdraw", alex,
                new JsonObject { ["note"] = WithdrawalNote + new string('x', 1000) })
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
        lines.ShouldAllBe(entry => !entry.Contains("SECRET"));
    }

    [Test]
    public async Task TheCustomer_TheAdviser_AndTheirLists_SayNothingOfADisclosure()
    {
        var world = await WrittenAsync();
        var admin = world.TenantAdmin.AccessToken;
        var body = LineBody(["Fees"], 1, world.Adviser.PublicId, 1);
        body["note"] = LineNote;
        await RecordAsync(admin, world.Customer.PublicId, body);

        foreach (var path in new[]
                 {
                     "/users/customers", $"/users/customers/{world.Customer.PublicId}", "/users/advisers",
                     $"/users/advisers/{world.Adviser.PublicId}"
                 })
        {
            var text = (await GetAsync(admin, path)).GetRawText();
            ShouldHoldNoText([text]);
            text.ShouldNotContain("disclosure", Case.Insensitive);
            text.ShouldNotContain("statement", Case.Insensitive);
        }
    }

    private static JsonObject Acknowledgement(string day) => new()
    {
        ["acknowledgedOn"] = day, ["channel"] = "Email", ["note"] = AcknowledgementNote
    };

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoText(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(entry => !entry.Contains(value), value);
        }
    }
}
