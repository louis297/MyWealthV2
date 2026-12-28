using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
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
    public static FundKeyPersonDto Of(FundKeyPerson person) => new(
        person.Name, person.Title, person.PositionSince,
        person.OtherTitle is null
            ? null
            : new FundOtherPositionDto(person.OtherTitle, person.OtherOrganisation!, person.OtherMonths!.Value, person.OtherIsCurrent!.Value));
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

public class GetFundUpdateSettingsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundUpdateSettingsQuery, FundUpdateSettingsDto>
{
    public async Task<FundUpdateSettingsDto> Handle(GetFundUpdateSettingsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        return await FundUpdateSettingsReader.ItemAsync(
            db, await FundUpdateSettingsReader.FindAsync(db, fund.TenantId, fund.Id, cancellationToken), cancellationToken);
    }
}

internal static class FundUpdateSettingsReader
{
    /// <summary>The settings of a fund with the people in their order; none for a fund that has no record.</summary>
    public static Task<FundUpdateSettings?> FindAsync(IApplicationDbContext db, int tenantId, int fundId, CancellationToken cancellationToken) =>
        db.FundUpdateSettings.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.KeyPersonnel.OrderBy(person => person.Position))
            .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.ManagedFundId == fundId, cancellationToken);

    /// <summary>R46: the <paramref name="settings"/> as they are read, or the empty record of a fund that has none.</summary>
    public static async Task<FundUpdateSettingsDto> ItemAsync(
        IApplicationDbContext db, FundUpdateSettings? settings, CancellationToken cancellationToken)
    {
        if (settings is null)
        {
            return new FundUpdateSettingsDto(null, null, null, null, null, null, [], null, false, null, null, null);
        }

        var updatedBy = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == settings.TenantId && user.Id == settings.UpdatedByUserId)
            .Select(user => user.PublicId)
            .SingleAsync(cancellationToken);
        return new FundUpdateSettingsDto(
            settings.SchemeName, settings.Description, settings.RiskProfileUrl, settings.OfferRegisterUrl, settings.CurrencyHedging, settings.Notes,
            [.. settings.KeyPersonnel.Select(FundKeyPersonDto.Of)],
            settings.StatedRiskCategory is { } category ? new StatedRiskCategoryDto(category, settings.StatedRiskBasis!) : null,
            settings.PreparedUnderActStated, new UnitPricePersonDto(updatedBy, settings.UpdatedByName), settings.UpdatedAt,
            Convert.ToBase64String(settings.RowVersion ?? []));
    }
}
