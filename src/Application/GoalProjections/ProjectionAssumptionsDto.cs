using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>Goal-projections R10: one version of the projection assumptions of a Tenant. <paramref name="Starting"/> says that it
/// is the platform's example (R43).</summary>
public sealed record ProjectionAssumptionsDto(
    int Version,
    bool Starting,
    DateTimeOffset? CreatedAt,
    string? Basis,
    decimal InflationPercent,
    decimal ContributionGrowthPercent,
    decimal SpendingReturnPercent,
    IReadOnlyList<ProfileReturnDto> Returns,
    IReadOnlyList<string> ProfilesWithoutReturn)
{
    /// <summary>The item of <paramref name="version"/> beside <paramref name="currentProfiles"/>, the names of the firm's current
    /// list in its order.</summary>
    internal static ProjectionAssumptionsDto From(
        ProjectionAssumptionsVersion version, IReadOnlyList<string> currentProfiles) => new(
        version.Number,
        version.IsStarting,
        version.IsStarting ? null : version.Created,
        version.Basis,
        version.InflationPercent,
        version.ContributionGrowthPercent,
        version.SpendingReturnPercent,
        version.ReturnsInOrder()
            .Select(row => new ProfileReturnDto(
                row.ProfileName, row.ReturnPercent, currentProfiles.Contains(row.ProfileName, StringComparer.OrdinalIgnoreCase)))
            .ToList(),
        currentProfiles.Where(name => version.ReturnFor(name) is null).ToList());
}

/// <summary>Goal-projections R7, R10: the assumed return of a risk profile. <paramref name="OnList"/> says whether the firm's
/// current list has a profile of that name.</summary>
public sealed record ProfileReturnDto(string Profile, decimal Percent, bool OnList);
