extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The group "Projection assumptions" of the page Advice, the page of a version of them and the form of a new one
/// (docs/backoffice/back-office-advice.md BO-A17 to BO-A19).</summary>
public partial class BackOfficePageTests
{
    private const string StartingAssumptionsNotice =
        "This firm still has the starting assumptions. They are the rates that the regulations set for the yearly projection of a KiwiSaver member, and the firm should state its own.";

    [Test]
    public async Task TenantAdvice_OnTheStartingAssumptions_ShowsThem_WithTheirNotice()
    {
        var group = Group(await GetAdviceAsync(TenantId), "projection-assumptions");

        var text = Text(group);
        text.ShouldContain("Projection assumptions");
        text.ShouldContain("Version 1, the starting values that come with the platform");
        text.ShouldContain(StartingAssumptionsNotice);
        text.ShouldContain("Return a year, after fees and tax");
        Rows(group, "percentages").ShouldBe(
        [
            ["Inflation", "2 % a year"], ["Growth of what a customer adds each year", "3.5 % a year"],
            ["Return while a sum is spent", "2.5 % a year"]
        ]);
        Rows(group, "returns").ShouldBe(
        [
            ["Defensive", "1.5 %"], ["Conservative", "2.5 %"], ["Balanced", "3.5 %"], ["Growth", "4.5 %"], ["Aggressive", "5.5 %"]
        ]);
        text.ShouldNotContain("Earlier versions");
        Regex.IsMatch(group, $"<a[^>]*href=\"/tenants/{TenantId}/advice/projection-assumptions/new\"").ShouldBeTrue();
        text.ShouldContain("Write a new version");
    }

    /// <summary>BO-A17: the profiles of the list in its order, then the returns whose profile left it.</summary>
    [Test]
    public async Task TenantAdvice_OnWrittenAssumptions_ShowsTheProfilesOfTheList_AndWhatLeftIt()
    {
        var group = Group(await GetAdviceAsync(OwnAdviceTenantId), "projection-assumptions");

        var text = Text(group);
        text.ShouldContain("Version 3, written 2026-12-22 02:13 UTC");
        text.ShouldContain("Our investment committee's view.");
        text.ShouldNotContain("starting");
        Rows(group, "returns").ShouldBe(
        [
            ["Cash only", "No return: no projection can assume this profile"], ["Steady", "2 %"], ["Middle", "3.25 %"], ["Bold", "4 %"],
            ["Growth", "5 % No longer a risk profile of the firm"]
        ]);
        text.ShouldContain("Earlier versions:");
        AssumptionsLinks(group).ShouldBe(["2: Version 2", "1: Version 1"]);
    }

    [Test]
    public async Task TenantAdvice_AfterAWriteOfAssumptions_SaysWhichVersionIsTheFirmsNow()
    {
        const string sentence =
            "Version 3 is now the firm's projection assumptions. The projections of advice that was given are not changed.";

        var written = WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice?assumptions=3"));

        written.ShouldContain(sentence);
        written.ShouldNotContain("is now the firm's questionnaire");
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice?assumptions=2"))
            .ShouldNotContain("is now the firm's projection assumptions");
    }

    /// <summary>BO-A19.</summary>
    [Test]
    public async Task ProjectionAssumptionsVersion_ThatIsNotCurrent_SaysSo_AndHasNoAction()
    {
        var body = await GetAssumptionsAsync(OwnAdviceTenantId, "versions/1");

        var text = Text(body);
        text.ShouldContain("Version 1 of the projection assumptions of North Advisory");
        text.ShouldContain("This version is no longer the current one. The projections that used it still read by it.");
        text.ShouldContain("Version 1, the starting values that come with the platform");
        text.ShouldNotContain(StartingAssumptionsNotice);
        var page = Group(body, "projection-assumptions");
        page.ShouldNotContain("data-save=");
        page.ShouldNotContain("projection-assumptions/new");
    }

    [Test]
    public async Task ProjectionAssumptionsVersion_ThatIsCurrent_DoesNotSayItIsOver()
    {
        var written = Text(await GetAssumptionsAsync(OwnAdviceTenantId, "versions/3"));
        var starting = Text(await GetAssumptionsAsync(TenantId, "versions/1"));

        written.ShouldContain("Version 3 of the projection assumptions of North Advisory");
        written.ShouldNotContain("no longer the current one");
        starting.ShouldNotContain("no longer the current one");
        starting.ShouldContain(StartingAssumptionsNotice);
    }

    [Test]
    public async Task ProjectionAssumptionsVersion_ThatTheTenantDoesNotHave_ShowsTheFailure()
    {
        var body = await GetAssumptionsAsync(OwnAdviceTenantId, "versions/8");

        body.ShouldContain("Version not found.");
        body.ShouldNotContain("data-group=");
    }

    /// <summary>BO-A18.</summary>
    [Test]
    public async Task NewProjectionAssumptions_OpensWithTheCurrentVersion_ForTheProfilesOfToday()
    {
        var body = await GetAssumptionsAsync(OwnAdviceTenantId, "new");

        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{OwnAdviceTenantId}/advice\"[^>]*>North Advisory</a>").ShouldBeTrue();
        Regex.IsMatch(body, "<textarea[^>]*data-field=\"basis\"[^>]*>").ShouldBeTrue();
        body.ShouldContain("Our investment committee's view.");
        Field(body, "inflation").ShouldContain("value=\"2\"");
        Field(body, "contribution-growth").ShouldContain("value=\"3\"");
        Field(body, "spending-return").ShouldContain("value=\"2.5\"");
        Field(body, "return-0").ShouldNotContain("value=\"0");
        Field(body, "return-2").ShouldContain("value=\"3.25\"");
        var text = Text(body);
        text.ShouldContain("New version of the projection assumptions");
        text.ShouldContain("Where the firm takes its figures from");
        text.ShouldContain("A customer reads this under a projection.");
        Rows(body, "returns").Select(row => row[0]).ShouldBe(["Cash only", "Steady", "Middle", "Bold"]);
        text.ShouldContain("Not carried over, because the profile is no longer on the firm's list: Growth.");
        SaveButton(body, "version").ShouldNotContain(" disabled");
        text.ShouldNotContain("needs a change before this can be saved");
    }

    [Test]
    public async Task NewProjectionAssumptions_OfATenantNotFound_ShowsTheFailure_AndNoForm()
    {
        var body = await GetAssumptionsAsync(UnknownDueDiligenceTenantId, "new");

        body.ShouldContain("Tenant not found.");
        body.ShouldNotContain("data-field=");
    }

    private async Task<string> GetAssumptionsAsync(Guid tenantId, string page) =>
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{tenantId}/advice/projection-assumptions/{page}"));

    private static IEnumerable<string> AssumptionsLinks(string markup) =>
        Regex.Matches(markup, "<a[^>]*projection-assumptions/versions/(\\d+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline)
            .Select(match => $"{match.Groups[1].Value}: {Text(match.Groups[2].Value).Trim()}");

    private sealed partial class StubApi
    {
        public Task<ProjectionAssumptionsItem> GetProjectionAssumptionsAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(tenantId == OwnAdviceTenantId ? ProjectionAssumptionsDocuments.Written() : ProjectionAssumptionsDocuments.Starting());

        public Task<ProjectionAssumptionsItem> GetProjectionAssumptionsVersionAsync(
            Guid tenantId, int number, CancellationToken cancellationToken = default) => number switch
        {
            1 => Task.FromResult(ProjectionAssumptionsDocuments.Starting()),
            3 when tenantId == OwnAdviceTenantId => Task.FromResult(ProjectionAssumptionsDocuments.Written()),
            _ => throw new PlatformApiException(404, "Version not found.")
        };

        public Task WriteProjectionAssumptionsAsync(
            Guid tenantId, ProjectionAssumptionsInput assumptions, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
