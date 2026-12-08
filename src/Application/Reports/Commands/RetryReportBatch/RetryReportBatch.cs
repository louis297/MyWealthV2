using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Reports.Commands.RetryReportBatch;

/// <summary>Report-batches R13: a TenantAdmin has the failed reports of a batch made again, or its start tried again.</summary>
[Authorize(Policy = Policies.ReportsTenantCreate)]
public record RetryReportBatchCommand(Guid Id) : IRequest;

public class RetryReportBatchCommandHandler : IRequestHandler<RetryReportBatchCommand>
{
    public Task Handle(RetryReportBatchCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
