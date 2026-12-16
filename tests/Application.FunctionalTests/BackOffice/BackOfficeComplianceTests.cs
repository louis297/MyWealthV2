extern alias BackOfficeHost;

using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The pages of compliance officers (docs/backoffice/back-office.md BO37, BO38; compliance-role R25).</summary>
public partial class BackOfficePageTests
{
    private static readonly Guid OfficerId = Guid.Parse("0ff1ce00-0000-0000-0000-000000000001");

    private static readonly Guid ReservedTenantId = Guid.Parse("4e5e4ed0-0000-0000-0000-000000000001");

    private const string ReservedSentence =
        "While this is on, firm administrators cannot approve due diligence records, and cannot read risk ratings, screening hits, alerts, suspicion records and due diligence files. Turning it off gives all of that to every firm administrator again.";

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

    [Test]
    public async Task TenantDetail_ShowsTheGroupCompliance_AndTheCheckboxFollowsTheItem()
    {
        var reserved = await GetAsync($"/tenants/{ReservedTenantId}");
        var open = await GetAsync($"/tenants/{TenantId}");

        foreach (var body in new[] { reserved, open })
        {
            body.ShouldContain(">Compliance<");
            body.ShouldContain("Reserved for compliance officers");
            body.ShouldContain("Only compliance officers decide on due diligence");
            body.ShouldContain(ReservedSentence);
            body.IndexOf("Firm details", StringComparison.Ordinal).ShouldBeLessThan(body.IndexOf(">Compliance<", StringComparison.Ordinal));
        }

        ComplianceBox(reserved).ShouldContain(" checked");
        Regex.IsMatch(reserved, "Reserved for compliance officers[\\s\\S]{0,200}?>Yes<").ShouldBeTrue();
        ComplianceBox(open).ShouldNotContain(" checked");
        Regex.IsMatch(open, "Reserved for compliance officers[\\s\\S]{0,200}?>No<").ShouldBeTrue();
    }

    [Test]
    public async Task TenantNew_HasNoGroupCompliance()
    {
        var body = await GetAsync("/tenants/new");

        body.ShouldNotContain("Reserved for compliance officers");
        body.ShouldNotContain("Only compliance officers decide on due diligence");
        body.ShouldNotContain("data-compliance");
    }

    private static string ComplianceBox(string body)
    {
        var match = Regex.Match(body, "<input[^>]*data-compliance=\"reserved\"[^>]*>");
        match.Success.ShouldBeTrue("no compliance box");
        return match.Value;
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
