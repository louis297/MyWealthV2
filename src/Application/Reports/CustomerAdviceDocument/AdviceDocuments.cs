using System.Text.Json;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>Advice-document R7: the document of an advice record, by the event key that names it.</summary>
public static class AdviceDocuments
{
    /// <summary>R7: the PublicId of the record, a colon and <c>Document</c>.</summary>
    public static string KeyOf(Guid adviceRecordId) => $"{adviceRecordId:D}:Document";

    /// <summary>R19: the first 8 characters of the PublicId of the record.</summary>
    public static string ReferenceOf(Guid adviceRecordId) => adviceRecordId.ToString("D")[..8];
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
