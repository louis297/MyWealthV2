using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R15: <c>GET /users/advisers/{id}/adviser-statement</c>, the current version.</summary>
[Authorize(Policy = Policies.AdvisersManage)]
public record GetAdviserStatementQuery(Guid AdviserId) : IRequest<AdviserStatementDto>;

public class GetAdviserStatementQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviserStatementQuery, AdviserStatementDto>
{
    public Task<AdviserStatementDto> Handle(GetAdviserStatementQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}

/// <summary>Advice-disclosure R1, R15: <c>GET …/adviser-statement/versions/{number}</c>.</summary>
[Authorize(Policy = Policies.AdvisersManage)]
public record GetAdviserStatementVersionQuery(Guid AdviserId, int Number) : IRequest<AdviserStatementVersionDto>;

public class GetAdviserStatementVersionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviserStatementVersionQuery, AdviserStatementVersionDto>
{
    public Task<AdviserStatementVersionDto> Handle(
        GetAdviserStatementVersionQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}

/// <summary>Advice-disclosure R1, R15: <c>GET /users/me/adviser-statement</c>, what the firm states about the caller when the
/// caller is an Adviser; any other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyAdviserStatementQuery : IRequest<MyAdviserStatementDto>;

public class GetMyAdviserStatementQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyAdviserStatementQuery, MyAdviserStatementDto>
{
    public Task<MyAdviserStatementDto> Handle(GetMyAdviserStatementQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}
