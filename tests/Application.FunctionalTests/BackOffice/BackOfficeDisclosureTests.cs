extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The group Disclosure of the page Advice, the page of a version of a disclosure statement and the form of a new one
/// (docs/backoffice/back-office-disclosure.md BO-DS1 to BO-DS18).</summary>
public partial class BackOfficePageTests
{
    private sealed partial class StubApi
    {
        public Task<DisclosureStatementItem> GetDisclosureStatementAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DisclosureStatementItem(0, null, null, []));

        public Task<DisclosureStatementItem> GetDisclosureStatementVersionAsync(
            Guid tenantId, int number, CancellationToken cancellationToken = default) =>
            throw new PlatformApiException(404, "Version not found.");

        public Task WriteDisclosureStatementAsync(
            Guid tenantId, DisclosureStatementInput statement, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UpdateTenantDisclosureAsync(
            Guid id, string name, string rowVersion, DisclosureSettingsItem disclosure, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
