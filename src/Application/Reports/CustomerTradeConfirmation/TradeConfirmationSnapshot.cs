using System.Text.Json;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>Trade-confirmation R7, R13: the two documents of a fill, and the event key that names each.</summary>
public static class TradeDocuments
{
    public const string Confirmation = "Confirmation";

    public const string Cancellation = "Cancellation";

    /// <summary>R7: the PublicId of the fill, a colon and the document.</summary>
    public static string KeyOf(Guid fillId, string document) => $"{fillId:D}:{document}";
}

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
