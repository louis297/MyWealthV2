using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Portfolios.Queries.GetPortfolioById;

[Authorize(Policy = Policies.PortfoliosRead)]
public record GetPortfolioByIdQuery(Guid Id) : IRequest<PortfolioDto>;

public class GetPortfolioByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetPortfolioByIdQuery, PortfolioDto>
{
    public async Task<PortfolioDto> Handle(GetPortfolioByIdQuery request, CancellationToken cancellationToken)
    {
        var query = db.Portfolios
            .Include(portfolio => portfolio.Lines)
            .Where(portfolio => portfolio.PublicId == request.Id);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(portfolio => portfolio.TenantId == currentUser.TenantId);
        }

        var portfolio = await query.SingleOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException("Portfolio", request.Id);
        var tenant = await db.Tenants.SingleAsync(row => row.Id == portfolio.TenantId, cancellationToken);
        var instruments = await LineInstrumentsAsync(db, portfolio.Lines.Select(line => line.InstrumentId), cancellationToken);
        await LoadSuitedProfilesAsync(db, [portfolio.Id], cancellationToken);
        var riskProfiles = await CurrentRiskProfiles.NamesAsync(db, portfolio.TenantId, cancellationToken);
        var authors = await PurposeAuthorsAsync(db, [portfolio], cancellationToken);
        return PortfolioDto.From(portfolio, tenant, instruments, riskProfiles, authors);
    }

    /// <summary>Portfolio-purpose R26: completes the tracked portfolios with their suited profiles. A query of its own: one with
    /// the lines would return every line once per name.</summary>
    internal static Task LoadSuitedProfilesAsync(
        IApplicationDbContext db, IReadOnlyList<int> portfolioIds, CancellationToken cancellationToken) =>
        db.PortfolioSuitedProfiles.Where(row => portfolioIds.Contains(row.PortfolioId)).LoadAsync(cancellationToken);

    /// <summary>Portfolio-purpose R20: the PublicId of each person who stated the purpose of one of the portfolios, by their
    /// internal id. The names are on the portfolios, as they were then.</summary>
    internal static async Task<Dictionary<int, Guid>> PurposeAuthorsAsync(
        IApplicationDbContext db, IEnumerable<Portfolio> portfolios, CancellationToken cancellationToken)
    {
        var ids = portfolios.Select(portfolio => portfolio.PurposeStatedByUserId).OfType<int>().Distinct().ToList();
        return ids.Count == 0
            ? []
            : await db.Users.AsNoTracking()
                .Where(user => ids.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
    }

    /// <summary>The Instruments of the lines, disabled ones too (names-not-ids S2).</summary>
    internal static async Task<Dictionary<int, PortfolioLineInstrument>> LineInstrumentsAsync(
        IApplicationDbContext db,
        IEnumerable<int> instrumentIds,
        CancellationToken cancellationToken)
    {
        var ids = instrumentIds.Distinct().ToList();
        return await db.Instruments.AsNoTracking()
            .Include(instrument => instrument.AssetCategories)
            .Where(instrument => ids.Contains(instrument.Id))
            .ToDictionaryAsync(
                instrument => instrument.Id,
                instrument => new PortfolioLineInstrument(
                    instrument.PublicId, instrument.Symbol, instrument.Name, instrument.AssetCategories),
                cancellationToken);
    }
}
