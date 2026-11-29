using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>Ledger-replay R37, R39: the records of one Tenant, newest first. The ids are the raw query values, so that a
/// value that is not a GUID is a 400 at its field.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetLedgerReplaysQuery(
    int Page = 1,
    int PageSize = 20,
    string? TenantId = null,
    string? AccountId = null,
    string? InstrumentId = null) : IRequest<PagedList<LedgerReplayDto>>;

public class GetLedgerReplaysQueryHandler : IRequestHandler<GetLedgerReplaysQuery, PagedList<LedgerReplayDto>>
{
    public Task<PagedList<LedgerReplayDto>> Handle(GetLedgerReplaysQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Ledger-replay R38, R39: one record of any Tenant, with its restated legs.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetLedgerReplayByIdQuery(Guid Id) : IRequest<LedgerReplayItemDto>;

public class GetLedgerReplayByIdQueryHandler : IRequestHandler<GetLedgerReplayByIdQuery, LedgerReplayItemDto>
{
    public Task<LedgerReplayItemDto> Handle(GetLedgerReplayByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
