using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundExitNotice;

/// <summary>Fund-tax-statements R23, R25, R26: the notice of a tax line, the event key that names it, and the one place that has the
/// notices of a quarter made.</summary>
public static class FundExitNotices
{
    public const string ExitNotice = "ExitNotice";

    /// <summary>R23: the PublicId of the line, a colon and the document.</summary>
    public static string KeyOf(Guid lineId) => $"{lineId:D}:{ExitNotice}";

    /// <summary>R25: the documents of each line, by the newest execution of its key.</summary>
    public static async Task<IReadOnlyDictionary<Guid, FundTaxLineDocumentsDto>> ForLinesAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> lineIds, CancellationToken cancellationToken)
    {
        var ids = lineIds.Distinct().ToList();
        var newest = await TradeDocuments.NewestAsync(db, FundExitNoticeReportRequests.ReportCode, ids.Select(KeyOf).ToList(), cancellationToken);
        return ids.ToDictionary(id => id, id => new FundTaxLineDocumentsDto(newest.GetValueOrDefault(KeyOf(id))));
    }

    /// <summary>R23, R26: an execution for each line of the quarter whose unit holder left, and none for a line that has one that is not
    /// Failed. <paramref name="triggeredByUserId"/> is the person who asked for them, null for the event.</summary>
    public static async Task QueueAsync(
        IApplicationDbContext db, ReportEventExecutions executions, int tenantId, Guid quarterId, int? triggeredByUserId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(executions);
        var lines = await (
                from line in db.FundTaxLines.IgnoreQueryFilters().AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on line.CustomerUserId equals customer.Id
                where line.TenantId == tenantId && line.FundTaxQuarter.PublicId == quarterId
                      && line.FundTaxQuarter.Status == FundTaxQuarterStatus.Applied && line.Outcome == FundTaxLineOutcome.Exited
                orderby line.Id
                select new { line.PublicId, customer.Id, CustomerId = customer.PublicId })
            .ToListAsync(cancellationToken);
        foreach (var line in lines)
        {
            await executions.QueueAsync(
                tenantId, FundExitNoticeReportRequests.ReportCode, line.Id, new FundExitNoticeSnapshot(line.CustomerId, line.PublicId).ToJson(),
                KeyOf(line.PublicId), readChoice: false, triggeredByUserId, cancellationToken);
        }
    }
}

/// <summary>Fund-tax-statements R23: the snapshot of an execution of the Fund Exit Notice. <c>customerId</c> makes the visibility and the
/// <c>customerId</c> filter of executions work as for any Customer-scoped report.</summary>
public sealed record FundExitNoticeSnapshot(Guid CustomerId, Guid FundTaxLineId)
{
    public string ToJson() =>
        JsonSerializer.Serialize(new { customerId = CustomerId, fundTaxLineId = FundTaxLineId, document = FundExitNotices.ExitNotice });

    /// <summary>The snapshot stored with an execution, or null when it is not one.</summary>
    public static FundExitNoticeSnapshot? TryParse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                   && root.TryGetProperty("customerId", out var customer) && customer.TryGetGuid(out var customerId)
                   && root.TryGetProperty("fundTaxLineId", out var line) && line.TryGetGuid(out var lineId)
                ? new FundExitNoticeSnapshot(customerId, lineId)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
