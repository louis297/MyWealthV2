using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.Reports.FundUpdate;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R40: an execution of the Fund Update becomes the fund update of its quarter, which others read. It takes the place
/// of the one that was.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ReleaseFundUpdateCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The quarter end from the route. Not read from the body.</summary>
    [JsonIgnore]
    public string QuarterEnd { get; set; } = string.Empty;

    public Guid? ExecutionId { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ReleaseFundUpdateCommandValidator : AbstractValidator<ReleaseFundUpdateCommand>
{
    public ReleaseFundUpdateCommandValidator()
    {
        RuleFor(command => command.QuarterEnd).Must(FundUpdateReleaseRules.IsDay).WithMessage(FundUpdateReleaseRules.DayMessage);
        RuleFor(command => command.ExecutionId).NotNull().WithMessage(FundUpdateReleaseRules.ExecutionMessage);
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ReleaseFundUpdateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time) : IRequestHandler<ReleaseFundUpdateCommand>
{
    public Task Handle(ReleaseFundUpdateCommand request, CancellationToken cancellationToken)
    {
        var by = FundUpdateReleaseRules.PersonOf(currentUser);
        return FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var quarterEnd = await FundUpdateReleaseRules.QuarterEndAsync(db, fund, request.QuarterEnd, UnitPricingSettingsRules.Today(time), token);
            var snapshot = FundUpdateBinder.Snapshot(fund.PublicId, quarterEnd);
            var executionId = await db.ReportExecutions.AsNoTracking()
                                  .Where(row => row.PublicId == request.ExecutionId && row.TenantId == fund.TenantId && row.Status == "Succeeded"
                                                && row.ParametersJson == snapshot
                                                && db.Reports.Any(report => report.Id == row.ReportId && report.Code == FundUpdateBinder.Code))
                                  .Select(row => (int?)row.Id)
                                  .SingleOrDefaultAsync(token)
                              ?? throw ManagedFundRules.Error(nameof(request.ExecutionId), FundUpdateReleaseRules.ExecutionMessage);
            var current = await FundUpdateReleaseRules.CurrentAsync(db, fund, quarterEnd, token);
            if (current?.ReportExecutionId == executionId)
            {
                return;
            }

            var now = time.GetUtcNow();
            if (current is not null)
            {
                // The index of the one current release refuses the new row while the old one is still current.
                current.Replace(now);
                await db.SaveChangesAsync(token);
            }

            db.FundUpdateReleases.Add(FundUpdateRelease.Of(fund, quarterEnd, executionId, by.Id, by.Name, now));
        }, cancellationToken, requireOpen: false);
    }
}

/// <summary>Fund-update R41: the current release of a quarter ends, and the quarter has none.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawFundUpdateCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The quarter end from the route. Not read from the body.</summary>
    [JsonIgnore]
    public string QuarterEnd { get; set; } = string.Empty;

    public string? Reason { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class WithdrawFundUpdateCommandValidator : AbstractValidator<WithdrawFundUpdateCommand>
{
    public WithdrawFundUpdateCommandValidator()
    {
        RuleFor(command => command.QuarterEnd).Must(FundUpdateReleaseRules.IsDay).WithMessage(FundUpdateReleaseRules.DayMessage);
        RuleFor(command => command.Reason).Must(FundUpdateRelease.IsReason).WithMessage(FundUpdateRelease.ReasonMessage);
        this.RefuseTenant(command => command.TenantId);
    }
}

public class WithdrawFundUpdateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WithdrawFundUpdateCommand>
{
    public Task Handle(WithdrawFundUpdateCommand request, CancellationToken cancellationToken)
    {
        var by = FundUpdateReleaseRules.PersonOf(currentUser);
        return FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var quarterEnd = await FundUpdateReleaseRules.QuarterEndAsync(db, fund, request.QuarterEnd, UnitPricingSettingsRules.Today(time), token);
            var current = await FundUpdateReleaseRules.CurrentAsync(db, fund, quarterEnd, token)
                          ?? throw ManagedFundRules.Error("", "No fund update of this quarter is released.");
            current.Withdraw(request.Reason, by.Id, by.Name, time.GetUtcNow());
        }, cancellationToken, requireOpen: false);
    }
}

/// <summary>What the writes of a release share (docs/features/fund-update.md R40, R41).</summary>
internal static class FundUpdateReleaseRules
{
    public const string DayMessage = $"QuarterEnd {MarketDataDates.FormatMessage}";
    public const string ExecutionMessage = "The execution is not a finished Fund Update of this fund and quarter.";

    public static bool IsDay(string? text) => MarketDataDates.Parse(text) is not null;

    public static User PersonOf(ICurrentUser currentUser) => currentUser.Person ?? throw new ForbiddenAccessException();

    /// <summary>R16: 404 for a day that is no quarter end of the fund, or one that has not come.</summary>
    public static async Task<DateOnly> QuarterEndAsync(
        IApplicationDbContext db, ManagedFund fund, string text, DateOnly today, CancellationToken cancellationToken)
    {
        var quarterEnd = MarketDataDates.Parse(text)!.Value;
        var state = await FundUpdateState.ReadAsync(db, fund, cancellationToken);
        return state.QuarterEnds(today).Contains(quarterEnd) ? quarterEnd : throw new NotFoundException("Fund update", text);
    }

    public static Task<FundUpdateRelease?> CurrentAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly quarterEnd, CancellationToken cancellationToken) =>
        db.FundUpdateReleases.SingleOrDefaultAsync(
            row => row.ManagedFundId == fund.Id && row.QuarterEnd == quarterEnd && row.ReplacedAt == null && row.WithdrawnAt == null, cancellationToken);
}
