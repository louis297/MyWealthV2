using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.AdviserBalances;

/// <summary>
/// The request side of the Adviser Balances Report: an Adviser of the caller's Tenant inside the caller's scope. A
/// manual request is stamped with its <c>asOf</c>.
/// </summary>
public sealed class AdviserBalancesReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public string Code => AdviserBalancesBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = AdviserBalancesBinder.Bind(
            parameters,
            caller.Role,
            caller.User.PublicId,
            AdviserBalancesBindMode.Request(ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow()))));
        await AdviserReportScope.EnsureAsync(
            db, caller.TenantId, binding.AdviserId, caller.Role, caller.User.PublicId, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson, time.GetUtcNow());
    }
}
