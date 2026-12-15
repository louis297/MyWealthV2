using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R37: a no-update decision. <see cref="Note"/> is left out for a caller who does not hold
/// <c>due-diligence.approve</c>.</summary>
public sealed record NoUpdateDecisionDto(
    Guid Id,
    ReviewPersonDto By,
    DateTimeOffset At,
    int Submission,
    IReadOnlyList<Guid> Reasons,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note);

/// <summary>Due-diligence-review R37: <c>GET …/due-diligence/review/decisions</c>, newest first.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public sealed record GetNoUpdateDecisionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<NoUpdateDecisionDto>>;

public class GetNoUpdateDecisionsQueryHandler : IRequestHandler<GetNoUpdateDecisionsQuery, PagedList<NoUpdateDecisionDto>>
{
    public Task<PagedList<NoUpdateDecisionDto>> Handle(GetNoUpdateDecisionsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
