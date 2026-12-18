extern alias BackOfficeHost;

using System.Net;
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

        public Task<IReadOnlyList<ScreeningConnectionItem>> ListScreeningConnectionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScreeningConnectionItem>>(ScreeningConnections);

        public Task<IReadOnlyList<IdentityCheckConnectionItem>> ListIdentityCheckConnectionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IdentityCheckConnectionItem>>(IdentityCheckConnections);
    }
}
