extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The Advisory fee runs section of the tenant configuration page (docs/backoffice/back-office-advisory-fees.md).</summary>
public partial class BackOfficePageTests
{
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
            return Task.FromResult<IReadOnlyList<AdvisoryFeeRunItem>>([]);
        }

        public Task<Guid> StartAdvisoryFeeRunAsync(Guid tenantId, DateOnly throughDate, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());

        public Task<IReadOnlyList<AdvisoryFeeScheduleItem>> ListAdvisoryFeeSchedulesAsync(
            Guid tenantId,
            CancellationToken cancellationToken = default)
        {
            AdvisoryFeeScheduleLists.Add(tenantId);
            return Task.FromResult<IReadOnlyList<AdvisoryFeeScheduleItem>>([]);
        }
    }
}
