using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice;

/// <summary>Fund-pricing-errors R37, R43: the notice of a compensation line, and the event key that names it.</summary>
public static class PricingErrorNotices
{
    public const string Notice = "Notice";

    /// <summary>R37: the PublicId of the line, a colon and the document.</summary>
    public static string KeyOf(Guid lineId) => $"{lineId:D}:{Notice}";

    /// <summary>R43: the documents of each line, by the newest execution of its key.</summary>
    public static async Task<IReadOnlyDictionary<Guid, CompensationDocumentsDto>> ForLinesAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> lineIds, CancellationToken cancellationToken)
    {
        var ids = lineIds.Distinct().ToList();
        var newest = await TradeDocuments.NewestAsync(
            db, CustomerPricingErrorNoticeReportRequests.ReportCode, ids.Select(KeyOf).ToList(), cancellationToken);
        return ids.ToDictionary(id => id, id => new CompensationDocumentsDto(newest.GetValueOrDefault(KeyOf(id))));
    }
}

/// <summary>Fund-pricing-errors R37: the snapshot of an execution of the Pricing Error Notice. <c>customerId</c> makes the visibility
/// and the <c>customerId</c> filter of executions work as for any Customer-scoped report.</summary>
public sealed record PricingErrorNoticeSnapshot(Guid CustomerId, Guid PricingErrorId, Guid CompensationLineId)
{
    public string EventKey => PricingErrorNotices.KeyOf(CompensationLineId);

    public string ToJson() => JsonSerializer.Serialize(new
    {
        customerId = CustomerId, pricingErrorId = PricingErrorId, compensationLineId = CompensationLineId, document = PricingErrorNotices.Notice
    });

    /// <summary>The snapshot stored with an execution, or null when it is not one.</summary>
    public static PricingErrorNoticeSnapshot? TryParse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                   && root.TryGetProperty("customerId", out var customer) && customer.TryGetGuid(out var customerId)
                   && root.TryGetProperty("pricingErrorId", out var error) && error.TryGetGuid(out var errorId)
                   && root.TryGetProperty("compensationLineId", out var line) && line.TryGetGuid(out var lineId)
                ? new PricingErrorNoticeSnapshot(customerId, errorId, lineId)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
