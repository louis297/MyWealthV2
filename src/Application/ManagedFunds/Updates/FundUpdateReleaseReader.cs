using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Reads the releases of fund updates (docs/features/fund-update.md R40 to R42, R45).</summary>
internal static class FundUpdateReleaseReader
{
    /// <summary>The current release of each of <paramref name="quarterEnds"/> that has one.</summary>
    public static async Task<IReadOnlyDictionary<DateOnly, FundUpdateCurrentReleaseDto>> CurrentAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyCollection<DateOnly> quarterEnds, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            db, Current(Of(db, fund)).Where(row => quarterEnds.Contains(row.QuarterEnd)), cancellationToken);
        return rows.ToDictionary(
            row => row.Release.QuarterEnd,
            row => new FundUpdateCurrentReleaseDto(row.Release.PublicId, row.ExecutionId, row.ReleasedBy, row.Release.ReleasedAt));
    }

    /// <summary>R45: every release of a quarter end, the newest first.</summary>
    public static async Task<IReadOnlyList<FundUpdateReleaseDto>> HistoryAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly quarterEnd, CancellationToken cancellationToken) =>
    [
        .. (await ReadAsync(db, Of(db, fund).Where(row => row.QuarterEnd == quarterEnd), cancellationToken))
        .OrderByDescending(row => row.Release.Id)
        .Select(row => new FundUpdateReleaseDto(
            row.Release.PublicId, row.ExecutionId, row.Release.IsCurrent, row.ReleasedBy, row.Release.ReleasedAt, row.Release.ReplacedAt,
            row.WithdrawnBy is { } by ? new FundUpdateWithdrawalDto(row.Release.WithdrawnReason!, by, row.Release.WithdrawnAt!.Value) : null))
    ];

    /// <summary>R42: the latest quarter end with a current release, of each fund that has one.</summary>
    public static async Task<IReadOnlyDictionary<int, DateOnly>> LatestAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        await Current(db.FundUpdateReleases.AsNoTracking().Where(row => fundIds.Contains(row.ManagedFundId)))
            .GroupBy(row => row.ManagedFundId)
            .Select(rows => new { FundId = rows.Key, QuarterEnd = rows.Max(row => row.QuarterEnd) })
            .ToDictionaryAsync(row => row.FundId, row => row.QuarterEnd, cancellationToken);

    public static IQueryable<FundUpdateRelease> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.FundUpdateReleases.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    public static IQueryable<FundUpdateRelease> Current(IQueryable<FundUpdateRelease> releases) =>
        releases.Where(row => row.ReplacedAt == null && row.WithdrawnAt == null);

    /// <summary>The releases with the ids of their execution and of the people, whose names are those of then.</summary>
    private static async Task<List<ReleaseRow>> ReadAsync(
        IApplicationDbContext db, IQueryable<FundUpdateRelease> releases, CancellationToken cancellationToken)
    {
        var rows = await releases.ToListAsync(cancellationToken);
        var (tenantIds, executionIds) = (rows.Select(row => row.TenantId).Distinct().ToList(), rows.Select(row => row.ReportExecutionId).ToList());
        var executions = await db.ReportExecutions.IgnoreQueryFilters()
            .Where(row => tenantIds.Contains(row.TenantId) && executionIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var peopleIds = rows.Select(row => row.ReleasedByUserId).Concat(rows.Select(row => row.WithdrawnByUserId).OfType<int>()).Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters()
            .Where(row => row.TenantId != null && tenantIds.Contains(row.TenantId.Value) && peopleIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        return
        [
            .. rows.Select(row => new ReleaseRow(
                row, executions[row.ReportExecutionId], new UnitPricePersonDto(people[row.ReleasedByUserId], row.ReleasedByName),
                row.WithdrawnByUserId is { } by ? new UnitPricePersonDto(people[by], row.WithdrawnByName!) : null))
        ];
    }

    private sealed record ReleaseRow(FundUpdateRelease Release, Guid ExecutionId, UnitPricePersonDto ReleasedBy, UnitPricePersonDto? WithdrawnBy);
}
