using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.PeriodClose;

/// <summary>
/// Period-close R1, R7–R12: a TenantAdmin moves the close date of their Tenant forward (a close) or back (a
/// reopening). <c>closedThrough</c> is the raw body value, so that a missing field can be told from <c>null</c>.
/// </summary>
[Authorize(Policy = Policies.PeriodCloseManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ChangeCloseDateCommand : IRequest<CreatedIdDto>
{
    public JsonElement ClosedThrough { get; init; }

    public string? Note { get; init; }

    public JsonElement? TenantId { get; init; }
}

public class ChangeCloseDateCommandHandler
    : IRequestHandler<ChangeCloseDateCommand, CreatedIdDto>
{
    public Task<CreatedIdDto> Handle(ChangeCloseDateCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(new CreatedIdDto(Guid.Empty));
}
