using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.NetWorth.Queries.GetFundsUnderManagement;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Fees.Income.Queries.GetFeeIncome;

/// <summary>Fee-income-report R1, R3, R19: the fee income of the caller's scope over a period.</summary>
[Authorize(Policy = Policies.FeesRead)]
public record GetFeeIncomeQuery(Guid? TenantId = null, string? From = null, string? To = null) : IRequest<FeeIncomeDto>;

/// <summary>R3: the period of fee income. Both days are required and kept as asked.</summary>
public static class FeeIncomePeriod
{
    public const int MaxDays = 366;
    public const string ToAfterLastFinalDayMessage = "Fee income can be read only up to the day before yesterday.";
    public const string FromAfterToMessage = "From must not be after To.";
    public const string TooLongMessage = "A period covers at most 366 days.";
}

public class GetFeeIncomeQueryValidator : AbstractValidator<GetFeeIncomeQuery>
{
    public GetFeeIncomeQueryValidator(ICurrentUser currentUser, TimeProvider time)
    {
        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).NotEmpty().WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).Must(tenantId => tenantId is null).WithMessage("TenantId cannot be set.");
        });

        RuleFor(query => query.From).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("From is required.")
            .Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("To is required.")
            .Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}")
            .Must(to => MarketDataDates.Parse(to) <= FundsUnderManagementRange.LastFinalDay(time))
            .WithMessage(FeeIncomePeriod.ToAfterLastFinalDayMessage);
        When(query => MarketDataDates.Parse(query.From) is not null && MarketDataDates.Parse(query.To) is not null, () =>
        {
            RuleFor(query => query.From)
                .Must((query, _) => MarketDataDates.Parse(query.From) <= MarketDataDates.Parse(query.To))
                .WithMessage(FeeIncomePeriod.FromAfterToMessage)
                .Must((query, _) => MarketDataDates.Parse(query.From) is not { } from || MarketDataDates.Parse(query.To) is not { } to
                                    || from > to || to.DayNumber - from.DayNumber < FeeIncomePeriod.MaxDays)
                .WithMessage(FeeIncomePeriod.TooLongMessage);
        });
    }
}

/// <summary>R1, R2: the Tenant and the Custodial accounts of the caller's scope, with an entry per Adviser for a
/// TenantAdmin and a SystemAdmin.</summary>
public class GetFeeIncomeQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, IFeeIncome feeIncome)
    : IRequestHandler<GetFeeIncomeQuery, FeeIncomeDto>
{
    public async Task<FeeIncomeDto> Handle(GetFeeIncomeQuery request, CancellationToken cancellationToken)
    {
        var tenant = await FundsUnderManagementScope.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        var scope = FundsUnderManagementScope.Accounts(db, currentUser, tenant.Id);
        var byAdviser = currentUser.Role is UserRole.TenantAdmin or UserRole.SystemAdmin;
        var read = await feeIncome.ForPeriodAsync(
            tenant, scope, MarketDataDates.Parse(request.From)!.Value, MarketDataDates.Parse(request.To)!.Value, byAdviser, cancellationToken);
        return FeeIncomeMapping.ToDto(read);
    }
}
