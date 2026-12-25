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
}

public class AddUnitPricingSettingsCommandValidator : AbstractValidator<AddUnitPricingSettingsCommand>
{
}

public class AddUnitPricingSettingsCommandHandler : IRequestHandler<AddUnitPricingSettingsCommand, Guid>
{
    public Task<Guid> Handle(AddUnitPricingSettingsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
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

    public string? RowVersion { get; init; }
}

public class ChangeUnitPricingSettingsCommandValidator : AbstractValidator<ChangeUnitPricingSettingsCommand>
{
}

public class ChangeUnitPricingSettingsCommandHandler : IRequestHandler<ChangeUnitPricingSettingsCommand>
{
    public Task Handle(ChangeUnitPricingSettingsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-units R11: deletes a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteUnitPricingSettingsCommand(Guid FundId, Guid SettingsId) : IRequest;

public class DeleteUnitPricingSettingsCommandHandler : IRequestHandler<DeleteUnitPricingSettingsCommand>
{
    public Task Handle(DeleteUnitPricingSettingsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
