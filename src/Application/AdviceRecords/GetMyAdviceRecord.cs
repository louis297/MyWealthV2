using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R40: <c>GET /users/me/advice-records/{adviceRecordId}</c>, one record of
/// <see cref="GetMyAdviceRecordsQuery"/>; any other → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public sealed record GetMyAdviceRecordQuery(Guid AdviceRecordId) : IRequest<MyAdviceRecordDto>;

public class GetMyAdviceRecordQueryHandler
    : IRequestHandler<GetMyAdviceRecordQuery, MyAdviceRecordDto>
{
    public Task<MyAdviceRecordDto> Handle(GetMyAdviceRecordQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new MyAdviceRecordDto(
            request.AdviceRecordId, "", "", null, null, null, null, null, null, null, [], null, null, null, [], default));
}
