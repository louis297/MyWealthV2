using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Portfolios;

public sealed class PortfolioLineDto
{
    public required Guid InstrumentId { get; init; }

    public required string Symbol { get; init; }

    public required string Name { get; init; }

    public required decimal TargetWeight { get; init; }

    public required int SortOrder { get; init; }
}

/// <summary>names-not-ids S2: the PublicId, the symbol and the name of the Instrument of a portfolio line, as stored
/// at the read.</summary>
public sealed record PortfolioLineInstrument(Guid PublicId, string Symbol, string Name);

public sealed class PortfolioDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    public required string Name { get; init; }

    public required string BaseCurrency { get; init; }

    public required bool IsActive { get; init; }

    public required decimal DriftAbsolute { get; init; }

    public required decimal DriftRelative { get; init; }

    public required decimal MinimumTrade { get; init; }

    public required decimal CashResidualPercent { get; init; }

    public required string RowVersion { get; init; }

    public required IReadOnlyList<PortfolioLineDto> Lines { get; init; }

    public static PortfolioDto From(
        Portfolio portfolio,
        Tenant tenant,
        IReadOnlyDictionary<int, PortfolioLineInstrument> instruments) => new()
    {
        Id = portfolio.PublicId,
        TenantId = tenant.PublicId,
        Name = portfolio.Name,
        BaseCurrency = portfolio.BaseCurrency,
        IsActive = portfolio.IsActive,
        DriftAbsolute = portfolio.DriftAbsolute,
        DriftRelative = portfolio.DriftRelative,
        MinimumTrade = portfolio.MinimumTrade,
        CashResidualPercent = portfolio.CashResidualPercent,
        RowVersion = Convert.ToBase64String(portfolio.RowVersion ?? []),
        Lines = portfolio.Lines
            .OrderBy(line => line.SortOrder)
            .Select(line => new PortfolioLineDto
            {
                InstrumentId = instruments[line.InstrumentId].PublicId,
                Symbol = instruments[line.InstrumentId].Symbol,
                Name = instruments[line.InstrumentId].Name,
                TargetWeight = line.TargetWeight,
                SortOrder = line.SortOrder
            })
            .ToList()
    };
}
