extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The group Disclosure of the page Advice, the page of a version of a disclosure statement and the form of a new one
/// (docs/backoffice/back-office-disclosure.md BO-DS1 to BO-DS18).</summary>
public partial class BackOfficePageTests
{
    /// <summary>A Tenant with one version of its disclosure statement and no advisory fee schedule. <see cref="OwnAdviceTenantId"/>
    /// has three versions, and every other Tenant none.</summary>
    private static readonly Guid OneDisclosureVersionTenantId = Guid.Parse("adadadad-0000-0000-0000-000000000002");

    private const string NoStatement =
        "This firm has no disclosure statement. The platform writes none: the words are the firm's own. Until a version is written, the people of the firm have nothing to record as given.";

    private const string FirstStage = "Given when the nature and scope of the advice is known";

    private const string SecondStage = "Given with the advice";

    private const string NoSectionText = "No text. The firm states nothing here.";

    /// <summary>BO-DS1, BO-DS18: one read more than before, and the group under the projection assumptions.</summary>
    [Test]
    public async Task TenantAdvice_ReadsTheDisclosureStatementOnce_AndShowsItsGroupLast()
    {
        var reads = _api.DisclosureStatementReads.Count;

        var body = await GetAdviceAsync(OwnAdviceTenantId);

        _api.DisclosureStatementReads.Skip(reads).ShouldBe([(OwnAdviceTenantId, null)]);
        Regex.Matches(body, "data-group=\"([^\"]+)\"").Last().Groups[1].Value.ShouldBe("disclosure");
        Text(Group(body, "disclosure")).ShouldContain("Disclosure");
    }

    /// <summary>BO-DS2: the version, and the seven sections in their order under the two headings of their stages.</summary>
    [Test]
    public async Task TenantAdvice_ShowsTheDisclosureStatement_SectionBySection()
    {
        var group = Group(await GetAdviceAsync(OwnAdviceTenantId), "disclosure");

        var text = Text(group);
        text.ShouldContain("Version 3, written 2027-03-10 02:15 UTC");
        text.ShouldNotContain("What this version changed:");
        DisclosureSections(group).ShouldBe(["Products", "Limits", "Reliability", "Fees", "Conflicts", "Complaints", "Duties"]);
        InOrder(text, FirstStage, "Products and providers", "Limits of the advice", "Reliability events of the firm", "Fees",
            "Conflicts of interest and incentives", SecondStage, "Complaints and dispute resolution", "Duties");

        var products = DisclosureSection(group, "Products");
        products.ShouldContain(DisclosureStatementDocuments.Products);
        products.ShouldContain("white-space: pre-line");
        Text(products).ShouldContain("Last changed materially in version 1");
        Text(DisclosureSection(group, "Fees")).ShouldContain("Last changed materially in version 2");
        var reliability = Text(DisclosureSection(group, "Reliability"));
        reliability.ShouldContain(NoSectionText);
        reliability.ShouldNotContain("Last changed materially");
        // Grey, and not the second colour of the theme, which is pink: a section with no text is no fault.
        DisclosureSection(group, "Reliability").ShouldContain("mud-text-secondary");
        DisclosureSection(group, "Reliability").ShouldNotContain("mud-secondary-text");
        text.ShouldNotContain("Changed materially in this version");
    }

    /// <summary>BO-DS3.</summary>
    [Test]
    public async Task TenantAdvice_WithNoDisclosureStatement_SaysSo_AndOffersToWriteOne()
    {
        var group = Group(await GetAdviceAsync(TenantId), "disclosure");

        Text(group).ShouldContain(NoStatement);
        DisclosureSections(group).ShouldBeEmpty();
        group.ShouldNotContain("data-part=\"disclosure-versions\"");
        Text(group).ShouldNotContain("Advisory fee schedules today");
        Text(group).ShouldNotContain("Version 0");
        Text(group).ShouldContain("Write a new version");
        Regex.IsMatch(group, $"<a[^>]*href=\"/tenants/{TenantId}/advice/disclosure-statement/new\"").ShouldBeTrue();
    }

    /// <summary>BO-DS4: the fee schedules of the read under the text of the fees, and nowhere else.</summary>
    [Test]
    public async Task TenantAdvice_ShowsTheAdvisoryFeeSchedulesOfToday_UnderTheFees()
    {
        const string readNote =
            "The rates are read from the firm's fee schedules and are never typed here. Every read of this section shows the rates of its day beside it.";

        var three = Group(await GetAdviceAsync(OwnAdviceTenantId), "disclosure");
        var one = Group(await GetAdviceAsync(OneDisclosureVersionTenantId), "disclosure");

        var fees = DisclosureSection(three, "Fees");
        InOrder(Text(fees), "Advisory fee schedules today", "NZD, from 2026-01-18", "USD, from 2026-07-01", readNote);
        Rows(fees, "disclosure-rates-NZD").ShouldBe([["0", "1 %"], ["500,000", "0.75 %"]]);
        Rows(fees, "disclosure-rates-USD").ShouldBe([["0", "1.25 %"]]);
        Text(DisclosureSection(three, "Conflicts")).ShouldNotContain("fee schedules");
        var none = Text(DisclosureSection(one, "Fees"));
        none.ShouldContain("The firm has no advisory fee schedule today.");
        none.ShouldContain(readNote);
    }

    /// <summary>BO-DS5.</summary>
    [Test]
    public async Task TenantAdvice_ListsEveryVersionOfTheStatement_TheLatestFirst()
    {
        var three = Group(await GetAdviceAsync(OwnAdviceTenantId), "disclosure");
        var one = Group(await GetAdviceAsync(OneDisclosureVersionTenantId), "disclosure");

        Rows(three, "disclosure-versions").ShouldBe(
        [
            ["Version 3", "2027-03-10 02:15 UTC", "Nothing", "—"],
            ["Version 2", "2027-03-10 01:50 UTC", "Fees", DisclosureStatementDocuments.FeesNote],
            [
                "Version 1", "2026-12-21 03:00 UTC",
                "Products and providers, Limits of the advice, Fees, Conflicts of interest and incentives, Complaints and dispute resolution, Duties", "—"
            ]
        ]);
        DisclosureLinks(three).ShouldBe(["3: Version 3", "2: Version 2", "1: Version 1"]);
        // The number of a version and the minute it was written are each read on one line.
        Regex.Matches(three, "<td style=\"white-space: nowrap;\">").Count.ShouldBe(6);
        DisclosureLinks(one).ShouldBe(["1: Version 1"]);
    }

    /// <summary>BO-DS9: an earlier version, read only.</summary>
    [Test]
    public async Task DisclosureStatementVersion_ThatIsNotCurrent_SaysSo_AndWhatItChanged_WithNoRatesAndNoAction()
    {
        var reads = _api.DisclosureStatementReads.Count;

        var body = await GetDisclosureAsync(OwnAdviceTenantId, "versions/2");

        _api.DisclosureStatementReads.Skip(reads).ShouldBe([(OwnAdviceTenantId, 2), (OwnAdviceTenantId, null)], ignoreOrder: true);
        var text = Text(body);
        text.ShouldContain("Version 2 of the disclosure statement of North Advisory");
        text.ShouldContain("This version is no longer the current one. The disclosure lines that name it still read by it.");
        text.ShouldContain("Version 2, written 2027-03-10 01:50 UTC");
        text.ShouldContain($"What this version changed: {DisclosureStatementDocuments.FeesNote}");
        var page = Group(body, "disclosure");
        DisclosureSections(page).Count.ShouldBe(7);
        Text(DisclosureSection(page, "Fees")).ShouldContain("Changed materially in this version");
        Text(DisclosureSection(page, "Products")).ShouldNotContain("Changed materially in this version");
        Text(DisclosureSection(page, "Reliability")).ShouldNotContain("Changed materially in this version");
        Text(page).ShouldNotContain("fee schedule");
        page.ShouldNotContain("data-save=");
        page.ShouldNotContain("disclosure-statement/new");
    }

    [Test]
    public async Task DisclosureStatementVersion_ThatIsCurrent_DoesNotSayItIsOver()
    {
        var text = Text(await GetDisclosureAsync(OwnAdviceTenantId, "versions/3"));

        text.ShouldContain("Version 3 of the disclosure statement of North Advisory");
        text.ShouldNotContain("no longer the current one");
        text.ShouldNotContain("Changed materially in this version");
        text.ShouldNotContain("fee schedule");
    }

    [Test]
    public async Task DisclosureStatementVersion_ThatTheTenantDoesNotHave_ShowsTheFailure()
    {
        var body = await GetDisclosureAsync(OwnAdviceTenantId, "versions/8");

        body.ShouldContain("Version not found.");
        body.ShouldNotContain("data-group=");
    }

    /// <summary>BO-DS1, BO-DS3, BO-DS6: the setting under the statement, for a firm with none too.</summary>
    [Test]
    public async Task TenantAdvice_ShowsTheDisclosureSetting_FromTheItem_UnderTheStatement()
    {
        var starting = Group(await GetAdviceAsync(TenantId), "disclosure");
        var own = Group(await GetAdviceAsync(OwnAdviceTenantId), "disclosure");

        Field(starting, "advice-needs-disclosure").ShouldNotContain(" checked");
        Field(own, "advice-needs-disclosure").ShouldContain(" checked");
        InOrder(Text(starting), "Write a new version", "Give advice only after disclosure");
        InOrder(Text(own), "Versions", "Write a new version", "Give advice only after disclosure",
            "While this is on, an advice record is given only when the customer was given, on or before the day of the advice, every section of the first stage that has a text and the statement about their adviser, and none of them has changed materially since. Advice records that were given are not touched. Nothing else is stopped: not an assignment, a rebalance or an order. The sections given with the advice and an acknowledgement are not asked for.");
        SaveButton(starting, "disclosure").ShouldNotContain(" disabled");
        starting.ShouldNotContain("disclosure-confirm");
        Text(starting).ShouldNotContain("Turn this on for");
    }

    /// <summary>BO-DS10, BO-DS11: the form opens with the texts of the current version and nothing ticked, each section with its name
    /// and its line.</summary>
    [Test]
    public async Task DisclosureStatementNew_OpensWithTheTextsOfTheCurrentVersion()
    {
        var reads = _api.DisclosureStatementReads.Count;

        var body = await GetDisclosureAsync(OwnAdviceTenantId, "new");

        _api.DisclosureStatementReads.Skip(reads).ShouldBe([(OwnAdviceTenantId, null)]);
        var text = Text(body);
        InOrder(text, "New version of the disclosure statement", "North Advisory",
            "These are the firm's own words, and a customer reads them as they are written here. The platform does not check what a text says. The line under each section says what the section is for, as the platform reads the regulations. It is no advice about what a firm must write.",
            FirstStage,
            "Products and providers", "The types of financial advice products the firm gives advice about. When it advises on the products of particular providers only: that it does, and who they are.",
            "Limits of the advice", "The material limits or restrictions on the nature and scope of the advice.",
            "Reliability events of the firm", "Each reliability event that happened to the firm, with its date. Leave it empty when the firm states none.",
            "Fees", "The fees, expenses and other amounts a customer will or may pay for the advice: when, how much or how it is worked out, the terms of payment, and that acting on the advice will or may cost fees. Do not type the advisory fee rates: they are read from the fee schedules.",
            "Conflicts of interest and incentives", "Each conflict of interest and the steps taken to manage it. Each commission or other incentive: when it is given, by whom and to whom, its amount or value, and the steps taken.",
            SecondStage,
            "Complaints and dispute resolution", "How to complain, an overview of the firm's complaints process, and its dispute resolution scheme with its name, its contact details and that it is free and independent.",
            "Duties", "The duties that bind the firm and the people who advise for it.",
            "What this version changes", "In words that a person of the firm could say to a customer. An adviser sees it beside each section that reads as changed.");
        DisclosureSections(body).ShouldBe(["Products", "Limits", "Reliability", "Fees", "Conflicts", "Complaints", "Duties"]);
        TextArea(body, "text-Products").ShouldBe(DisclosureStatementDocuments.Products);
        TextArea(body, "text-Fees").ShouldBe(DisclosureStatementDocuments.NewFees);
        TextArea(body, "text-Reliability").ShouldBeEmpty();
        TextArea(body, "change-note").ShouldBeEmpty();
        foreach (var section in DisclosureSections(body))
        {
            var checkbox = Field(body, $"material-{section}");
            checkbox.ShouldNotContain(" checked");
            checkbox.Contains(" disabled").ShouldBe(section == "Reliability", section);
        }

        Regex.Count(text, "Tick a section when a customer who was given it before should be given it again.").ShouldBe(1);
        Text(DisclosureSection(body, "Products")).ShouldContain("when what the text points at has changed, such as the fee schedule.");
        Text(DisclosureSection(body, "Reliability")).ShouldContain("4,000 characters left");
        text.ShouldContain("1,000 characters left");
        text.ShouldNotContain("A first text always counts as a change.");
        text.ShouldNotContain("Nothing is changed.");
    }

    [Test]
    public async Task DisclosureStatementNew_ForAFirmWithNone_OpensEmpty()
    {
        var body = await GetDisclosureAsync(TenantId, "new");

        foreach (var section in new[] { "Products", "Limits", "Reliability", "Fees", "Conflicts", "Complaints", "Duties" })
        {
            TextArea(body, $"text-{section}").ShouldBeEmpty();
            Field(body, $"material-{section}").ShouldContain(" disabled");
        }
    }

    [Test]
    public async Task DisclosureStatementNew_OfATenantNotFound_ShowsTheFailure()
    {
        var body = await GetDisclosureAsync(UnknownDueDiligenceTenantId, "new");

        body.ShouldContain("Tenant not found.");
        body.ShouldNotContain("data-field=");
    }

    private static string TextArea(string markup, string field)
    {
        var match = Regex.Match(markup, $"<textarea[^>]*data-field=\"{field}\"[^>]*>(.*?)</textarea>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"no text area {field}");
        return match.Groups[1].Value;
    }

    /// <summary>BO-DS14: where the form returns to after a 204, for the version that is the current one.</summary>
    [Test]
    public async Task TenantAdvice_AfterTheWrite_SaysWhichVersionIsNowTheStatement()
    {
        const string sentence = "Version 3 is now the firm's disclosure statement. No disclosure line is changed.";

        WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice?disclosure=3")).ShouldContain(sentence);
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{OwnAdviceTenantId}/advice?disclosure=2")).ShouldNotContain("is now the firm's disclosure statement");
        (await GetAdviceAsync(OwnAdviceTenantId)).ShouldNotContain("is now the firm's disclosure statement");
    }

    /// <summary>BO-DS13: the step is shown only after Save, and a page that was just opened writes nothing.</summary>
    [Test]
    public async Task DisclosureStatementNew_OpensWithoutTheStep_AndWritesNothing()
    {
        var writes = _api.DisclosureStatementWrites.Count;

        var body = await GetDisclosureAsync(OwnAdviceTenantId, "new");

        SaveButton(body, "check").ShouldNotContain(" disabled");
        body.ShouldNotContain("data-part=\"step\"");
        body.ShouldNotContain("Save this version");
        _api.DisclosureStatementWrites.Count.ShouldBe(writes);
    }

    private async Task<string> GetDisclosureAsync(Guid tenantId, string page) =>
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{tenantId}/advice/disclosure-statement/{page}"));

    /// <summary>The names of the sections in the order they are drawn.</summary>
    private static List<string> DisclosureSections(string markup) =>
        Regex.Matches(markup, "data-section=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToList();

    /// <summary>The markup of one section, up to the next one or the list of versions.</summary>
    private static string DisclosureSection(string markup, string section)
    {
        var start = markup.IndexOf($"data-section=\"{section}\"", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no section {section}");
        var end = Regex.Match(markup[(start + 1)..], "data-section=|data-stage=|data-part=\"disclosure-versions\"");
        return end.Success ? markup.Substring(start, end.Index + 1) : markup[start..];
    }

    private static IEnumerable<string> DisclosureLinks(string markup) =>
        Regex.Matches(markup, "<a[^>]*disclosure-statement/versions/(\\d+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline)
            .Select(match => $"{match.Groups[1].Value}: {Text(match.Groups[2].Value).Trim()}");

    private static void InOrder(string text, params string[] parts)
    {
        var from = 0;
        foreach (var part in parts)
        {
            var at = text.IndexOf(part, from, StringComparison.Ordinal);
            at.ShouldBeGreaterThanOrEqualTo(0, $"'{part}' is not in its place");
            from = at + part.Length;
        }
    }

    private sealed partial class StubApi
    {
        /// <summary>Each read of a disclosure statement, with the number asked for or null for the current one.</summary>
        public List<(Guid TenantId, int? Number)> DisclosureStatementReads { get; } = [];

        public Task<DisclosureStatementItem> GetDisclosureStatementAsync(Guid tenantId, CancellationToken cancellationToken = default)
        {
            DisclosureStatementReads.Add((tenantId, null));
            return Task.FromResult(
                tenantId == OwnAdviceTenantId ? DisclosureStatementDocuments.Third()
                : tenantId == OneDisclosureVersionTenantId ? DisclosureStatementDocuments.First()
                : DisclosureStatementDocuments.None());
        }

        public Task<DisclosureStatementItem> GetDisclosureStatementVersionAsync(
            Guid tenantId, int number, CancellationToken cancellationToken = default)
        {
            DisclosureStatementReads.Add((tenantId, number));
            return tenantId == OwnAdviceTenantId && number is >= 1 and <= 3
                ? Task.FromResult(DisclosureStatementDocuments.Version(number))
                : throw new PlatformApiException(404, "Version not found.");
        }

        public List<(Guid TenantId, DisclosureStatementInput Statement)> DisclosureStatementWrites { get; } = [];

        public Task WriteDisclosureStatementAsync(
            Guid tenantId, DisclosureStatementInput statement, CancellationToken cancellationToken = default)
        {
            DisclosureStatementWrites.Add((tenantId, statement));
            return Task.CompletedTask;
        }

        public Task UpdateTenantDisclosureAsync(
            Guid id, string name, string rowVersion, DisclosureSettingsItem disclosure, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
