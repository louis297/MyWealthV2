using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R46: the fund update settings of a fund. A fund with no record has every field empty, and no
/// <c>RowVersion</c>.</summary>
public sealed record FundUpdateSettingsDto(
    string? SchemeName,
    string? Description,
    string? RiskProfileUrl,
    string? OfferRegisterUrl,
    string? CurrencyHedging,
    string? Notes,
    IReadOnlyList<FundKeyPersonDto> KeyPersonnel,
    StatedRiskCategoryDto? StatedRiskCategory,
    bool PreparedUnderActStated,
    UnitPricePersonDto? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    string? RowVersion);

/// <summary>Fund-update R6.</summary>
public sealed record FundKeyPersonDto(string Name, string Position, DateOnly PositionSince, FundOtherPositionDto? OtherPosition)
{
    public static FundKeyPersonDto Of(FundKeyPerson person) => throw new NotImplementedException();
}

public sealed record FundOtherPositionDto(string Title, string Organisation, int Months, bool Current);

/// <summary>Fund-update R27.</summary>
public sealed record StatedRiskCategoryDto(int Category, string Basis);

/// <summary>Fund-update R46: the fund update settings of a fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundUpdateSettingsQuery(Guid FundId, Guid? TenantId = null) : IRequest<FundUpdateSettingsDto>;

public class GetFundUpdateSettingsQueryValidator : AbstractValidator<GetFundUpdateSettingsQuery>
{
    public GetFundUpdateSettingsQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundUpdateSettingsQueryHandler
    : IRequestHandler<GetFundUpdateSettingsQuery, FundUpdateSettingsDto>
{
    public Task<FundUpdateSettingsDto> Handle(GetFundUpdateSettingsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
