using FluentValidation.Results;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>The generator of the Advice Document (advice-document R15 to R29): reads the record of the snapshot as it was given,
/// with what it rests on, builds the content and prints it. A refusal ends the execution <c>Refused</c> (R16).</summary>
public sealed class CustomerAdviceDocumentReportGenerator(AdviceDocumentSourceReader sources, TimeProvider time) : IReportGenerator
{
    public const string NotFoundMessage = "The advice record of this document was not found.";

    public const string NotGivenMessage = "This advice record is not given.";

    public const string WithdrawnMessage = "This advice record was withdrawn.";

    public string Code => CustomerAdviceDocumentReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var readAt = time.GetUtcNow();
        var snapshot = AdviceDocumentSnapshot.TryParse(execution.ParametersJson) ?? throw Refused(NotFoundMessage);
        var record = await sources.FindAsync(execution.TenantId, snapshot, cancellationToken) ?? throw Refused(NotFoundMessage);
        switch (record.Status)
        {
            case AdviceRecordStatus.InPreparation:
                throw Refused(NotGivenMessage);
            case AdviceRecordStatus.Withdrawn:
                throw Refused(WithdrawnMessage);
        }

        return AdviceDocumentPdf.Render(
            AdviceDocumentReport.Build(await sources.ReadAsync(record, cancellationToken), readAt));
    }

    private static ValidationException Refused(string message) => new([new ValidationFailure("AdviceRecord", message)]);
}
