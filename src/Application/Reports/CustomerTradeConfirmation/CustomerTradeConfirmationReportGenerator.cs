using FluentValidation.Results;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// The generator of the Trade Confirmation (trade-confirmation R15–R24): reads the trade of the snapshot, checks it
/// again (R16), builds the content and prints it. A refusal ends the execution <c>Refused</c>; figures that do not add
/// up end it <c>Faulted</c> (R17).
/// </summary>
public sealed class CustomerTradeConfirmationReportGenerator(TradeConfirmationSourceReader sources, TimeProvider time) : IReportGenerator
{
    public const string NotFoundMessage = "The trade of this document was not found.";

    public const string NotCancelledMessage = "This trade was not cancelled.";

    public string Code => CustomerTradeConfirmationReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var readAt = time.GetUtcNow();
        var snapshot = TradeConfirmationSnapshot.TryParse(execution.ParametersJson) ?? throw Refused(NotFoundMessage);
        var read = await sources.ReadAsync(execution.TenantId, snapshot, cancellationToken) ?? throw Refused(NotFoundMessage);
        if (snapshot.Document == TradeDocuments.Cancellation && read.Fill.Status != OrderFillStatus.Broken)
        {
            throw Refused(NotCancelledMessage);
        }

        var content = TradeConfirmationReport.Build(read, snapshot.Document, readAt, readAt);
        if (content.CheckFailure is { } failure)
        {
            throw new InvalidOperationException(failure);
        }

        return TradeConfirmationPdf.Render(content);
    }

    private static ValidationException Refused(string message) => new([new ValidationFailure("Trade", message)]);
}
