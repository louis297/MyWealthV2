extern alias BackOfficeHost;

using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The pages of compliance officers (docs/backoffice/back-office.md BO37, BO38; compliance-role R25).</summary>
public partial class BackOfficePageTests
{
    private static readonly Guid OfficerId = Guid.Parse("0ff1ce00-0000-0000-0000-000000000001");

    private const string FirstPasswordSentence = "You choose the first password. Ask the person to change it at the first sign-in.";

    [Test]
    public async Task ComplianceOfficers_OpenWithTheTenantOfTheQuery_ByName()
    {
        var listsBefore = _api.ComplianceOfficerLists.Count;

        var body = await GetAsync($"/compliance-officers?tenantId={TenantId}&search=morgan");

        body.ShouldContain(">Compliance officers<");
        body.ShouldContain("value=\"North Advisory\"");
        body.ShouldNotContain($"value=\"{TenantId}\"");
        body.ShouldContain("value=\"morgan\"");
        body.ShouldContain("Morgan Reid");
        body.ShouldContain($"href=\"/compliance-officers/{OfficerId}\"");
        body.ShouldContain(">New compliance officer<");
        var call = _api.ComplianceOfficerLists[listsBefore];
        call.ShouldBe((TenantId, (bool?)null, "morgan"));
    }

    [Test]
    public async Task ComplianceOfficers_WithoutTenant_ListEveryTenant_AndTakeEnabledOnly()
    {
        var listsBefore = _api.ComplianceOfficerLists.Count;

        var body = await GetAsync("/compliance-officers?enabledOnly=true");

        body.ShouldContain("value=\"All tenants\"");
        body.ShouldContain("value=\"Active\"");
        _api.ComplianceOfficerLists[listsBefore].ShouldBe(((Guid?)null, (bool?)true, (string?)null));
    }

    [Test]
    public async Task ComplianceOfficerNew_PicksAnEnabledTenantByName_AndSaysWhoChoosesThePassword()
    {
        var tenantsBefore = _api.TenantLists.Count;

        var body = await GetAsync($"/compliance-officers/new?tenantId={TenantId}");

        body.ShouldContain(">New compliance officer<");
        body.ShouldContain("North Advisory");
        body.ShouldNotContain($"value=\"{TenantId}\"");
        body.ShouldContain(FirstPasswordSentence);
        body.ShouldContain(">Create<");
        _api.TenantLists[tenantsBefore].IsEnabled.ShouldBe(true);
    }

    [Test]
    public async Task ComplianceOfficerDetail_ShowsTheEmailAsText_TheTenantByName_AndHasNoDelete()
    {
        var body = await GetAsync($"/compliance-officers/{OfficerId}");

        body.ShouldContain("Morgan Reid");
        body.ShouldContain("morgan@north.example");
        body.ShouldNotContain("name=\"email\"");
        body.ShouldContain($"href=\"/tenants/{TenantId}\"");
        body.ShouldContain("North Advisory");
        body.ShouldNotContain($">{TenantId}<");
        body.ShouldContain(">Disable<");
        body.ShouldNotContain(">Delete<");
    }

    [Test]
    public async Task TheNav_HasComplianceOfficersUnderTenantAdmins_AndTheTenantDetailHasTheButton()
    {
        var body = await GetAsync($"/tenants/{TenantId}");

        var admins = body.IndexOf("href=\"/tenant-admins\"", StringComparison.Ordinal);
        var officers = body.IndexOf("href=\"/compliance-officers\"", StringComparison.Ordinal);
        admins.ShouldBeGreaterThan(-1);
        officers.ShouldBeGreaterThan(admins);
        Regex.IsMatch(body, $"href=\"/compliance-officers\\?tenantId={TenantId}\"[^>]*>[\\s\\S]*?Compliance officers").ShouldBeTrue();
    }

    [Test]
    public void TheRefusalOfTheLastOfficer_IsReadAsTheServerSentence()
    {
        const string sentence = "Turn off reserved compliance for the tenant, or add another compliance officer, before disabling this one.";
        var exception = new PlatformApiException(400, $$$"""{"title":"One or more validation errors occurred.","status":400,"errors":{"":["{{{sentence}}}"]}}""");

        ComplianceOfficerText.Refusal(exception).ShouldBe(sentence);
        ComplianceOfficerText.Refusal(new PlatformApiException(409, "stale")).ShouldBe("This compliance officer changed. Reload the page.");
    }

    private sealed partial class StubApi
    {
        public List<(Guid? TenantId, bool? EnabledOnly, string? Search)> ComplianceOfficerLists { get; } = [];

        public Task<ComplianceOfficerPage> ListComplianceOfficersAsync(int page, int pageSize, Guid? tenantId, bool? enabledOnly, string? search, CancellationToken cancellationToken = default)
        {
            ComplianceOfficerLists.Add((tenantId, enabledOnly, search));
            return Task.FromResult(new ComplianceOfficerPage(
                [new ComplianceOfficerItem(OfficerId, TenantId, "Morgan Reid", "morgan@north.example", "active", true, "rv1")], page, pageSize, 1));
        }

        public Task<ComplianceOfficerItem> GetComplianceOfficerAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ComplianceOfficerItem(id, TenantId, "Morgan Reid", "morgan@north.example", "active", true, "rv1"));

        public Task<Guid> CreateComplianceOfficerAsync(Guid tenantId, string name, string email, string password, CancellationToken cancellationToken = default) =>
            Task.FromResult(OfficerId);

        public Task UpdateComplianceOfficerAsync(Guid id, string name, string rowVersion, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DisableComplianceOfficerAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task EnableComplianceOfficerAsync(Guid id, string rowVersion, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
