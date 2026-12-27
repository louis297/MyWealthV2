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
/// pricing settings. A missing setting takes its starting value (R9, fund-dealing R4).</summary>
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

    public string? CutOffTime { get; init; }

    public decimal? MinimumApplicationAmount { get; init; }

    public decimal? MinimumHoldingUnits { get; init; }

    public decimal? PricingErrorThresholdPercent { get; init; }

    public decimal? MinimumCompensationAmount { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public sealed record CreatedFundUnitDto(Guid Id);

public class SetUpFundUnitCommandValidator : AbstractValidator<SetUpFundUnitCommand>
{
    public SetUpFundUnitCommandValidator()
    {
        // R4: the fund is checked before the fields, so the handler checks the rest in the order of the rule.
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public partial class SetUpFundUnitCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, MarketDataConnections connections, TimeProvider time)
    : IRequestHandler<SetUpFundUnitCommand, Guid>
{
    public async Task<Guid> Handle(SetUpFundUnitCommand request, CancellationToken cancellationToken)
    {
        var fund = await ManagedFundRules.FindOwnAsync(db, currentUser, request.FundId, cancellationToken);
        ManagedFundRules.EnsureCurrent(fund, request.RowVersion);
        ManagedFundRules.Apply(fund.EnsureOpen);
        ManagedFundRules.Apply(fund.EnsureHasNoUnit);
        var symbol = await SymbolAsync(fund.TenantId, request.Symbol, cancellationToken);
        if (UnitPricingTermsInput.Failures(request, wholeRow: false) is { Count: > 0 } failures)
        {
            throw new ValidationException(failures);
        }

        var terms = UnitPricingTermsInput.Terms(request);
        UnitPricingSettingsRules.EnsureAmountFits(currencies, fund, terms);
        if (ManagedFund.LaunchPriceRefusal(request.LaunchPrice ?? 0m, terms.PriceDecimals) is { } refusal)
        {
            throw ManagedFundRules.Error(nameof(request.LaunchPrice), refusal);
        }

        // One save, so one database transaction. The row version of the fund refuses it when a run valued a day meanwhile.
        fund.SetUpUnit(request.LaunchPrice!.Value, terms.PriceDecimals);
        var unit = Instrument.CreateUnit(fund, symbol, TaxYear.Of(time.GetUtcNow()));
        db.Instruments.Add(unit);
        db.UnitPricingSettings.Add(UnitPricingSettings.First(fund, terms));
        await db.SaveChangesAsync(cancellationToken);
        return unit.PublicId;
    }

    /// <summary>R5: shaped as any symbol, not one that a market data connection prices, and free in the Tenant.</summary>
    private async Task<string> SymbolAsync(int tenantId, string? value, CancellationToken cancellationToken)
    {
        var symbol = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!SymbolPattern().IsMatch(symbol))
        {
            throw ManagedFundRules.Error(nameof(SetUpFundUnitCommand.Symbol), "Symbol must be 1 to 32 characters in [A-Z0-9.-].");
        }

        if (connections.All.FirstOrDefault(connection => symbol.EndsWith(connection.SymbolSuffix, StringComparison.OrdinalIgnoreCase)) is { } served)
        {
            throw ManagedFundRules.Error(
                nameof(SetUpFundUnitCommand.Symbol),
                $"A symbol that ends in {served.SymbolSuffix.ToUpperInvariant()} is priced by a market data connection.");
        }

        if (await db.Instruments.AsNoTracking().AnyAsync(row => row.TenantId == tenantId && row.Symbol == symbol, cancellationToken))
        {
            throw ManagedFundRules.Error(nameof(SetUpFundUnitCommand.Symbol), "Symbol must be unique inside the tenant.");
        }

        return symbol;
    }

    [GeneratedRegex(@"^[A-Z0-9.-]{1,32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SymbolPattern();
}
