using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Reports.Commands.SetCustomerAutomaticReport;

/// <summary>Report-batches R32: a TenantAdmin turns a report on or off for a Customer.</summary>
[Authorize(Policy = Policies.ReportsTenantCreate)]
public class SetCustomerAutomaticReportCommand : IRequest
{
    public Guid CustomerId { get; set; }

    public Guid ReportId { get; set; }

    /// <summary>Read as JSON so that a value that is no boolean is a 400 at <c>enabled</c>.</summary>
    public JsonElement Enabled { get; set; }
}

public class SetCustomerAutomaticReportCommandHandler
    : IRequestHandler<SetCustomerAutomaticReportCommand>
{
    public Task Handle(SetCustomerAutomaticReportCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
