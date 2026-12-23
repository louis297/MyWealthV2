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
    IReadOnlyList<string> ProfilesWithoutReturn);

/// <summary>Goal-projections R7, R10: the assumed return of a risk profile. <paramref name="OnList"/> says whether the firm's
/// current list has a profile of that name.</summary>
public sealed record ProfileReturnDto(string Profile, decimal Percent, bool OnList);
