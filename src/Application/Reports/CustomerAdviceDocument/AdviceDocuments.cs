using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>Advice-document R7, R30: the document of an advice record, by the event key that names it.</summary>
public static class AdviceDocuments
{
    /// <summary>R7: the PublicId of the record, a colon and <c>Document</c>.</summary>
    public static string KeyOf(Guid adviceRecordId) => $"{adviceRecordId:D}:Document";

    /// <summary>R19: the first 8 characters of the PublicId of the record.</summary>
    public static string ReferenceOf(Guid adviceRecordId) => adviceRecordId.ToString("D")[..8];

    /// <summary>R30: the newest execution of one record of the Tenant, or null when it has none.</summary>
    public static async Task<AdviceDocumentExecution?> OfRecordAsync(
        IApplicationDbContext db, int tenantId, Guid adviceRecordId, CancellationToken cancellationToken) =>
        (await ForRecordsAsync(db, tenantId, [adviceRecordId], cancellationToken)).GetValueOrDefault(adviceRecordId);

    /// <summary>R30: the newest execution of each record of the Tenant that has one, by the PublicId of the record.</summary>
    public static async Task<IReadOnlyDictionary<Guid, AdviceDocumentExecution>> ForRecordsAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyCollection<Guid> adviceRecordIds, CancellationToken cancellationToken)
    {
        var records = adviceRecordIds.Distinct().ToDictionary(KeyOf, id => id, StringComparer.Ordinal);
        if (records.Count == 0)
        {
            return new Dictionary<Guid, AdviceDocumentExecution>();
        }

        var keys = records.Keys.ToList();
        var rows = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.EventKey != null && keys.Contains(row.EventKey)
                          && db.Reports.Any(report => report.Id == row.ReportId
                                                      && report.Code == CustomerAdviceDocumentReportRequests.ReportCode))
            .Select(row => new
            {
                row.EventKey, row.Id, row.PublicId, row.Status, row.Created, row.LastModified, row.ResultStorageKey
            })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(row => row.EventKey!, StringComparer.Ordinal).ToDictionary(
            group => records[group.Key],
            group => group.OrderByDescending(row => row.Created).ThenByDescending(row => row.Id)
                .Select(row => new AdviceDocumentExecution(row.PublicId, row.Status, row.LastModified, row.ResultStorageKey))
                .First());
    }
}

/// <summary>R30: the execution that is the document of a record. <see cref="LastWritten"/> is when it ended, once it has: an
/// execution that ended is not written again (R14).</summary>
public sealed record AdviceDocumentExecution(Guid Id, string Status, DateTimeOffset LastWritten, string? ResultStorageKey)
{
    /// <summary>R31: what the firm reads.</summary>
    public AdviceDocumentDto ToDto() => new(Id, Status);

    /// <summary>R32: what the Customer reads: nothing of a document that is being made or that failed.</summary>
    public MyAdviceDocumentDto? ToMyDto() => Status == "Succeeded" ? new MyAdviceDocumentDto(LastWritten) : null;
}

/// <summary>R31: the document of a record on the staff item and on a line of the lists.</summary>
public sealed record AdviceDocumentDto(Guid ExecutionId, string Status);

/// <summary>R32: the document of a record on the Customer's own item and list.</summary>
public sealed record MyAdviceDocumentDto(DateTimeOffset MadeAt);

/// <summary>R7: the snapshot of an execution of the Advice Document. <c>customerId</c> makes the visibility and the
/// <c>customerId</c> filter of executions work as for any Customer-scoped report.</summary>
public sealed record AdviceDocumentSnapshot(Guid CustomerId, Guid AdviceRecordId)
{
    public string EventKey => AdviceDocuments.KeyOf(AdviceRecordId);

    public string ToJson() => JsonSerializer.Serialize(new { customerId = CustomerId, adviceRecordId = AdviceRecordId });

    /// <summary>The snapshot stored with an execution, or null when it is not one.</summary>
    public static AdviceDocumentSnapshot? TryParse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                   && root.TryGetProperty("customerId", out var customer) && customer.TryGetGuid(out var customerId)
                   && root.TryGetProperty("adviceRecordId", out var record) && record.TryGetGuid(out var adviceRecordId)
                ? new AdviceDocumentSnapshot(customerId, adviceRecordId)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
