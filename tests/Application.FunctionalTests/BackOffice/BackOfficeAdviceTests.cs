extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The page Advice of a Tenant, the page of a version of its risk questionnaire and the form of a new one
/// (docs/backoffice/back-office-advice.md BO-A1 to BO-A14).</summary>
public partial class BackOfficePageTests
{
    /// <summary>A Tenant with the setting on and a questionnaire of its own, version 3.</summary>
    private static readonly Guid OwnAdviceTenantId = Guid.Parse("adadadad-0000-0000-0000-000000000001");

    private const string ExampleNotice =
        "This firm still has the example questionnaire. It shows the shape. Nobody has tested whether it measures anything, and the firm should have its own.";

    /// <summary>BO-A1: the reads, and the heading with the Tenant's name as a link.</summary>
    [Test]
    public async Task TenantAdvice_OpensWithItsReads_AndTheHeading()
    {
        var reads = _api.TenantReads.Count;
        var questionnaires = _api.RiskQuestionnaireReads.Count;

        var body = await GetAdviceAsync(TenantId);

        _api.TenantReads.Skip(reads).ShouldContain(TenantId);
        _api.RiskQuestionnaireReads.Skip(questionnaires).ShouldContain((TenantId, null));
        body.ShouldContain(">Advice<");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}\"[^>]*>North Advisory</a>").ShouldBeTrue();
        Regex.Matches(body, "data-group=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ShouldBe(["assignments", "review-of-advice", "risk-questionnaire", "projection-assumptions", "disclosure"]);
        body.ShouldNotContain("is now the firm's questionnaire");
    }

    [Test]
    public async Task TenantAdvice_OfATenantNotFound_ShowsTheFailure_AndNoGroup()
    {
        var body = await GetAdviceAsync(UnknownDueDiligenceTenantId);

        body.ShouldContain("Tenant not found.");
        body.ShouldNotContain("data-group=");
    }

    /// <summary>BO-A2, BO-A3: the checkbox and the months of the item, with what the setting does.</summary>
    [Test]
    public async Task TenantAdvice_Assignments_FollowTheItem()
    {
        var starting = Group(await GetAdviceAsync(TenantId), "assignments");
        var own = Group(await GetAdviceAsync(OwnAdviceTenantId), "assignments");

        Field(starting, "needs-advice").ShouldNotContain(" checked");
        Field(starting, "advice-months").ShouldContain("value=\"12\"");
        Field(starting, "advice-months").ShouldContain("min=\"1\"");
        Field(starting, "advice-months").ShouldContain("max=\"120\"");
        Field(own, "needs-advice").ShouldContain(" checked");
        Field(own, "advice-months").ShouldContain("value=\"18\"");
        var text = Text(starting);
        text.ShouldContain("Assign a portfolio only on advice");
        text.ShouldContain("While this is on, a portfolio is assigned to an account only when the assignment names a recommendation for that account and that portfolio, from advice that is in force, was given within the months below, and was accepted by the customer. Assignments that exist are not touched, and no rebalance is stopped.");
        text.ShouldContain("Advice may be this many months old");
        SaveButton(starting, "assignments").ShouldNotContain(" disabled");
        starting.ShouldNotContain("assignments-confirm");
    }

    /// <summary>BO-A20: the two numbers and the five checkboxes of the item, an empty number for null, and the sentences.</summary>
    [Test]
    public async Task TenantAdvice_ReviewOfAdvice_FollowsTheItem()
    {
        string[] kinds = ["FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged", "PortfolioWeightsChanged", "AssignedWithoutAdvice"];

        var starting = Group(await GetAdviceAsync(TenantId), "review-of-advice");
        var own = Group(await GetAdviceAsync(OwnAdviceTenantId), "review-of-advice");

        Field(starting, "review-months").ShouldContain("value=\"12\"");
        Field(starting, "risk-profile-months").ShouldContain("value=\"36\"");
        foreach (var field in new[] { "review-months", "risk-profile-months" })
        {
            Field(starting, field).ShouldContain("min=\"1\"");
            Field(starting, field).ShouldContain("max=\"120\"");
        }

        kinds.Where(kind => Field(starting, $"review-kind-{kind}").Contains(" checked")).ShouldBe(kinds[..3]);
        Regex.IsMatch(Field(own, "review-months"), "value=\"[^\"]").ShouldBeFalse();
        Field(own, "risk-profile-months").ShouldContain("value=\"24\"");
        kinds.Where(kind => Field(own, $"review-kind-{kind}").Contains(" checked")).ShouldBe(["FactFindChanged", "AssignedWithoutAdvice"]);
        var text = Text(starting);
        foreach (var sentence in new[]
                 {
                     "Review of advice",
                     "When the people of the firm are told to look at advice again. Nothing here stops an assignment, a rebalance or an order.",
                     "Advice is due for review after this many months",
                     "A risk profile is asked again after this many months",
                     "The fact find was changed after the advice",
                     "The customer's risk profile is another one than the advice rests on",
                     "The firm changed which risk profiles a portfolio suits",
                     "The firm changed the target weights of a portfolio",
                     "An account follows a portfolio and names no advice",
                     "Two reasons are always raised: an assessment that advice rests on was withdrawn, and an account that follows advice which was replaced or withdrawn. These numbers are a start. Set them from the firm's own advice process."
                 })
        {
            text.ShouldContain(sentence);
        }

        SaveButton(starting, "review-of-advice").ShouldNotContain(" disabled");
        starting.ShouldNotContain("review-of-advice-confirm");
    }

    /// <summary>BO-A5, BO-A6: version 1 is the example, and says so.</summary>
    [Test]
    public async Task TenantAdvice_OnTheStartingQuestionnaire_ShowsTheExample_WithItsNotice()
    {
        var group = Group(await GetAdviceAsync(TenantId), "risk-questionnaire");

        var text = Text(group);
        text.ShouldContain("Version 1: Starting example, the example that comes with the platform");
        text.ShouldContain(ExampleNotice);
        text.ShouldContain("Risk profiles, from the least risk to the most");
        Rows(group, "profiles").Select(row => (row[0], row[2])).ShouldBe(
            [("Defensive", "0"), ("Conservative", "6"), ("Balanced", "12"), ("Growth", "18"), ("Aggressive", "24")]);
        Regex.Matches(group, "data-question=\"").Count.ShouldBe(10);
        text.ShouldContain("The lowest possible score is 0 and the highest is 28.");
        text.ShouldNotContain("Earlier versions");
        Regex.IsMatch(group, $"<a[^>]*href=\"/tenants/{TenantId}/advice/risk-questionnaire/new\"").ShouldBeTrue();
        text.ShouldContain("Write a new version");
    }

    /// <summary>BO-A5 to BO-A7: a written version with when it was written, its profiles, its questions with the kind in
    /// words, and the links to the earlier ones.</summary>
    [Test]
    public async Task TenantAdvice_OnAWrittenVersion_ShowsIt_WithoutTheNotice()
    {
        var group = Group(await GetAdviceAsync(OwnAdviceTenantId), "risk-questionnaire");

        var text = Text(group);
        text.ShouldContain("Version 3: Our own questions, written 2026-12-22 02:13 UTC");
        text.ShouldNotContain("example");
        Rows(group, "profiles").ShouldBe(
        [
            ["Cash only", "For money that is needed soon.", "Set by a person only"], ["Steady", "", "0"],
            ["Middle", "Some falls in value.", "5"], ["Bold", "Large falls in value.", "11"]
        ]);
        var first = Question(group, 1);
        Text(first).ShouldContain("1. When is the money needed?");
        Text(first).ShouldContain("Can lower the profile");
        Rows(first).ShouldBe([["Within a year", "—", "Cash only"], ["Within five years", "—", "Steady"], ["Later", "—", "None"]]);
        var second = Question(group, 2);
        Text(second).ShouldContain("2. How do you feel about a fall?");
        Text(second).ShouldContain("Counts towards the score");
        Rows(second).ShouldBe([["Bad", "0", "—"], ["Neither", "4", "—"], ["Fine", "9", "—"]]);
        text.ShouldContain("The lowest possible score is 1 and the highest is 15.");
        text.ShouldContain("Earlier versions:");
        VersionLinks(group).ShouldBe(["2: Version 2", "1: Version 1"]);
    }

    /// <summary>BO-A13: the page a Save returns to says which version is the firm's now, and only of the current one.</summary>
    [Test]
    public async Task TenantAdvice_AfterAWrite_SaysWhichVersionIsTheFirmsNow()
    {
        const string sentence = "Version 3 is now the firm's questionnaire. The assessments that exist are not changed.";

        WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice?written=3")).ShouldContain(sentence);
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice?written=2")).ShouldNotContain("is now the firm's questionnaire");
    }

    /// <summary>BO-A7: an earlier version, read only, that says it is no longer current. The notice of the example is of a
    /// firm that has it today, so an earlier version 1 does not carry it.</summary>
    [Test]
    public async Task RiskQuestionnaireVersion_ThatIsNotCurrent_SaysSo_AndHasNoAction()
    {
        var reads = _api.RiskQuestionnaireReads.Count;

        var body = WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice/risk-questionnaire/versions/1"));

        _api.RiskQuestionnaireReads.Skip(reads).ShouldContain((OwnAdviceTenantId, 1));
        var text = Text(body);
        text.ShouldContain("Version 1 of the risk questionnaire of North Advisory");
        text.ShouldContain("This version is no longer the current one. The assessments that answered it still read by it.");
        text.ShouldContain("Version 1: Starting example, the example that comes with the platform");
        text.ShouldNotContain(ExampleNotice);
        Rows(body, "profiles").Count.ShouldBe(5);
        var page = body[body.IndexOf("data-group=\"risk-questionnaire\"", StringComparison.Ordinal)..];
        page.ShouldNotContain("data-save=");
        page.ShouldNotContain("risk-questionnaire/new");
    }

    [Test]
    public async Task RiskQuestionnaireVersion_ThatIsCurrent_DoesNotSayItIsOver()
    {
        var written = Text(WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice/risk-questionnaire/versions/3")));
        var starting = Text(WebUtility.HtmlDecode(await GetAsync($"/tenants/{TenantId}/advice/risk-questionnaire/versions/1")));

        written.ShouldContain("Version 3 of the risk questionnaire of North Advisory");
        written.ShouldNotContain("no longer the current one");
        starting.ShouldNotContain("no longer the current one");
        starting.ShouldContain(ExampleNotice);
    }

    [Test]
    public async Task RiskQuestionnaireVersion_ThatTheTenantDoesNotHave_ShowsTheFailure()
    {
        var body = await GetAsync($"/tenants/{OwnAdviceTenantId}/advice/risk-questionnaire/versions/8");

        body.ShouldContain("Version not found.");
        body.ShouldNotContain("data-group=");
    }

    /// <summary>BO-A8: the form opens with the content of the current version and an empty name.</summary>
    [Test]
    public async Task NewRiskQuestionnaire_OpensWithTheCurrentVersion_AndAnEmptyName()
    {
        var body = WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice/risk-questionnaire/new"));

        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{OwnAdviceTenantId}/advice\"[^>]*>North Advisory</a>").ShouldBeTrue();
        Field(body, "name").ShouldNotContain("value=\"Our own questions\"");
        Field(body, "name").ShouldContain("maxlength=\"100\"");
        Field(body, "profile-name-0").ShouldContain("value=\"Cash only\"");
        Field(body, "profile-name-3").ShouldContain("value=\"Bold\"");
        Field(body, "profile-score-3").ShouldContain("value=\"11\"");
        Action(body, "up-profile-0").ShouldContain(" disabled");
        Action(body, "down-profile-3").ShouldContain(" disabled");
        Action(body, "remove-profile-0").ShouldNotContain(" disabled");
        Regex.Matches(body, "data-question=\"").Count.ShouldBe(4);
        Field(body, "answer-score-1-2").ShouldContain("value=\"9\"");
        Field(body, "answer-score-1-2").ShouldContain("max=\"100\"");
        body.ShouldNotContain("answer-score-0-0");
        body.ShouldContain("answer-ceiling-0-0");
        body.ShouldNotContain("answer-ceiling-1-0");
        var text = Text(body);
        text.ShouldContain("The first profile that has a score starts at 0, and the scores rise down the list.");
        text.ShouldContain("The platform adds up the scores of the answers. An answer with a ceiling can only lower the profile; it never adds to the score.");
        text.ShouldContain("Set by a person only");
        SaveButton(body, "version").ShouldNotContain(" disabled");
        text.ShouldNotContain("Give this version a name.");
    }

    /// <summary>BO-A11: the panel has a select per question and says what it is; with no answer it gives no outcome.</summary>
    [Test]
    public async Task NewRiskQuestionnaire_HasThePanelToTryAnswers()
    {
        var body = WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice/risk-questionnaire/new"));

        body.ShouldContain("data-part=\"try-answers\"");
        var panel = body[body.IndexOf("data-part=\"try-answers\"", StringComparison.Ordinal)..];
        Regex.Matches(panel, "data-field=\"try-\\d+\"").Count.ShouldBe(4);
        var text = Text(panel);
        text.ShouldContain("Try answers");
        foreach (var question in new[] { "1. When is the money needed?", "2. How do you feel about a fall?", "3. What did you do in the last one?", "4. Do you live on this money?" })
            text.ShouldContain(question);
        text.ShouldContain("Answer every question to see what the answers give.");
        text.ShouldContain("Worked out here, for the questions as you have them now. The platform works it out again when an adviser records an assessment.");
        text.ShouldNotContain("Worked-out profile");
    }

    [Test]
    public async Task NewRiskQuestionnaire_OfATenantNotFound_ShowsTheFailure_AndNoForm()
    {
        var body = await GetAsync($"/tenants/{UnknownDueDiligenceTenantId}/advice/risk-questionnaire/new");

        body.ShouldContain("Tenant not found.");
        body.ShouldNotContain("data-field=");
    }

    /// <summary>BO-A14: the button beside "Due diligence", and the sentence under the new tenant form.</summary>
    [Test]
    public async Task TenantDetail_HasTheButtonAdvice_AndTenantNewItsSentence()
    {
        var detail = await GetAsync($"/tenants/{TenantId}");
        var created = Text(WebUtility.HtmlDecode(await GetAsync("/tenants/new")));

        var dueDiligence = detail.IndexOf($"href=\"/tenants/{TenantId}/due-diligence\"", StringComparison.Ordinal);
        var advice = detail.IndexOf($"href=\"/tenants/{TenantId}/advice\"", StringComparison.Ordinal);
        dueDiligence.ShouldBeGreaterThan(0);
        advice.ShouldBeGreaterThan(dueDiligence);
        Regex.Matches(detail[dueDiligence..advice], "<a ").Count.ShouldBe(1);
        created.ShouldContain("A new tenant starts with the example risk questionnaire and with assignments that need no advice. Both are changed on its Advice page.");
    }

    private async Task<string> GetAdviceAsync(Guid tenantId) =>
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{tenantId}/advice"));

    /// <summary>Each link to a version: the number it leads to and the words it has.</summary>
    private static IEnumerable<string> VersionLinks(string markup) =>
        Regex.Matches(markup, "<a[^>]*risk-questionnaire/versions/(\\d+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline)
            .Select(match => $"{match.Groups[1].Value}: {Text(match.Groups[2].Value).Trim()}");

    /// <summary>The markup of one question of a questionnaire that is read only.</summary>
    private static string Question(string markup, int number) =>
        Section(markup, $"data-question=\"{number}\"", $"data-question=\"{number + 1}\"");

    private static List<string[]> Rows(string markup, string part) =>
        Rows(Section(markup, $"data-part=\"{part}\"", "</table>"));

    /// <summary>The text of each cell of each row of the body of the first table.</summary>
    private static List<string[]> Rows(string markup)
    {
        var body = Section(markup, "<tbody", "</tbody>");
        return Regex.Matches(body, "<tr[^>]*>(.*?)</tr>", RegexOptions.Singleline)
            .Select(row => Regex.Matches(row.Groups[1].Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
                .Select(cell => Text(cell.Groups[1].Value).Trim())
                .ToArray())
            .ToList();
    }

    private static TenantItem WithAdvice(TenantItem item) =>
        item with
        {
            Advice = item.Id == OwnAdviceTenantId ? new AdviceSettingsItem(true, 18) : new AdviceSettingsItem(false, 12),
            AdviceReview = item.Id == OwnAdviceTenantId
                ? new AdviceReviewSettingsItem(null, 24, ["FactFindChanged", "AssignedWithoutAdvice"])
                : new AdviceReviewSettingsItem(12, 36, ["FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged"]),
            Disclosure = new DisclosureSettingsItem(item.Id == OwnAdviceTenantId)
        };

    private sealed partial class StubApi
    {
        /// <summary>Each read of a questionnaire, with the number asked for or null for the current one.</summary>
        public List<(Guid TenantId, int? Number)> RiskQuestionnaireReads { get; } = [];

        public Task<RiskQuestionnaireItem> GetRiskQuestionnaireAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            RiskQuestionnaireReads.Add((tenantId, null));
            return Task.FromResult(tenantId == OwnAdviceTenantId ? RiskQuestionnaireDocuments.Written() : RiskQuestionnaireDocuments.Starting());
        }

        public Task<RiskQuestionnaireItem> GetRiskQuestionnaireVersionAsync(Guid tenantId, int number, CancellationToken cancellationToken = default)
        {
            RiskQuestionnaireReads.Add((tenantId, number));
            return number switch
            {
                1 => Task.FromResult(RiskQuestionnaireDocuments.Starting()),
                3 when tenantId == OwnAdviceTenantId => Task.FromResult(RiskQuestionnaireDocuments.Written()),
                _ => throw new PlatformApiException(404, "Version not found.")
            };
        }

        public Task WriteRiskQuestionnaireAsync(Guid tenantId, RiskQuestionnaireInput questionnaire, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<PortfolioItem>> ListPortfoliosAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PortfolioItem>>([]);

        public Task UpdateTenantAdviceAsync(
            Guid id, string name, string rowVersion, AdviceSettingsItem advice, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateTenantAdviceReviewAsync(
            Guid id, string name, string rowVersion, AdviceReviewSettingsItem adviceReview, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
