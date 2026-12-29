using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.LimitBreach;

/// <summary>The request side of the Limit Breach Report (docs/features/fund-limits.md R26, R27): a fund of the Tenant, Open or Closed, and a
/// quarter end through which its limits are checked. The policy of the Tenant scope, checked by the pipeline, says who may ask. No
/// schedule, no batch and no event.</summary>
public sealed class LimitBreachReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public const string ReportCode = "limit-breach-report";

    public string Code => ReportCode;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var (managedFundId, quarterEnd) = FundQuarterParameters.Bind(parameters);
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == caller.TenantId && row.PublicId == managedFundId, cancellationToken)
                   ?? throw FundQuarterParameters.FundNotFound();
        return Refusal(fund, quarterEnd, UnitPricingSettingsRules.Today(time)) is { } refusal
            ? throw refusal
            : new ReportRequestBinding(FundQuarterParameters.Snapshot(managedFundId, quarterEnd));
    }

    /// <summary>R27: the refusal of a quarter that has not ended, or whose days are not checked; <c>null</c> when it can be printed.</summary>
    internal static ValidationException? Refusal(ManagedFund fund, DateOnly quarterEnd, DateOnly today) =>
        FundQuarterParameters.NotEnded(quarterEnd, today)
        ?? (quarterEnd < fund.StartDate
            ? FundQuarterParameters.OfQuarter($"{fund.Name} did not exist on {FundQuarterParameters.Text(quarterEnd)}.")
            : fund.LimitsCheckedThrough >= quarterEnd
                ? null
                : FundQuarterParameters.OfQuarter($"The limits of {fund.Name} are not checked through {FundQuarterParameters.Text(quarterEnd)} yet."));
}
