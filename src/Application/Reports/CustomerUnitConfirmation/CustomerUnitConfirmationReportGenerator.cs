using FluentValidation.Results;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation;

/// <summary>The generator of the Unit Confirmation (docs/features/fund-dealing.md R39): reads the deal of the snapshot, builds the
/// content and prints it. A deal that is not found ends the execution <c>Refused</c>; entries that differ from the instruction end it
/// <c>Faulted</c>.</summary>
public sealed class CustomerUnitConfirmationReportGenerator(UnitConfirmationSourceReader sources, TimeProvider time) : IReportGenerator
{
    public const string NotFoundMessage = "The deal of this document was not found.";

    public string Code => CustomerUnitConfirmationReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var snapshot = UnitConfirmationSnapshot.TryParse(execution.ParametersJson) ?? throw NotFound();
        var read = await sources.ReadAsync(execution.TenantId, snapshot, cancellationToken) ?? throw NotFound();
        var content = UnitConfirmationReport.Build(read, time.GetUtcNow());
        return content.CheckFailure is { } failure ? throw new InvalidOperationException(failure) : TradeConfirmationPdf.Render(content);
    }

    private static ValidationException NotFound() => new([new ValidationFailure("DealingInstruction", NotFoundMessage)]);
}
