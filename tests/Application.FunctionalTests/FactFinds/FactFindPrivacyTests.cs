using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.FactFinds.FactFindHttp;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>Fact-finds R8, R28 to R30: nothing of a fact find in a log, an event, a problem or another item, and nothing of
/// the due diligence record in a fact find.</summary>
[Parallelizable]
public class FactFindPrivacyTests : TestBase
{
    private const string LineName = "Mortgage";
    private const string Amount = "420000";

    private static readonly string[] Values = [LineName, Amount, "95000", Note, Needs, Experience, GoalName, "2051-06-30"];

    [Test]
    public async Task AWriteThatSucceeds_LogsTheCommandAndTheCustomer_AndNoValue_AndRaisesNoOutboxMessage()
    {
        var world = await NominatedWorld.CreateAsync();
        var before = await OutboxCountAsync();
        Logs().Clear();

        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, FullBody());
        await GetMineAsync(world.CustomerToken.AccessToken);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("SaveCustomerFactFindCommand")
                                    && line.Contains(world.Customer.PublicId.ToString()));
        ShouldHoldNoValue(lines);
        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task WritesThatFail_LogNoValue_AndTheirProblemsHoldNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var invalid = FullBody();
        invalid["situation"]!["lines"]![4]!["currency"] = "XTS";
        invalid["goals"]!["items"]![0]!["importance"] = "VITAL-SECRET";
        var unknownField = FullBody();
        unknownField["situation"]!["lines"]![0]!["employer"] = "EMPLOYER-SECRET";
        var wrongType = FullBody();
        wrongType["situation"]!["lines"]![0]!["amount"] = "AMOUNT-SECRET";
        Logs().Clear();

        var responses = new[]
        {
            await PutAsync(token, world.Customer.PublicId, invalid),
            await PutAsync(token, world.Customer.PublicId, FullBody(StaleRowVersion)),
            await PutAsync(token, world.Customer.PublicId, unknownField),
            await PutAsync(token, world.Customer.PublicId, wrongType)
        };

        responses.Select(response => (int)response.StatusCode).ShouldBe([400, 409, 400, 400]);
        foreach (var response in responses)
        {
            var content = await response.Content.ReadAsStringAsync();
            ShouldHoldNoValue([content]);
            content.ShouldNotContain("SECRET");
            content.ShouldNotContain("XTS");
        }

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoValue(lines);
        lines.ShouldAllBe(line => !line.Contains("SECRET") && !line.Contains("XTS"));
    }

    [Test]
    public async Task TheCustomerItem_TheList_AndTheDueDiligenceRecordAndItsFile_HoldNothingOfIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = world.Customer.PublicId;
        await DueDiligenceHttp.SaveAsync(admin, id);
        await DueDiligenceFixture.ApproveAsync(id);
        var written = await SaveAsync(admin, id, FullBody());

        foreach (var path in new[] { "/users/customers", $"/users/customers/{id}", DueDiligenceHttp.Path(id) })
        {
            var text = (await ReadAsync(await Send(HttpMethod.Get, path, admin))).GetRawText();
            ShouldHoldNoValue([text]);
            text.ShouldNotContain("factFind", Case.Insensitive);
        }

        ShouldHoldNoValue([await FileHttp.PdfTextAsync(admin, id)]);

        // R8: and the fact find holds nothing of the due diligence record.
        foreach (var item in new[] { written, await GetMineAsync(world.CustomerToken.AccessToken) })
        {
            foreach (var value in new[]
                     {
                         DueDiligenceHttp.FamilyName, DueDiligenceHttp.DateOfBirth, DueDiligenceHttp.AddressLine,
                         DueDiligenceHttp.Purpose, DueDiligenceHttp.SourceOfFunds, DueDiligenceHttp.ExpectedActivity
                     })
            {
                item.GetRawText().ShouldNotContain(value);
            }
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
