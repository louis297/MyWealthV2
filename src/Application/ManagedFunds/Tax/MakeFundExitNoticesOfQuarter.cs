using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.FundExitNotice;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R26: the exit notices of a quarter that was applied before there were any, or while the report was not
/// granted. A line that has a notice gets no second one.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record MakeFundExitNoticesOfQuarterCommand(Guid FundId, Guid QuarterId) : IRequest;

public class MakeFundExitNoticesOfQuarterCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, ReportEventExecutions executions)
    : IRequestHandler<MakeFundExitNoticesOfQuarterCommand>
{
    public async Task Handle(MakeFundExitNoticesOfQuarterCommand request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var quarter = await FundTaxQuarterReader.FindAsync(db, fund, request.QuarterId, cancellationToken);
        FundTaxQuarterWrites.Apply(quarter.EnsureApplied);
        await FundExitNotices.QueueAsync(
            db, executions, fund.TenantId, quarter.PublicId, FundChargeWrites.PersonId(currentUser), cancellationToken);
    }
}
