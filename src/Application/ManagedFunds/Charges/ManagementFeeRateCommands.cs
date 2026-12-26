using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R5: a management fee rate of a fund, from a day after today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class AddManagementFeeRateCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public decimal? RatePercent { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class AddManagementFeeRateCommandValidator : AbstractValidator<AddManagementFeeRateCommand>
{
    public AddManagementFeeRateCommandValidator()
    {
        RuleFor(command => command.EffectiveFrom).NotNull();
        RuleFor(command => command.RatePercent).IsManagementFeeRate();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class AddManagementFeeRateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<AddManagementFeeRateCommand, Guid>
{
    public async Task<Guid> Handle(AddManagementFeeRateCommand request, CancellationToken cancellationToken)
    {
        var id = Guid.Empty;
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var (effectiveFrom, today) = (request.EffectiveFrom!.Value, UnitPricingSettingsRules.Today(time));
            await ManagementFeeRateRules.EnsureDayAsync(db, fund, effectiveFrom, today, exceptId: null, token);
            var rate = ManagementFeeRate.From(fund, effectiveFrom, request.RatePercent!.Value, today);
            db.ManagementFeeRates.Add(rate);
            id = rate.PublicId;
        }, cancellationToken);
        return id;
    }
}

/// <summary>Fund-charges R5: replaces both fields of a pending rate.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeManagementFeeRateCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The rate from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid RateId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public decimal? RatePercent { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeManagementFeeRateCommandValidator : AbstractValidator<ChangeManagementFeeRateCommand>
{
    public ChangeManagementFeeRateCommandValidator()
    {
        RuleFor(command => command.EffectiveFrom).NotNull();
        RuleFor(command => command.RatePercent).IsManagementFeeRate();
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ChangeManagementFeeRateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ChangeManagementFeeRateCommand>
{
    public Task Handle(ChangeManagementFeeRateCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var rate = await ManagementFeeRateRules.FindAsync(db, fund, request.RateId, token);
            FundChargeWrites.EnsureCurrent(rate.RowVersion, request.RowVersion);
            var (effectiveFrom, today) = (request.EffectiveFrom!.Value, UnitPricingSettingsRules.Today(time));
            ManagementFeeRateRules.EnsurePending(rate, today);
            await ManagementFeeRateRules.EnsureDayAsync(db, fund, effectiveFrom, today, rate.Id, token);
            rate.Change(effectiveFrom, request.RatePercent!.Value, today);
        }, cancellationToken);
}

/// <summary>Fund-charges R5: deletes a pending rate.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteManagementFeeRateCommand(Guid FundId, Guid RateId, Guid? TenantId = null) : IRequest;

public class DeleteManagementFeeRateCommandValidator : AbstractValidator<DeleteManagementFeeRateCommand>
{
    public DeleteManagementFeeRateCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteManagementFeeRateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<DeleteManagementFeeRateCommand>
{
    public Task Handle(DeleteManagementFeeRateCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var rate = await ManagementFeeRateRules.FindAsync(db, fund, request.RateId, token);
            ManagementFeeRateRules.EnsurePending(rate, UnitPricingSettingsRules.Today(time));
            db.ManagementFeeRates.Remove(rate);
        }, cancellationToken);
}

/// <summary>What the writes of a rate share (R5).</summary>
internal static class ManagementFeeRateRules
{
    /// <summary>The tracked rate <paramref name="rateId"/> of the fund, else 404.</summary>
    public static async Task<ManagementFeeRate> FindAsync(
        IApplicationDbContext db, ManagedFund fund, Guid rateId, CancellationToken cancellationToken) =>
        await db.ManagementFeeRates.SingleOrDefaultAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == rateId, cancellationToken)
        ?? throw new NotFoundException("Management fee rate", rateId);

    /// <summary>409 <c>management_fee_rate_in_effect</c> once the first day of the rate has come.</summary>
    public static void EnsurePending(ManagementFeeRate rate, DateOnly today)
    {
        try
        {
            rate.EnsurePending(today);
        }
        catch (ManagementFeeRateInEffectException)
        {
            throw new ManagementFeeRateInEffectProblem();
        }
    }

    /// <summary>The first day is after today and no other rate of the fund starts on it.</summary>
    public static async Task EnsureDayAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly effectiveFrom, DateOnly today, int? exceptId, CancellationToken cancellationToken)
    {
        if (effectiveFrom <= today)
        {
            throw ManagedFundRules.Error(nameof(ManagementFeeRate.EffectiveFrom), ManagementFeeRate.EffectiveFromMessage);
        }

        if (await db.ManagementFeeRates.AsNoTracking().AnyAsync(
                row => row.ManagedFundId == fund.Id && row.EffectiveFrom == effectiveFrom && row.Id != (exceptId ?? 0), cancellationToken))
        {
            throw ManagedFundRules.Error(nameof(ManagementFeeRate.EffectiveFrom), ManagementFeeRate.SameDayMessage);
        }
    }

    /// <summary>R4: the shape of a rate.</summary>
    public static void IsManagementFeeRate<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.Must(percent => percent is { } value && ManagementFeeRate.IsRate(value)).WithMessage(ManagementFeeRate.RatePercentMessage);
}
