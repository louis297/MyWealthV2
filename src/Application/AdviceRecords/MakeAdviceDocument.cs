using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Application.Users;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-document R9: <c>POST …/advice-records/{adviceRecordId}/document</c>, a document that a person asks for, for a
/// given record that has none. It takes no field: a body that names one is refused.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class MakeAdviceDocumentCommand : IRequest<Guid>
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; private set; }

    internal Guid AdviceRecordId { get; private set; }

    /// <summary>Takes the Customer and the record from the route.</summary>
    public MakeAdviceDocumentCommand For(Guid customerId, Guid adviceRecordId)
    {
        (CustomerId, AdviceRecordId) = (customerId, adviceRecordId);
        return this;
    }

    public override string ToString() =>
        $"{nameof(MakeAdviceDocumentCommand)} {{ CustomerId = {CustomerId}, AdviceRecordId = {AdviceRecordId} }}";
}

public class MakeAdviceDocumentCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ReportEventExecutions executions)
    : IRequestHandler<MakeAdviceDocumentCommand, Guid>
{
    public const string NotAvailableMessage = "The advice document is not available to this firm.";

    public async Task<Guid> Handle(MakeAdviceDocumentCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var record = await AdviceRecordReader.Of(db, customer)
                         .Where(row => row.PublicId == request.AdviceRecordId)
                         .Select(row => new { row.Status, row.TenantId })
                         .SingleOrDefaultAsync(cancellationToken)
                     ?? throw new NotFoundException("Advice record", request.AdviceRecordId);
        var document = await AdviceDocuments.OfRecordAsync(db, record.TenantId, request.AdviceRecordId, cancellationToken);
        if (AdviceDocumentRule.Refusal(record.Status, document?.Status) is { } refusal)
        {
            throw Refused(refusal);
        }

        var snapshot = new AdviceDocumentSnapshot(customer.PublicId, request.AdviceRecordId);
        try
        {
            var execution = await executions.QueueAsync(
                record.TenantId,
                CustomerAdviceDocumentReportRequests.ReportCode,
                customer.Id,
                snapshot.ToJson(),
                snapshot.EventKey,
                readChoice: false,
                currentUser.Person!.Id,
                cancellationToken);
            if (execution is not null)
            {
                return execution.PublicId;
            }
        }
        catch (ValidationException)
        {
            // The key is unique (R7): another document of the record was stored at the same moment.
        }

        // Nothing was stored: the report is not there for the Tenant, or a document was stored since it was asked for above.
        document = await AdviceDocuments.OfRecordAsync(db, record.TenantId, request.AdviceRecordId, cancellationToken);
        throw Refused(AdviceDocumentRule.Refusal(record.Status, document?.Status) ?? NotAvailableMessage);
    }

    private static ValidationException Refused(string message) => new([new ValidationFailure("Status", message)]);
}
