using System.Text.Json;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// Trade-confirmation R1, R5: the request side of the Trade Confirmation. It is made by an event only, so it has an
/// event side and no request by hand, no schedule and no batch.
/// </summary>
public sealed class CustomerTradeConfirmationReportRequests(IApplicationDbContext db) : IEventReportRequests
{
    public const string ReportCode = "customer-trade-confirmation";

    public string Code => ReportCode;

    public bool ReadsChoice => true;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first (R1).</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Trade Confirmation is made by an event only.");

    /// <summary>R27: a confirmation whose fill is now <c>Broken</c> is not made again.</summary>
    public async Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        if (TradeConfirmationSnapshot.TryParse(execution.ParametersJson) is not { Document: TradeDocuments.Confirmation } snapshot)
        {
            return;
        }

        var broken = await db.OrderFills.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(row => row.TenantId == execution.TenantId && row.PublicId == snapshot.FillId
                             && row.Status == OrderFillStatus.Broken, cancellationToken);
        if (broken)
        {
            throw new ValidationException([new ValidationFailure("Status", "This trade was cancelled by the broker.")]);
        }
    }
}
