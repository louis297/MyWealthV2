extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The due diligence settings of a Tenant and the providers page (docs/backoffice/back-office-due-diligence.md
/// BO-D1 to BO-D20).</summary>
public partial class BackOfficePageTests
{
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
