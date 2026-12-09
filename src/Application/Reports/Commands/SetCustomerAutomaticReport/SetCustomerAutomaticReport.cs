using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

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

public class SetCustomerAutomaticReportCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportRequestsRegistry registry)
    : IRequestHandler<SetCustomerAutomaticReportCommand>
{
    public async Task Handle(SetCustomerAutomaticReportCommand request, CancellationToken cancellationToken)
    {
        var enabled = request.Enabled.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Undefined or JsonValueKind.Null => throw Invalid("enabled is required."),
            _ => throw Invalid("enabled must be true or false.")
        };

        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();

        // A choice is stored whatever the status of the Customer.
        var customer = await db.Users.AsNoTracking()
                           .SingleOrDefaultAsync(
                               row => row.PublicId == request.CustomerId && row.TenantId == tenantId && row.Role == UserRole.Customer,
                               cancellationToken)
                       ?? throw new NotFoundException("Customer", request.CustomerId);

        var report = await db.Reports.AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == request.ReportId, cancellationToken)
                     ?? throw new NotFoundException("Report", request.ReportId);
        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        if (!report.IsActive || !granted || !registry.HasAutomaticChoice(report.Code))
        {
            throw new NotFoundException("Report", request.ReportId);
        }

        var choice = await db.CustomerAutomaticReports
            .SingleOrDefaultAsync(
                row => row.TenantId == tenantId && row.CustomerId == customer.Id && row.ReportId == report.Id,
                cancellationToken);
        if (choice is null)
        {
            db.CustomerAutomaticReports.Add(CustomerAutomaticReport.Create(tenantId, customer.Id, report.Id, enabled));
        }
        else
        {
            choice.Set(enabled);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure("enabled", message)]);
}
