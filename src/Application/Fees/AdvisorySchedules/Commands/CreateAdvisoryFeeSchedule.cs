using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Commands;

/// <summary>Create an advisory fee schedule row (advisory-fee-accrual R2, R3, R6).</summary>
[Authorize(Policy = Policies.FeesManage)]
public class CreateAdvisoryFeeScheduleCommand : IRequest<Guid>
{
    public Guid? TenantId { get; init; }

    public string? Currency { get; init; }

    public DateOnly? EffectiveFrom { get; init; }

    public List<FeeBandInput>? Bands { get; init; }
}

public class CreateAdvisoryFeeScheduleCommandValidator : AbstractValidator<CreateAdvisoryFeeScheduleCommand>
{
    public CreateAdvisoryFeeScheduleCommandValidator(ICurrentUser currentUser)
    {
        RuleFor(command => command.Currency).NotEmpty();
        RuleFor(command => command.EffectiveFrom).NotNull();
        RuleFor(command => command.Bands).NotNull();
        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(command => command.TenantId).NotEmpty().WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(command => command.TenantId)
                .Must(tenantId => tenantId is null)
                .WithMessage("TenantId cannot be set.");
        });
    }
}

public class CreateAdvisoryFeeScheduleCommandHandler(
    IApplicationDbContext db,
    ICurrencyCatalog catalog,
    ICurrentUser currentUser,
    TimeProvider time)
    : IRequestHandler<CreateAdvisoryFeeScheduleCommand, Guid>
{
    public async Task<Guid> Handle(CreateAdvisoryFeeScheduleCommand request, CancellationToken cancellationToken)
    {
        var tenant = await PortfolioTenant.ResolveAsync(db, currentUser, request.TenantId, cancellationToken);
        if (!tenant.IsActive)
        {
            throw new TargetDisabledException(
                "tenant",
                tenant.PublicId,
                "Tenant is disabled",
                "Cannot create an advisory fee schedule while the tenant is disabled. Enable the tenant first.");
        }

        var currency = catalog.TryGet(request.Currency!.Trim());
        if (currency is null || !currency.IsActive)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(CreateAdvisoryFeeScheduleCommand.Currency), "Currency must be an enabled catalog code.")
            ]);
        }

        var failures = TradeFeeScheduleRules.CheckBands(request.Bands, currency.DecimalPlaces);
        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var effectiveFrom = request.EffectiveFrom!.Value;
        var today = AdvisoryFeeScheduleRules.Today(time);
        AdvisoryFeeScheduleRules.EnsureAfterToday(effectiveFrom, today);
        await AdvisoryFeeScheduleRules.EnsureDateFreeAsync(db, tenant.Id, currency.Code, effectiveFrom, null, cancellationToken);

        AdvisoryFeeSchedule schedule;
        try
        {
            schedule = AdvisoryFeeSchedule.Create(tenant.Id, currency, effectiveFrom, TradeFeeScheduleRules.ToBands(request.Bands!), today);
        }
        catch (DomainException exception)
        {
            throw new ValidationException([new ValidationFailure(nameof(CreateAdvisoryFeeScheduleCommand.Bands), exception.Message)]);
        }

        db.AdvisoryFeeSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
        return schedule.PublicId;
    }
}
