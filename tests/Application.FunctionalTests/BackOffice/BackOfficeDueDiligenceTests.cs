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
