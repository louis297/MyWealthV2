using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Reports.Queries.GetCustomerAutomaticReports;

/// <summary>Report-batches R32: the reports that take a batch, and whether each is on for the Customer.</summary>
[Authorize(Policy = Policies.ReportsCustomerRead)]
public record GetCustomerAutomaticReportsQuery(Guid CustomerId) : IRequest<IReadOnlyList<CustomerAutomaticReportDto>>;

public class GetCustomerAutomaticReportsQueryHandler
    : IRequestHandler<GetCustomerAutomaticReportsQuery, IReadOnlyList<CustomerAutomaticReportDto>>
{
    public Task<IReadOnlyList<CustomerAutomaticReportDto>> Handle(
        GetCustomerAutomaticReportsQuery request,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
