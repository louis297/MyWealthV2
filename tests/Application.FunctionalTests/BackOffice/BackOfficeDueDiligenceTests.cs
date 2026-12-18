extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The due diligence settings of a Tenant and the providers page (docs/backoffice/back-office-due-diligence.md
/// BO-D1 to BO-D20).</summary>
public partial class BackOfficePageTests
{
    private static readonly DateTimeOffset ProviderAnsweredAt = new(2026, 12, 18, 2, 13, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ProviderFailedAt = new(2026, 12, 18, 2, 14, 0, TimeSpan.Zero);

    /// <summary>BO-D18: both lists with Name, Adapter, Country and Checks in their three states.</summary>
    [Test]
    public async Task DueDiligenceProviders_ListsTheScreeningAndTheIdentityCheckConnections()
    {
        _api.ScreeningConnections =
        [
            new ScreeningConnectionItem("simulator", "Simulator", "NZ", "New Zealand", new ProviderChecksItem(ProviderAnsweredAt, null, null)),
            new ScreeningConnectionItem("unused", "Simulator", "XK", null, null)
        ];
        _api.IdentityCheckConnections =
        [
            new IdentityCheckConnectionItem("verifier", "Simulator", "AU", "Australia",
                new ProviderChecksItem(ProviderAnsweredAt, ProviderFailedAt, "Unauthorized"))
        ];
        try
        {
            var body = WebUtility.HtmlDecode(await GetAsync("/due-diligence-providers"));

            body.ShouldContain(">Due diligence providers<");
            body.ShouldContain("Configured connections to screening providers and to identity check providers. A tenant names one of each, or none, in its due diligence settings.");
            var screening = Section(body, ">Screening<", ">Identity checks<");
            foreach (var column in new[] { ">Name<", ">Adapter<", ">Country<", ">Checks<" })
                screening.ShouldContain(column);
            screening.ShouldContain("Where the provider holds what it is sent");
            screening.ShouldContain(">simulator<");
            screening.ShouldContain(">New Zealand (NZ)<");
            screening.ShouldContain(">Last answered 2026-12-18 02:13 UTC<");
            screening.ShouldContain(">unused<");
            screening.ShouldContain(">XK<");
            screening.ShouldContain(">No check sent yet<");
            var identityChecks = body[body.IndexOf(">Identity checks<", StringComparison.Ordinal)..];
            identityChecks.ShouldContain(">verifier<");
            identityChecks.ShouldContain(">Australia (AU)<");
            identityChecks.ShouldContain(">Failing since 2026-12-18 02:14 UTC: Provider refused the key<");
            body.ShouldNotContain("No screening connection is configured.");
            body.ShouldNotContain("No identity check connection is configured.");
        }
        finally
        {
            _api.ScreeningConnections = [];
            _api.IdentityCheckConnections = [];
        }
    }

    /// <summary>BO-D19: with no connection of a kind, its section says so in place of the table.</summary>
    [Test]
    public async Task DueDiligenceProviders_WithNoConnection_SaysSoForEachKind()
    {
        var body = WebUtility.HtmlDecode(await GetAsync("/due-diligence-providers"));

        body.ShouldContain(">Screening<");
        body.ShouldContain(">Identity checks<");
        body.ShouldContain("No screening connection is configured. No firm can use a screening provider; people of a firm record their own searches.");
        body.ShouldContain("No identity check connection is configured. No firm can ask for an identity check on the platform.");
        body.ShouldNotContain(">Adapter<");
    }

    /// <summary>BO-D20: the nav item "Due diligence providers" under "Custodian".</summary>
    [Test]
    public async Task Nav_HasDueDiligenceProviders_UnderCustodian()
    {
        var body = await GetAsync("/due-diligence-providers");

        var custodian = body.IndexOf("href=\"/custodian\"", StringComparison.Ordinal);
        var providers = body.IndexOf("href=\"/due-diligence-providers\"", StringComparison.Ordinal);
        var tenantAdmins = body.IndexOf("href=\"/tenant-admins\"", StringComparison.Ordinal);
        custodian.ShouldBeGreaterThan(0);
        providers.ShouldBeGreaterThan(custodian);
        tenantAdmins.ShouldBeGreaterThan(providers);
        body[providers..tenantAdmins].ShouldContain("Due diligence providers");
    }

    private static readonly Guid OwnSettingsTenantId = Guid.Parse("d0d0d0d0-0000-0000-0000-000000000001");
    private static readonly Guid GoneConnectionTenantId = Guid.Parse("d0d0d0d0-0000-0000-0000-000000000002");
    private static readonly Guid UnknownDueDiligenceTenantId = Guid.Parse("d0d0d0d0-0000-0000-0000-000000000003");

    private static readonly ScreeningConnectionItem SimulatorScreening = new("simulator", "Simulator", "NZ", "New Zealand", null);
    private static readonly IdentityCheckConnectionItem SimulatorIdentityChecks = new("simulator", "Simulator", "NZ", "New Zealand", null);

    /// <summary>BO-D1: the page opens with its three reads, the heading with the Tenant's name as a link, the line about
    /// who decides and the link to the providers.</summary>
    [Test]
    public async Task TenantDueDiligence_OpensWithItsThreeReads_AndTheHeading()
    {
        var reads = _api.TenantReads.Count;
        var screeningReads = _api.ScreeningConnectionReads;
        var identityReads = _api.IdentityCheckConnectionReads;

        var body = await GetDueDiligenceAsync(TenantId);

        _api.TenantReads.Skip(reads).ShouldContain(TenantId);
        _api.ScreeningConnectionReads.ShouldBeGreaterThan(screeningReads);
        _api.IdentityCheckConnectionReads.ShouldBeGreaterThan(identityReads);
        body.ShouldContain(">Due diligence settings<");
        Regex.IsMatch(body, $"<a[^>]*href=\"/tenants/{TenantId}\"[^>]*>North Advisory</a>").ShouldBeTrue();
        Text(body).ShouldContain("Who decides on due diligence in this firm is set on the tenant page, under Compliance.");
        Regex.IsMatch(body, "<a[^>]*href=\"/due-diligence-providers\"[^>]*>Providers</a>").ShouldBeTrue();
    }

    [Test]
    public async Task TenantDueDiligence_OfATenantNotFound_ShowsTheFailure_AndNoGroup()
    {
        var body = await GetDueDiligenceAsync(UnknownDueDiligenceTenantId);

        body.ShouldContain("Tenant not found.");
        body.ShouldNotContain("data-group=");
    }

    /// <summary>BO-D10, BO-D11: a Tenant on the starting values with a provider on the host: "None" is chosen and the
    /// two notices of "None" are shown.</summary>
    [Test]
    public async Task TenantDueDiligence_ScreeningOnTheStartingValues_ChoosesNone_WithItsNotices()
    {
        _api.ScreeningConnections = [SimulatorScreening];
        _api.IdentityCheckConnections = [SimulatorIdentityChecks];
        try
        {
            var screening = Group(await GetDueDiligenceAsync(TenantId), "screening");

            screening.ShouldContain(">Screening<");
            Field(screening, "screening-connection").ShouldContain("value=\"None\"");
            Field(screening, "approval-waits").ShouldContain(" checked");
            Field(screening, "repeat-days").ShouldContain("value=\"30\"");
            Field(screening, "repeat-days").ShouldContain("min=\"1\"");
            Field(screening, "repeat-days").ShouldContain("max=\"366\"");
            var text = Text(screening);
            text.ShouldContain("Screening provider");
            text.ShouldContain("An approval waits for a screening");
            text.ShouldContain("Screen approved customers again every (days)");
            text.ShouldContain("With no provider, a record is approved only after a person of the firm has recorded a search of their own for every person on it.");
            text.ShouldContain("With no provider nobody is screened again.");
            text.ShouldNotContain("Holds what it is sent in");
            text.ShouldNotContain("No screening connection is configured on this host.");
            SaveButton(screening, "screening").ShouldNotContain(" disabled");
        }
        finally
        {
            _api.ScreeningConnections = [];
            _api.IdentityCheckConnections = [];
        }
    }

    /// <summary>BO-D10, BO-D13: a Tenant with its own providers: each is chosen with its country line and no notice.</summary>
    [Test]
    public async Task TenantDueDiligence_WithItsOwnProviders_ChoosesThem_WithTheirCountry()
    {
        _api.ScreeningConnections = [SimulatorScreening];
        _api.IdentityCheckConnections = [SimulatorIdentityChecks];
        try
        {
            var body = await GetDueDiligenceAsync(OwnSettingsTenantId);
            var screening = Group(body, "screening");
            var identityChecks = Group(body, "identity-checks");

            Field(screening, "screening-connection").ShouldContain("value=\"simulator\"");
            Field(screening, "approval-waits").ShouldNotContain(" checked");
            Field(screening, "repeat-days").ShouldNotContain("value=");
            Text(screening).ShouldContain("Holds what it is sent in New Zealand (NZ).");
            Text(screening).ShouldNotContain("With no provider, a record is approved only after");
            Text(screening).ShouldNotContain("With no provider nobody is screened again.");
            identityChecks.ShouldContain(">Identity checks<");
            Text(identityChecks).ShouldContain("Identity check provider");
            Field(identityChecks, "identity-check-connection").ShouldContain("value=\"simulator\"");
            Text(identityChecks).ShouldContain("Holds what it is sent in New Zealand (NZ).");
            SaveButton(identityChecks, "identity-checks").ShouldNotContain(" disabled");
        }
        finally
        {
            _api.ScreeningConnections = [];
            _api.IdentityCheckConnections = [];
        }
    }

    /// <summary>BO-D12: a connection of the item that the host does not configure is chosen, with its notice.</summary>
    [Test]
    public async Task TenantDueDiligence_WithAConnectionNotConfigured_ChoosesIt_WithItsNotice()
    {
        _api.ScreeningConnections = [SimulatorScreening];
        _api.IdentityCheckConnections = [SimulatorIdentityChecks];
        try
        {
            var body = await GetDueDiligenceAsync(GoneConnectionTenantId);
            var screening = Group(body, "screening");
            var identityChecks = Group(body, "identity-checks");

            Field(screening, "screening-connection").ShouldContain("value=\"retired (not configured on this host)\"");
            Text(screening).ShouldContain("This connection is not configured on this host. No screening is asked of it, and the firm is told that it has no provider. The server takes a save only with a provider of the list or None.");
            Field(identityChecks, "identity-check-connection").ShouldContain("value=\"retired (not configured on this host)\"");
            Text(identityChecks).ShouldContain("This connection is not configured on this host. No identity check is asked of it, and the firm is told that it has no provider. The server takes a save only with a provider of the list or None.");
        }
        finally
        {
            _api.ScreeningConnections = [];
            _api.IdentityCheckConnections = [];
        }
    }

    /// <summary>BO-D11, BO-D13: with no connection of a kind on the host, its group says so.</summary>
    [Test]
    public async Task TenantDueDiligence_WithNoConnectionOnTheHost_SaysSoInBothGroups()
    {
        var body = await GetDueDiligenceAsync(TenantId);

        Text(Group(body, "screening")).ShouldContain("No screening connection is configured on this host.");
        Text(Group(body, "identity-checks")).ShouldContain("No identity check connection is configured on this host.");
    }

    /// <summary>BO-D17: the tenant detail opens the page; the new tenant form says what a new tenant starts with.</summary>
    [Test]
    public async Task TenantPages_LinkToTheDueDiligenceSettings_AndSayWhatANewTenantStartsWith()
    {
        var detail = await GetAsync($"/tenants/{TenantId}");
        var officers = detail.IndexOf(">Compliance officers<", StringComparison.Ordinal);
        var button = Regex.Match(detail, $"<a[^>]*href=\"/tenants/{TenantId}/due-diligence\"[^>]*>.*?Due diligence<", RegexOptions.Singleline);
        button.Success.ShouldBeTrue("no Due diligence button");
        button.Index.ShouldBeGreaterThan(officers);

        var create = WebUtility.HtmlDecode(await GetAsync("/tenants/new"));
        Text(create).ShouldContain("A new tenant starts with no screening provider and no identity check provider, and with the starting values of the other due diligence settings. Set them under Due diligence once the tenant is made.");
    }

    /// <summary>BO-D5: the table of the starting ratings with its columns, its moves, "Add rating" and the sentences.</summary>
    [Test]
    public async Task TenantDueDiligence_RiskRatings_ShowTheRowsOfTheItem_WithTheirMoves()
    {
        var ratings = Group(await GetDueDiligenceAsync(TenantId), "risk-ratings");

        ratings.ShouldContain(">Risk ratings<");
        foreach (var column in new[] { ">Name<", ">Band<", ">Needs the enhanced level<", ">Review every (months)<" })
            ratings.ShouldContain(column);
        Field(ratings, "rating-name-0").ShouldContain("value=\"Low\"");
        Field(ratings, "rating-name-0").ShouldContain("maxlength=\"50\"");
        Field(ratings, "rating-name-1").ShouldContain("value=\"Medium\"");
        Field(ratings, "rating-name-2").ShouldContain("value=\"High\"");
        Field(ratings, "rating-band-1").ShouldContain("value=\"Medium\"");
        Field(ratings, "rating-enhanced-0").ShouldNotContain(" checked");
        Field(ratings, "rating-enhanced-2").ShouldContain(" checked");
        Field(ratings, "rating-months-0").ShouldNotContain("value=");
        Field(ratings, "rating-months-1").ShouldContain("value=\"24\"");
        Field(ratings, "rating-months-2").ShouldContain("value=\"12\"");
        Field(ratings, "rating-months-2").ShouldContain("max=\"120\"");
        Action(ratings, "up-0").ShouldContain(" disabled");
        Action(ratings, "up-1").ShouldNotContain(" disabled");
        Action(ratings, "down-2").ShouldContain(" disabled");
        Action(ratings, "remove-0").ShouldNotContain(" disabled");
        Action(ratings, "add-rating").ShouldNotContain(" disabled");
        var text = Text(ratings);
        text.ShouldContain("Add rating");
        text.ShouldContain("An approval keeps the name and the band it was given. A change here changes no decision that was made.");
        text.ShouldContain("The band of a rating gives the numbers of the monitoring rules below. The months are read at each review check.");
        text.ShouldContain("A new tenant starts with Low, Medium and High, each with its own band; High needs the enhanced level; no scheduled review for Low, every 24 months for Medium and every 12 for High. Starting values, not rules of law. The numbers are the firm's.");
        text.ShouldNotContain("Taken off the list");
        SaveButton(ratings, "risk-ratings").ShouldNotContain(" disabled");
    }

    [Test]
    public async Task TenantDueDiligence_RiskRatings_OfATenantWithItsOwn_AreItsRowsInTheirOrder()
    {
        var ratings = Group(await GetDueDiligenceAsync(OwnSettingsTenantId), "risk-ratings");

        Field(ratings, "rating-name-0").ShouldContain("value=\"Standard\"");
        Field(ratings, "rating-months-0").ShouldContain("value=\"36\"");
        Field(ratings, "rating-name-1").ShouldContain("value=\"Elevated\"");
        Field(ratings, "rating-band-1").ShouldContain("value=\"High\"");
        ratings.ShouldNotContain("data-field=\"rating-name-2\"");
    }

    /// <summary>BO-D9: the two checkboxes follow the changes and the field follows the months.</summary>
    [Test]
    public async Task TenantDueDiligence_Review_FollowsTheItem()
    {
        var starting = Group(await GetDueDiligenceAsync(TenantId), "review");
        var own = Group(await GetDueDiligenceAsync(OwnSettingsTenantId), "review");

        starting.ShouldContain(">Review<");
        Field(starting, "review-TaxResidencyChanged").ShouldContain(" checked");
        Field(starting, "review-BankAccountName").ShouldContain(" checked");
        Field(starting, "enhanced-review-months").ShouldContain("value=\"12\"");
        Field(own, "review-TaxResidencyChanged").ShouldNotContain(" checked");
        Field(own, "review-BankAccountName").ShouldContain(" checked");
        Field(own, "enhanced-review-months").ShouldNotContain("value=");
        var text = Text(starting);
        text.ShouldContain("Changes that raise a review reason");
        text.ShouldContain("Tax residency: the tax residency of the customer is no longer what the approval was shown");
        text.ShouldContain("Bank account name: a nominated bank account whose name does not hold the customer's name");
        text.ShouldContain("Review a record approved at the enhanced level every (months)");
        text.ShouldContain("When a record has an interval from its rating and this one, the shorter is used.");
        text.ShouldContain("The review check runs every day and reads these settings then. A shorter interval makes records due at the next check. A longer or an empty one closes no reason that is open. A change that is taken off raises no new reason and closes none.");
        text.ShouldContain("A match after the approval, withdrawn evidence, a rating that left the list, an alert closed as not explained and an ended reliance arrangement raise a reason whatever is set here.");
        text.ShouldContain("A new tenant starts with both changes and 12 months. Starting values, not rules of law. The numbers are the firm's.");
        SaveButton(starting, "review").ShouldNotContain(" disabled");
    }

    /// <summary>BO-D1: the six groups in their order.</summary>
    [Test]
    public async Task TenantDueDiligence_HasTheSixGroups_InTheirOrder()
    {
        var body = await GetDueDiligenceAsync(TenantId);

        string[] groups = ["risk-ratings", "review", "screening", "identity-checks", "monitoring", "record-keeping"];
        var at = groups.Select(group => body.IndexOf($"data-group=\"{group}\"", StringComparison.Ordinal)).ToList();
        at.ShouldAllBe(index => index >= 0);
        at.ShouldBeInOrder();
        Group(body, "monitoring").ShouldContain(">Account monitoring<");
        Group(body, "record-keeping").ShouldContain(">Record keeping<");
    }

    /// <summary>BO-D14: the five checkboxes follow the rules, and the ten numbers follow the other members.</summary>
    [Test]
    public async Task TenantDueDiligence_Monitoring_FollowsTheItem()
    {
        var starting = Group(await GetDueDiligenceAsync(TenantId), "monitoring");
        var own = Group(await GetDueDiligenceAsync(OwnSettingsTenantId), "monitoring");

        foreach (var rule in new[] { "PayerName", "ExpectedDeposits", "InAndOut", "NewPayee", "OwnerChange" })
        {
            Field(starting, $"monitoring-{rule}").ShouldContain(" checked");
            Field(own, $"monitoring-{rule}").Contains(" checked").ShouldBe(rule == "InAndOut");
        }

        foreach (var (field, value) in new[]
                 {
                     ("expected-deposits-percent-low", 300), ("expected-deposits-percent-medium", 250), ("expected-deposits-percent-high", 120),
                     ("in-and-out-days-low", 5), ("in-and-out-days-medium", 10), ("in-and-out-days-high", 20),
                     ("new-payee-days-low", 3), ("new-payee-days-medium", 6), ("new-payee-days-high", 9),
                     ("in-and-out-percent", 60)
                 })
            Field(own, field).ShouldContain($"value=\"{value}\"");
        Field(starting, "expected-deposits-percent-low").ShouldContain("value=\"200\"");
        Field(starting, "expected-deposits-percent-low").ShouldContain("min=\"100\"");
        Field(starting, "expected-deposits-percent-low").ShouldContain("max=\"1000\"");
        Field(starting, "in-and-out-percent").ShouldContain("value=\"50\"");
        Field(starting, "in-and-out-percent").ShouldContain("max=\"100\"");
        Field(starting, "new-payee-days-high").ShouldContain("max=\"90\"");

        var text = Text(starting);
        foreach (var label in new[]
                 {
                     "Payer name: the payer of a deposit is not the customer",
                     "Expected deposits: more came in than the record expects",
                     "In and out: money comes in and goes out within days",
                     "New payee: a withdrawal to a bank account verified days ago",
                     "Owner change: securities change their beneficial owner",
                     "Low", "Medium", "High",
                     "Expected deposits: alert when the deposits of 365 days pass this percent of the expected amount",
                     "In and out: days before a withdrawal that are looked at",
                     "New payee: alert when a withdrawal is asked for within this many days after its bank account was verified",
                     "In and out: alert when the smaller of money in and money out is at least this percent of the larger",
                     "The band is that of the risk rating a customer was approved with. A customer with no approved record is watched with the numbers of High.",
                     "The check runs every 15 minutes and reads these settings then. A fact that was already checked is not checked again, and an alert keeps the numbers it was raised with.",
                     "Advisers of the firm do not read these numbers.",
                     "A new tenant starts with all five rules; 200, 150 and 100 percent; 7, 14 and 30 days; 50 percent; 7, 14 and 30 days. Starting values, not rules of law. The numbers are the firm's."
                 })
            text.ShouldContain(label);
        text.ShouldNotContain("With no rule on");
        SaveButton(starting, "monitoring").ShouldNotContain(" disabled");
    }

    /// <summary>BO-D15: the two fields follow the record keeping settings.</summary>
    [Test]
    public async Task TenantDueDiligence_RecordKeeping_FollowsTheItem()
    {
        var starting = Group(await GetDueDiligenceAsync(TenantId), "record-keeping");
        var own = Group(await GetDueDiligenceAsync(OwnSettingsTenantId), "record-keeping");

        Field(starting, "retention-years").ShouldContain("value=\"5\"");
        Field(starting, "retention-years").ShouldContain("min=\"5\"");
        Field(starting, "retention-years").ShouldContain("max=\"50\"");
        Field(starting, "review-overdue-days").ShouldContain("value=\"30\"");
        Field(starting, "review-overdue-days").ShouldContain("max=\"365\"");
        Field(own, "retention-years").ShouldContain("value=\"7\"");
        Field(own, "review-overdue-days").ShouldContain("value=\"45\"");
        var text = Text(starting);
        foreach (var sentence in new[]
                 {
                     "Keep records for (years) after the end of a business relationship",
                     "A record that is due for review is overdue after (days)",
                     "The platform takes no number of years below 5.",
                     "Both numbers are read each time a page, a due diligence file or the register is made. A change moves the keep-until day of every customer whose relationship has ended, and writes nothing. Nothing is removed on that day.",
                     "A record that is overdue is said so on the due diligence file and in the register. Nothing stops because of it.",
                     "A new tenant starts with 5 years and 30 days. Starting values, not rules of law. The numbers are the firm's."
                 })
            text.ShouldContain(sentence);
        SaveButton(starting, "record-keeping").ShouldNotContain(" disabled");
    }

    /// <summary>BO-D16: a Save per group, and no way to run a job, read a Customer or see who changed a setting.</summary>
    [Test]
    public async Task TenantDueDiligence_OffersOnlyTheFormsActions()
    {
        var body = await GetDueDiligenceAsync(TenantId);
        var page = body[body.IndexOf("data-group=\"risk-ratings\"", StringComparison.Ordinal)..];

        Regex.Matches(page, "data-save=\"([^\"]+)\"").Select(match => match.Groups[1].Value)
            .ShouldBe(["risk-ratings", "review", "screening", "identity-checks", "monitoring", "record-keeping"]);
        Regex.Matches(page, "<span class=\"mud-button-label\">([^<]*)<").Select(match => match.Groups[1].Value).Distinct()
            .ShouldBe(["Up", "Down", "Remove", "Add rating", "Save"], ignoreOrder: true);
        page.ShouldNotContain("href=\"/customers");
        Text(page).ShouldNotContain("Run ");
        Text(page).ShouldNotContain("Changed by");
    }

    private static string Action(string markup, string action)
    {
        var match = Regex.Match(markup, $"<button[^>]*data-action=\"{action}\"[^>]*>");
        match.Success.ShouldBeTrue($"no action {action}");
        return match.Value;
    }

    private async Task<string> GetDueDiligenceAsync(Guid tenantId) =>
        WebUtility.HtmlDecode(await GetAsync($"/tenants/{tenantId}/due-diligence"));

    /// <summary>The markup of one group, from its <c>data-group</c> to the next.</summary>
    private static string Group(string body, string group)
    {
        var start = body.IndexOf($"data-group=\"{group}\"", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no group {group}");
        var end = body.IndexOf("data-group=", start + 1, StringComparison.Ordinal);
        return end < 0 ? body[start..] : body[start..end];
    }

    private static string Field(string markup, string field)
    {
        var match = Regex.Match(markup, $"<input[^>]*data-field=\"{field}\"[^>]*>");
        match.Success.ShouldBeTrue($"no field {field}");
        return match.Value;
    }

    private static string SaveButton(string markup, string group)
    {
        var match = Regex.Match(markup, $"<button[^>]*data-save=\"{group}\"[^>]*>");
        match.Success.ShouldBeTrue($"no Save of {group}");
        return match.Value;
    }

    /// <summary>The visible text of some markup, its tags taken out and its spaces made single.</summary>
    private static string Text(string markup) =>
        Regex.Replace(Regex.Replace(markup, "<[^>]+>", " "), "\\s+", " ").Replace(" .", ".").Replace(" ,", ",");

    private static TenantItem WithDueDiligence(TenantItem item)
    {
        if (item.Id == UnknownDueDiligenceTenantId)
        {
            throw new PlatformApiException(404, "Tenant not found.");
        }

        if (item.Id == OwnSettingsTenantId)
        {
            return item with
            {
                RiskRatings = [new("Standard", "Low", false, 36), new("Elevated", "High", true, 6)],
                Screening = new("simulator", false, null, "NZ", "New Zealand"),
                IdentityChecks = new("simulator", "NZ", "New Zealand"),
                Review = new(["BankAccountName"], null),
                Monitoring = new(["InAndOut"], new(300, 250, 120), new(5, 10, 20), 60, new(3, 6, 9)),
                RecordKeeping = new(7, 45)
            };
        }

        var starting = item with
        {
            RiskRatings = [new("Low", "Low", false, null), new("Medium", "Medium", false, 24), new("High", "High", true, 12)],
            Screening = new(null, true, 30),
            IdentityChecks = new(null),
            Review = new(["TaxResidencyChanged", "BankAccountName"], 12),
            Monitoring = new(["PayerName", "ExpectedDeposits", "InAndOut", "NewPayee", "OwnerChange"],
                new(200, 150, 100), new(7, 14, 30), 50, new(7, 14, 30)),
            RecordKeeping = new(5, 30)
        };
        return item.Id == GoneConnectionTenantId
            ? starting with { Screening = new("retired", true, 30), IdentityChecks = new("retired") }
            : starting;
    }

    private static string Section(string body, string from, string to)
    {
        var start = body.IndexOf(from, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no {from}");
        var end = body.IndexOf(to, start, StringComparison.Ordinal);
        return end < 0 ? body[start..] : body[start..end];
    }

    private sealed partial class StubApi
    {
        public List<(Guid Id, string Name, string RowVersion, TenantDueDiligenceUpdate Update)> DueDiligenceUpdates { get; } = [];

        public List<ScreeningConnectionItem> ScreeningConnections { get; set; } = [];

        public List<IdentityCheckConnectionItem> IdentityCheckConnections { get; set; } = [];

        public Task UpdateTenantDueDiligenceAsync(
            Guid id, string name, string rowVersion, TenantDueDiligenceUpdate update, CancellationToken cancellationToken = default)
        {
            DueDiligenceUpdates.Add((id, name, rowVersion, update));
            return Task.CompletedTask;
        }

        public int ScreeningConnectionReads { get; private set; }

        public int IdentityCheckConnectionReads { get; private set; }

        public Task<IReadOnlyList<ScreeningConnectionItem>> ListScreeningConnectionsAsync(CancellationToken cancellationToken = default)
        {
            ScreeningConnectionReads++;
            return Task.FromResult<IReadOnlyList<ScreeningConnectionItem>>(ScreeningConnections);
        }

        public Task<IReadOnlyList<IdentityCheckConnectionItem>> ListIdentityCheckConnectionsAsync(CancellationToken cancellationToken = default)
        {
            IdentityCheckConnectionReads++;
            return Task.FromResult<IReadOnlyList<IdentityCheckConnectionItem>>(IdentityCheckConnections);
        }
    }
}
