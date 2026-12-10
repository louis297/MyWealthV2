using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.NetWorth.Queries.GetFundsUnderManagement;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.NetWorth.Queries.GetFundsUnderManagementMovement;

/// <summary>Funds-under-management-report R1, R3, R19: the movement of funds under management of the caller's scope.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetFundsUnderManagementMovementQuery(Guid? TenantId = null, string? From = null, string? To = null)
    : IRequest<FundsUnderManagementMovementDto>;

/// <summary>R3: the period of a movement. Both days are required and kept as asked.</summary>
public static class FundsUnderManagementMovementPeriod
{
    public const int MaxDays = 366;
    public const string ToAfterLastFinalDayMessage = "The movement of funds under management can be read only up to the day before yesterday.";
    public const string FromAfterToMessage = "From must not be after To.";
    public const string TooLongMessage = "A period covers at most 366 days.";
}

public class GetFundsUnderManagementMovementQueryValidator : AbstractValidator<GetFundsUnderManagementMovementQuery>
{
    public GetFundsUnderManagementMovementQueryValidator(ICurrentUser currentUser, TimeProvider time)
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
            .WithMessage(FundsUnderManagementMovementPeriod.ToAfterLastFinalDayMessage);
        When(query => MarketDataDates.Parse(query.From) is not null && MarketDataDates.Parse(query.To) is not null, () =>
        {
            RuleFor(query => query.From)
                .Must((query, _) => MarketDataDates.Parse(query.From) <= MarketDataDates.Parse(query.To))
                .WithMessage(FundsUnderManagementMovementPeriod.FromAfterToMessage)
                .Must((query, _) => MarketDataDates.Parse(query.From) is not { } from || MarketDataDates.Parse(query.To) is not { } to
                                    || from > to || to.DayNumber - from.DayNumber < FundsUnderManagementMovementPeriod.MaxDays)
                .WithMessage(FundsUnderManagementMovementPeriod.TooLongMessage);
        });
    }
}

public class GetFundsUnderManagementMovementQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog currencies,
    IFundsUnderManagementMovement movement) : IRequestHandler<GetFundsUnderManagementMovementQuery, FundsUnderManagementMovementDto>
{
    public async Task<FundsUnderManagementMovementDto> Handle(GetFundsUnderManagementMovementQuery request, CancellationToken cancellationToken)
    {
        var tenant = await FundsUnderManagementScope.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        var scope = FundsUnderManagementScope.Accounts(db, currentUser, tenant.Id);
        var byAdviser = currentUser.Role is UserRole.TenantAdmin or UserRole.SystemAdmin;
        var read = await movement.ForPeriodAsync(
            tenant, scope, MarketDataDates.Parse(request.From)!.Value, MarketDataDates.Parse(request.To)!.Value, byAdviser, cancellationToken);
        return FundsUnderManagementMovementMapping.ToDto(read, Places);
    }

    private int Places(string currency) =>
        currencies.TryGet(currency)?.DecimalPlaces
        ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");
}
