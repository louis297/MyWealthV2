using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R28: the tax settings of a fund. <c>State</c> is <c>InEffect</c> or <c>Pending</c>. The attribution period and
/// the calculation option are the same for every fund (R4) and are not stored.</summary>
public sealed record FundTaxSettingsDto(
    Guid Id,
    DateOnly MultiRatePieFrom,
    string State,
    string AttributionPeriod,
    string CalculationOption,
    DateOnly? IncomeThrough,
    FundIncomeWaitDto? WaitingFor,
    UnitPricePersonDto StatedBy,
    DateTimeOffset StatedAt,
    string RowVersion);

/// <summary>Fund-income R21: the day that is not worked out, and the Instruments that nobody has classified for its tax year.</summary>
public sealed record FundIncomeWaitDto(DateOnly Date, IReadOnlyList<FundIncomeInstrumentDto> Instruments);

public sealed record FundIncomeInstrumentDto(Guid InstrumentId, string Symbol, string Name);

public sealed record CreatedFundTaxSettingsDto(Guid Id);

/// <summary>Fund-income R28: the tax settings of the fund; 404 when it has none.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxSettingsQuery(Guid FundId, Guid? TenantId = null) : IRequest<FundTaxSettingsDto>;

public class GetFundTaxSettingsQueryValidator : AbstractValidator<GetFundTaxSettingsQuery>
{
    public GetFundTaxSettingsQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundTaxSettingsQueryHandler
    : IRequestHandler<GetFundTaxSettingsQuery, FundTaxSettingsDto>
{
    public Task<FundTaxSettingsDto> Handle(GetFundTaxSettingsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
