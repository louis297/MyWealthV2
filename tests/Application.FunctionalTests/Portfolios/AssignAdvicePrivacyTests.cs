using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using static MyWealthV2.Application.FunctionalTests.Portfolios.AssignmentAdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Advice-assignments R24: no note in a log or a problem.</summary>
[Parallelizable]
public class AssignAdvicePrivacyTests : TestBase
{
    private const string Secret = "NOTE-SECRET";

    [Test]
    public async Task AnAssignAndALink_TakenOrRefused_LogTheAccountAndTheIds_AndNoNote()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var account = await AccountAsync(world);
        var unknown = Guid.NewGuid();
        var tooLong = Secret + new string('x', 1000);
        Logs().Clear();

        var refused = new[]
        {
            await LinkAsync(token, account, adviceNote: Secret),
            await AssignAsync(token, account, portfolio, unknown, Secret),
            await AssignAsync(token, account, portfolio, adviceNote: tooLong)
        };
        await AssignAsync(token, account, portfolio, adviceNote: Secret).ShouldBeAsync(HttpStatusCode.OK);
        await LinkAsync(token, account, adviceNote: Secret).ShouldBeAsync(HttpStatusCode.NoContent);
        await LinkAsync(token, account, adviceNote: tooLong).ShouldBeAsync(HttpStatusCode.BadRequest);

        foreach (var response in refused)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).ShouldNotContain(Secret);
        }

        var lines = Logs().Lines;
        lines.ShouldContain(line =>
            line.Contains("AssignPortfolioCommand") && line.Contains(account.ToString()) && line.Contains(unknown.ToString()));
        lines.ShouldContain(line => line.Contains("LinkAssignmentAdviceCommand") && line.Contains(account.ToString()));
        lines.ShouldAllBe(line => !line.Contains(Secret));
    }

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();
}
