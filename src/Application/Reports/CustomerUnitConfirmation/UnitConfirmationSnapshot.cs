using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation;

/// <summary>Fund-dealing R38, R40: the document of a dealing instruction, and the event key that names it.</summary>
public static class UnitDocuments
{
    public const string Confirmation = "Confirmation";

    /// <summary>R38: the PublicId of the instruction, a colon and the document.</summary>
    public static string KeyOf(Guid instructionId) => $"{instructionId:D}:{Confirmation}";

    /// <summary>R40: the documents of each instruction, by the newest execution of its key.</summary>
    public static async Task<IReadOnlyDictionary<Guid, UnitDocumentsDto>> ForInstructionsAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> instructionIds, CancellationToken cancellationToken)
    {
        var ids = instructionIds.Distinct().ToList();
        var newest = await TradeDocuments.NewestAsync(
            db, CustomerUnitConfirmationReportRequests.ReportCode, ids.Select(KeyOf).ToList(), cancellationToken);
        return ids.ToDictionary(id => id, id => new UnitDocumentsDto(newest.GetValueOrDefault(KeyOf(id))));
    }
}

/// <summary>Fund-dealing R40: the confirmation of a dealt instruction; <c>null</c> when there is none.</summary>
public sealed record UnitDocumentsDto(TradeDocumentDto? Confirmation);

/// <summary>Fund-dealing R38: the snapshot of an execution of the Unit Confirmation. <c>customerId</c> makes the visibility and
/// the <c>customerId</c> filter of executions work as for any Customer-scoped report.</summary>
public sealed record UnitConfirmationSnapshot(Guid CustomerId, Guid DealingInstructionId)
{
    public string EventKey => UnitDocuments.KeyOf(DealingInstructionId);

    public string ToJson() => JsonSerializer.Serialize(
        new { customerId = CustomerId, dealingInstructionId = DealingInstructionId, document = UnitDocuments.Confirmation });

    /// <summary>The snapshot stored with an execution, or null when it is not one.</summary>
    public static UnitConfirmationSnapshot? TryParse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                   && root.TryGetProperty("customerId", out var customer) && customer.TryGetGuid(out var customerId)
                   && root.TryGetProperty("dealingInstructionId", out var instruction) && instruction.TryGetGuid(out var instructionId)
                ? new UnitConfirmationSnapshot(customerId, instructionId)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
