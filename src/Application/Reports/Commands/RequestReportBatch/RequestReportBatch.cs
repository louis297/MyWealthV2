using System.Text.Json;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Reports.Commands.RequestReportBatch;

/// <summary>Report-batches R1, R4–R6: a TenantAdmin asks for one report for every Customer it applies to.</summary>
[Authorize(Policy = Policies.ReportsTenantCreate)]
public class RequestReportBatchCommand : IRequest<Guid>
{
    public Guid ReportId { get; set; }

    public JsonElement Parameters { get; set; }
}

public class RequestReportBatchCommandHandler : IRequestHandler<RequestReportBatchCommand, Guid>
{
    public Task<Guid> Handle(RequestReportBatchCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
