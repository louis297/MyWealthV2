using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.LedgerReplays;

/// <summary>
/// Ledger-replay R1, R27–R33: a ledger repair of a Tenant, one Account or one holding. The ids are the raw body values,
/// so that a value that is not a GUID is a 400 at its field.
/// </summary>
[Authorize(Policy = Policies.TenantsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RepairLedgerCommand : IRequest<RepairLedgerResultDto>
{
    public string? TenantId { get; init; }

    public string? AccountId { get; init; }

    public string? InstrumentId { get; init; }
}

public class RepairLedgerCommandHandler : IRequestHandler<RepairLedgerCommand, RepairLedgerResultDto>
{
    public Task<RepairLedgerResultDto> Handle(RepairLedgerCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
