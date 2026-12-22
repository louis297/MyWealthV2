using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>
/// Portfolio-purpose R14, R15, R26: the current list of risk profiles of a Tenant, for the writes and the reads of a portfolio
/// and for the seeds. Stores nothing.
/// </summary>
public static class CurrentRiskProfiles
{
    /// <summary>The names from the least risk to the most. For a Tenant that has written no questionnaire, those of the starting
    /// one (risk-profiles R7).</summary>
    public static async Task<IReadOnlyList<string>> NamesAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken)
    {
        var number = await RiskQuestionnaireReader.CurrentNumberAsync(db, tenantId, cancellationToken);
        var names = await db.RiskQuestionnaireVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Number == number)
            .SelectMany(row => row.Profiles)
            .OrderBy(profile => profile.Position)
            .Select(profile => profile.Name)
            .ToListAsync(cancellationToken);
        return names.Count > 0
            ? names
            : RiskQuestionnaireContent.Starting.Profiles.Select(profile => profile.Name!).ToList();
    }
}
