using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R11: a row of pricing settings of a fund with a unit, from a day after today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class AddUnitPricingSettingsCommand : IRequest<Guid>, IUnitPricingTermsInput
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public IReadOnlyList<string>? PricingWeekdays { get; init; }

    public decimal? PriceDecimals { get; init; }

    public decimal? UnitDecimals { get; init; }

    public decimal? PriceMoveLimitPercent { get; init; }

    public string? CutOffTime { get; init; }

    public decimal? MinimumApplicationAmount { get; init; }

    public decimal? MinimumHoldingUnits { get; init; }

    public decimal? PricingErrorThresholdPercent { get; init; }

    public decimal? MinimumCompensationAmount { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class AddUnitPricingSettingsCommandValidator : AbstractValidator<AddUnitPricingSettingsCommand>
{
    public AddUnitPricingSettingsCommandValidator()
    {
        RuleFor(command => command.EffectiveFrom).NotNull();
        RuleFor(command => command).Custom((command, context) =>
            UnitPricingTermsInput.Failures(command, wholeRow: true).ForEach(context.AddFailure));
        this.RefuseTenant(command => command.TenantId);
    }
}

public class AddUnitPricingSettingsCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<AddUnitPricingSettingsCommand, Guid>
{
    public async Task<Guid> Handle(AddUnitPricingSettingsCommand request, CancellationToken cancellationToken)
    {
        var fund = await UnitPricingSettingsRules.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var (effectiveFrom, terms, today) =
            (request.EffectiveFrom!.Value, UnitPricingTermsInput.Terms(request), UnitPricingSettingsRules.Today(time));
        await UnitPricingSettingsRules.EnsureFitsAsync(db, currencies, fund, effectiveFrom, terms, today, exceptId: null, cancellationToken);
        var row = UnitPricingSettings.From(fund, effectiveFrom, terms, today);
        db.UnitPricingSettings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.PublicId;
    }
}

/// <summary>Fund-units R11: replaces the whole of a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeUnitPricingSettingsCommand : IRequest, IUnitPricingTermsInput
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The row from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid SettingsId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public IReadOnlyList<string>? PricingWeekdays { get; init; }

    public decimal? PriceDecimals { get; init; }

    public decimal? UnitDecimals { get; init; }

    public decimal? PriceMoveLimitPercent { get; init; }

    public string? CutOffTime { get; init; }

    public decimal? MinimumApplicationAmount { get; init; }

    public decimal? MinimumHoldingUnits { get; init; }

    public decimal? PricingErrorThresholdPercent { get; init; }

    public decimal? MinimumCompensationAmount { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }

    public string? RowVersion { get; init; }
}

public class ChangeUnitPricingSettingsCommandValidator : AbstractValidator<ChangeUnitPricingSettingsCommand>
{
    public ChangeUnitPricingSettingsCommandValidator()
    {
        RuleFor(command => command.EffectiveFrom).NotNull();
        RuleFor(command => command).Custom((command, context) =>
            UnitPricingTermsInput.Failures(command, wholeRow: true).ForEach(context.AddFailure));
        this.RefuseTenant(command => command.TenantId);
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class ChangeUnitPricingSettingsCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<ChangeUnitPricingSettingsCommand>
{
    public async Task Handle(ChangeUnitPricingSettingsCommand request, CancellationToken cancellationToken)
    {
        var fund = await UnitPricingSettingsRules.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await UnitPricingSettingsRules.FindAsync(db, fund, request.SettingsId, cancellationToken);
        if (!string.Equals(Convert.ToBase64String(row.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var (effectiveFrom, terms, today) =
            (request.EffectiveFrom!.Value, UnitPricingTermsInput.Terms(request), UnitPricingSettingsRules.Today(time));
        if (row.IsInEffect(today))
        {
            throw new UnitPricingSettingsInEffectProblem();
        }

        await UnitPricingSettingsRules.EnsureFitsAsync(db, currencies, fund, effectiveFrom, terms, today, row.Id, cancellationToken);
        row.Change(fund, effectiveFrom, terms, today);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Fund-units R11: deletes a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteUnitPricingSettingsCommand(Guid FundId, Guid SettingsId, Guid? TenantId = null) : IRequest;

public class DeleteUnitPricingSettingsCommandValidator : AbstractValidator<DeleteUnitPricingSettingsCommand>
{
    public DeleteUnitPricingSettingsCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteUnitPricingSettingsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<DeleteUnitPricingSettingsCommand>
{
    public async Task Handle(DeleteUnitPricingSettingsCommand request, CancellationToken cancellationToken)
    {
        var fund = await UnitPricingSettingsRules.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await UnitPricingSettingsRules.FindAsync(db, fund, request.SettingsId, cancellationToken);
        try
        {
            row.EnsurePending(UnitPricingSettingsRules.Today(time));
        }
        catch (UnitPricingSettingsInEffectException)
        {
            throw new UnitPricingSettingsInEffectProblem();
        }

        db.UnitPricingSettings.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }
}
