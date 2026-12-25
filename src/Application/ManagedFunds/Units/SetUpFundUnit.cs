using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.MarketData;
using MyWealthV2.Domain.Tax;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R4: sets up the units of a fund, once: the unit Instrument, the launch price and the first row of the
/// pricing settings. A missing setting takes its starting value (R9).</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class SetUpFundUnitCommand : IRequest<Guid>, IUnitPricingTermsInput
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Symbol { get; init; }

    public decimal? LaunchPrice { get; init; }

    public IReadOnlyList<string>? PricingWeekdays { get; init; }

    public decimal? PriceDecimals { get; init; }

    public decimal? UnitDecimals { get; init; }

    public decimal? PriceMoveLimitPercent { get; init; }

    public string? RowVersion { get; init; }
}

public sealed record CreatedFundUnitDto(Guid Id);

public class SetUpFundUnitCommandValidator : AbstractValidator<SetUpFundUnitCommand>
{
}

public class SetUpFundUnitCommandHandler : IRequestHandler<SetUpFundUnitCommand, Guid>
{
    public Task<Guid> Handle(SetUpFundUnitCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
