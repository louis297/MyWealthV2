using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R1, R6, R7, R9: <c>PUT /tenants/{tenantId}/projection-assumptions</c>, the whole document. It becomes a new
/// version and is the current one at once. A field the spec does not name is refused.
/// </summary>
[Authorize(Policy = Policies.TenantsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WriteProjectionAssumptionsCommand : IRequest
{
    // Not public, so that a body that names it is refused.
    internal Guid TenantId { get; private set; }

    /// <summary>R9: the number of the current version as the caller read it.</summary>
    public int? Replaces { get; init; }

    public string? Basis { get; init; }

    public decimal? InflationPercent { get; init; }

    public decimal? ContributionGrowthPercent { get; init; }

    public decimal? SpendingReturnPercent { get; init; }

    public List<ProfileReturnBody?>? Returns { get; init; }

    /// <summary>Takes the Tenant from the route.</summary>
    public WriteProjectionAssumptionsCommand For(Guid tenantId)
    {
        TenantId = tenantId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(WriteProjectionAssumptionsCommand)} {{ TenantId = {TenantId}, Replaces = {Replaces} }}";
}

/// <summary>Goal-projections R7: the return of a risk profile as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ProfileReturnBody
{
    public string? Profile { get; init; }

    public decimal? Percent { get; init; }
}

public class WriteProjectionAssumptionsCommandHandler : IRequestHandler<WriteProjectionAssumptionsCommand>
{
    public Task Handle(WriteProjectionAssumptionsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
