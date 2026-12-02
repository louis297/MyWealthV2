extern alias BackOfficeHost;

using System.Net;
using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The Advisory fee runs section of the tenant configuration page (docs/backoffice/back-office-advisory-fees.md).</summary>
public partial class BackOfficePageTests
{
    /// <summary>The clock of the page host: 12:00 UTC on Thursday 20 May 2027, so the last final day is 18 May.</summary>
    private static readonly DateTimeOffset PageClock = new(2027, 5, 20, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid AdvisoryClosureTenantId = Guid.Parse("c1c1c1c1-0000-0000-0000-0000000000af");
    private static readonly Guid ClosedAccountId = Guid.Parse("acacacac-0000-0000-0000-000000000007");

    private const string RunSentence =
        "Runs every day by itself, after the valuation run. Use this after a missed run. A run bills each month that is accrued in full and takes the fee from customers' cash, as the daily run does. A day is accrued once and a month is billed once, so a repeat changes nothing. The last two days cannot be accrued yet.";

    [Test]
    public async Task Configuration_ShowsTheNewestAdvisoryFeeRuns_TheSchedulesLine_AndTheRunThroughADateForm()
    {
        var listsBefore = _api.AdvisoryFeeRunLists.Count;

        var body = await GetAsync($"/tenants/{TenantId}/config");
        var section = AdvisorySection(body);

        foreach (var header in new[] { "Through", "Trigger", "Accounts", "Failed", "Days accrued", "Incomplete", "Charges", "Collections" })
        {
            section.ShouldContain($"<th>{header}</th>");
        }

        section.ShouldContain("Schedules in: NZD, USD.");
        section.ShouldContain("2027-04-30");
        section.ShouldContain("Daily run");
        section.ShouldContain("Run by the platform team");
        section.ShouldContain("3 · 842.46 NZD");
        section.ShouldContain("2 · 500.00 NZD");
        Regex.IsMatch(section, "<td[^>]*mud-error-text[^>]*>1</td>").ShouldBeTrue("a run with a failed account shows Failed in red");
        section.ShouldContain("Show account closures");
        section.ShouldNotContain("checked");
        _api.AdvisoryFeeRunLists.Skip(listsBefore).ShouldContain((TenantId, false));
        _api.AdvisoryFeeScheduleLists.ShouldContain(TenantId);
        section.ShouldContain("Run through a date");
        Regex.IsMatch(section, "<input[^>]*value=\"2027-05-18\"").ShouldBeTrue("the through date defaults to the last final day of the clock");
        SubmitButton(section, "Run").ShouldNotContain(" disabled");
        section.ShouldContain(RunSentence);
    }

    [Test]
    public async Task Configuration_WithNoAdvisoryFeeRunOrSchedule_SaysSo()
    {
        var section = AdvisorySection(await GetAsync($"/tenants/{AgreeTenantId}/config"));

        section.ShouldContain("No advisory fee runs yet.");
        section.ShouldContain("This firm has no advisory fee schedule. The daily run skips it, and a run started here does nothing.");
    }

    [Test]
    public async Task Configuration_LabelsAnAccountClosureRun_WithThePersonAndTheAccountAsText()
    {
        var section = AdvisorySection(await GetAsync($"/tenants/{AdvisoryClosureTenantId}/config"));

        section.ShouldContain("Account closure");
        section.ShouldContain("by Tina Admin");
        section.ShouldContain(ClosedAccountId.ToString());
        section.ShouldNotContain($"href=\"/accounts/{ClosedAccountId}");
        section.ShouldNotContain("Waive");
    }

    /// <summary>The Advisory fee runs section: from its heading to the end of the page, with entities such as the
    /// middle dot decoded.</summary>
    private static string AdvisorySection(string body)
    {
        var start = body.IndexOf(">Advisory fee runs<", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, "no Advisory fee runs section");
        return WebUtility.HtmlDecode(body[start..]);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed partial class StubApi
    {
        public List<(Guid TenantId, bool IncludeClosures)> AdvisoryFeeRunLists { get; } = [];

        public List<Guid> AdvisoryFeeScheduleLists { get; } = [];

        public Task<IReadOnlyList<AdvisoryFeeRunItem>> ListAdvisoryFeeRunsAsync(
            Guid tenantId,
            bool includeClosures,
            CancellationToken cancellationToken = default)
        {
            AdvisoryFeeRunLists.Add((tenantId, includeClosures));
            if (tenantId == AdvisoryClosureTenantId)
            {
                return Task.FromResult<IReadOnlyList<AdvisoryFeeRunItem>>([
                    new AdvisoryFeeRunItem(Guid.NewGuid(), new DateOnly(2027, 5, 18), new DateOnly(2027, 5, 18), "AccountClosure",
                        new AdvisoryFeeRunPerson(Guid.NewGuid(), "Tina Admin"), ClosedAccountId, 1, 0, 1, 0, 1, 1,
                        [new AdvisoryFeeRunTotal("NZD", 1, 5.47945205m, 98.55m, 98.55m)])
                ]);
            }

            if (tenantId != TenantId)
            {
                return Task.FromResult<IReadOnlyList<AdvisoryFeeRunItem>>([]);
            }

            return Task.FromResult<IReadOnlyList<AdvisoryFeeRunItem>>([
                new AdvisoryFeeRunItem(Guid.NewGuid(), new DateOnly(2027, 4, 30), new DateOnly(2027, 4, 30), "Scheduled", null, null,
                    6, 1, 6, 2, 3, 2, [new AdvisoryFeeRunTotal("NZD", 6, 119.1780822m, 842.46m, 500.00m)]),
                new AdvisoryFeeRunItem(Guid.NewGuid(), new DateOnly(2027, 4, 29), new DateOnly(2027, 3, 31), "Manual",
                    new AdvisoryFeeRunPerson(Guid.NewGuid(), "Ola Platform"), null, 6, 0, 0, 0, 0, 0, [])
            ]);
        }

        public Task<Guid> StartAdvisoryFeeRunAsync(Guid tenantId, DateOnly throughDate, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());

        public Task<IReadOnlyList<AdvisoryFeeScheduleItem>> ListAdvisoryFeeSchedulesAsync(
            Guid tenantId,
            CancellationToken cancellationToken = default)
        {
            AdvisoryFeeScheduleLists.Add(tenantId);
            if (tenantId != TenantId)
            {
                return Task.FromResult<IReadOnlyList<AdvisoryFeeScheduleItem>>([]);
            }

            return Task.FromResult<IReadOnlyList<AdvisoryFeeScheduleItem>>([
                new AdvisoryFeeScheduleItem(Guid.NewGuid(), "USD", new DateOnly(2026, 1, 1)),
                new AdvisoryFeeScheduleItem(Guid.NewGuid(), "NZD", new DateOnly(2026, 1, 1)),
                new AdvisoryFeeScheduleItem(Guid.NewGuid(), "NZD", new DateOnly(2027, 2, 8))
            ]);
        }
    }
}
