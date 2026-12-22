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

/// <summary>Portfolio-purpose R15, R26: a risk profile the firm says the portfolio suits, and whether it is on the firm's
/// current list.</summary>
public sealed record SuitedProfileDto(string Name, bool OnList);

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

    /// <summary>Portfolio-purpose R13: what the portfolio is, or <c>null</c>.</summary>
    public required string? Description { get; init; }

    /// <summary>Portfolio-purpose R13: what the portfolio aims at, or <c>null</c>.</summary>
    public required string? Objective { get; init; }

    /// <summary>Portfolio-purpose R26: those on the firm's list in its order, then the others by name.</summary>
    public required IReadOnlyList<SuitedProfileDto> SuitedProfiles { get; init; }

    /// <summary>Portfolio-purpose R20: the last write of the purpose, or <c>null</c>.</summary>
    public required DateTimeOffset? PurposeStatedAt { get; init; }

    /// <param name="riskProfiles">The current list of risk profiles of the portfolio's Tenant, in its order.</param>
    public static PortfolioDto From(
        Portfolio portfolio,
        Tenant tenant,
        IReadOnlyDictionary<int, PortfolioLineInstrument> instruments,
        IReadOnlyList<string> riskProfiles) => new()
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
            .ToList(),
        Description = portfolio.Description,
        Objective = portfolio.Objective,
        SuitedProfiles = Suited(portfolio, riskProfiles),
        PurposeStatedAt = portfolio.PurposeStatedAt
    };

    private static List<SuitedProfileDto> Suited(Portfolio portfolio, IReadOnlyList<string> riskProfiles)
    {
        var places = riskProfiles
            .Select((name, place) => (name, place))
            .ToDictionary(entry => entry.name, entry => entry.place, StringComparer.OrdinalIgnoreCase);
        return portfolio.SuitedProfiles
            .OrderBy(row => places.GetValueOrDefault(row.Name, int.MaxValue))
            .ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .Select(row => new SuitedProfileDto(row.Name, places.ContainsKey(row.Name)))
            .ToList();
    }
}
