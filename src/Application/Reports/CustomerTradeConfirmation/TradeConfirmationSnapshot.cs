using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>Trade-confirmation R7, R13: the two documents of a fill, and the event key that names each.</summary>
public static class TradeDocuments
{
    public const string Confirmation = "Confirmation";

    public const string Cancellation = "Cancellation";

    /// <summary>R7: the PublicId of the fill, a colon and the document.</summary>
    public static string KeyOf(Guid fillId, string document) => $"{fillId:D}:{document}";

    /// <summary>R25: the two documents of each fill, by the newest execution of each key.</summary>
    public static async Task<IReadOnlyDictionary<Guid, TradeDocumentsDto>> ForFillsAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> fillIds, CancellationToken cancellationToken)
    {
        var documents = fillIds.Distinct().ToDictionary(id => id, _ => TradeDocumentsDto.None);
        if (documents.Count == 0)
        {
            return documents;
        }

        var keys = documents.Keys.SelectMany(id => new[] { KeyOf(id, Confirmation), KeyOf(id, Cancellation) }).ToList();
        var newest = await NewestAsync(db, CustomerTradeConfirmationReportRequests.ReportCode, keys, cancellationToken);
        foreach (var fillId in documents.Keys.ToList())
        {
            documents[fillId] = new TradeDocumentsDto(
                newest.GetValueOrDefault(KeyOf(fillId, Confirmation)), newest.GetValueOrDefault(KeyOf(fillId, Cancellation)));
        }

        return documents;
    }

    /// <summary>The newest execution of the report <paramref name="reportCode"/> with each of <paramref name="keys"/>; a key without
    /// one is missing.</summary>
    internal static async Task<IReadOnlyDictionary<string, TradeDocumentDto>> NewestAsync(
        IApplicationDbContext db, string reportCode, IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        var rows = new List<(string Key, Guid ExecutionId, string Status, DateTimeOffset Created, int Id)>();
        // One query on the index of §6, in parts that stay below the parameter limit of a command.
        foreach (var part in keys.Chunk(1000))
        {
            var found = await db.ReportExecutions.AsNoTracking()
                .Where(row => row.EventKey != null && part.Contains(row.EventKey)
                              && db.Reports.Any(report => report.Id == row.ReportId
                                                          && report.Code == reportCode))
                .Select(row => new { row.EventKey, row.PublicId, row.Status, row.Created, row.Id })
                .ToListAsync(cancellationToken);
            rows.AddRange(found.Select(row => (row.EventKey!, row.PublicId, row.Status, row.Created, row.Id)));
        }

        return rows
            .GroupBy(row => row.Key, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(row => row.Created).ThenByDescending(row => row.Id).First())
            .ToDictionary(row => row.Key, row => new TradeDocumentDto(row.ExecutionId, row.Status), StringComparer.Ordinal);
    }
}

/// <summary>Trade-confirmation R25: the confirmation and the cancellation notice of a fill; each null when there is none.</summary>
public sealed record TradeDocumentsDto(TradeDocumentDto? Confirmation, TradeDocumentDto? Cancellation)
{
    public static TradeDocumentsDto None { get; } = new(null, null);
}

/// <summary>The newest execution of one document of a fill, and its status.</summary>
public sealed record TradeDocumentDto(Guid ExecutionId, string Status);

/// <summary>
/// Trade-confirmation R13: the snapshot of an execution of the Trade Confirmation. <c>customerId</c> makes the
/// visibility and the <c>customerId</c> filter of executions work as for any Customer-scoped report.
/// </summary>
public sealed record TradeConfirmationSnapshot(Guid CustomerId, Guid OrderId, Guid FillId, string Document)
{
    public string EventKey => TradeDocuments.KeyOf(FillId, Document);

    public string ToJson() =>
        JsonSerializer.Serialize(new { customerId = CustomerId, orderId = OrderId, fillId = FillId, document = Document });

    /// <summary>The snapshot stored with an execution, or null when it is not one.</summary>
    public static TradeConfirmationSnapshot? TryParse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("customerId", out var customer) || !customer.TryGetGuid(out var customerId)
                || !root.TryGetProperty("orderId", out var order) || !order.TryGetGuid(out var orderId)
                || !root.TryGetProperty("fillId", out var fill) || !fill.TryGetGuid(out var fillId)
                || !root.TryGetProperty("document", out var kind) || kind.ValueKind != JsonValueKind.String
                || kind.GetString() is not (TradeDocuments.Confirmation or TradeDocuments.Cancellation))
            {
                return null;
            }

            return new TradeConfirmationSnapshot(customerId, orderId, fillId, kind.GetString()!);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
