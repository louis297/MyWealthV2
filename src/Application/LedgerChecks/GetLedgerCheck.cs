using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.LedgerChecks;

/// <summary>Ledger-check R1, R24–R27. <paramref name="AccountId"/> is the raw query value, so that a value that is not
/// a GUID is a 400 on <c>errors.AccountId</c>.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetLedgerCheckQuery(Guid TenantId, string? AccountId) : IRequest<LedgerCheckDto>;

public class GetLedgerCheckQueryHandler : IRequestHandler<GetLedgerCheckQuery, LedgerCheckDto>
{
    public Task<LedgerCheckDto> Handle(GetLedgerCheckQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
