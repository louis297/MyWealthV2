using MyWealthV2.Application.Instruments;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Portfolios;

public sealed class PortfolioLineDto
{
    public required Guid InstrumentId { get; init; }

    public required string Symbol { get; init; }

    public required string Name { get; init; }

    public required decimal TargetWeight { get; init; }

    public required int SortOrder { get; init; }

    /// <summary>Portfolio-purpose R26: the asset category rows of the Instrument, as on the instrument item.</summary>
    public required IReadOnlyList<AssetCategoryDto> AssetCategories { get; init; }
}

/// <summary>names-not-ids S2, portfolio-purpose R25: the PublicId, the symbol, the name and the asset category rows of the
/// Instrument of a portfolio line, as stored at the read.</summary>
public sealed record PortfolioLineInstrument(
    Guid PublicId, string Symbol, string Name, IReadOnlyList<InstrumentAssetCategory> AssetCategories);

/// <summary>Portfolio-purpose R22: the part of a portfolio in one asset category, in percent.</summary>
public sealed record AssetShareDto(string Category, decimal Share);

/// <summary>Portfolio-purpose R22 to R24: the asset mix of a portfolio. The growth share is <c>null</c> while a part is not
/// categorised.</summary>
public sealed record AssetMixDto(IReadOnlyList<AssetShareDto> Categories, decimal NotCategorised, decimal? GrowthShare)
{
    public static AssetMixDto From(AssetMix mix) => new(
        mix.Shares.Select(row => new AssetShareDto(row.Category.ToString(), row.Share)).ToList(),
        mix.NotCategorised,
        mix.GrowthShare);
}

/// <summary>Portfolio-purpose R15, R26: a risk profile the firm says the portfolio suits, and whether it is on the firm's
/// current list.</summary>
public sealed record SuitedProfileDto(string Name, bool OnList);

/// <summary>Portfolio-purpose R20: who stated what the portfolio is for, with the name as it was then. The id is <c>null</c> for
/// a SystemAdmin, who has no Tenant.</summary>
public sealed record PurposeStatedByDto(Guid? Id, string Name);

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

    /// <summary>Portfolio-purpose R20: the person of that write, or <c>null</c> while nobody is known.</summary>
    public required PurposeStatedByDto? PurposeStatedBy { get; init; }

    /// <summary>Portfolio-purpose R25: worked out at the read from the target weights and the asset categories.</summary>
    public required AssetMixDto AssetMix { get; init; }

    /// <param name="riskProfiles">The current list of risk profiles of the portfolio's Tenant, in its order.</param>
    /// <param name="authors">The PublicId of each person who stated a purpose, by their internal id.</param>
    public static PortfolioDto From(
        Portfolio portfolio,
        Tenant tenant,
        IReadOnlyDictionary<int, PortfolioLineInstrument> instruments,
        IReadOnlyList<string> riskProfiles,
        IReadOnlyDictionary<int, Guid> authors) => new()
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
                SortOrder = line.SortOrder,
                AssetCategories = AssetCategoryDto.From(instruments[line.InstrumentId].AssetCategories)
            })
            .ToList(),
        Description = portfolio.Description,
        Objective = portfolio.Objective,
        SuitedProfiles = Suited(portfolio, riskProfiles),
        PurposeStatedAt = portfolio.PurposeStatedAt,
        PurposeStatedBy = portfolio.PurposeStatedByName is { } author
            ? new PurposeStatedByDto(portfolio.PurposeStatedByUserId is { } userId ? authors[userId] : null, author)
            : null,
        AssetMix = AssetMixDto.From(Domain.ValueObjects.AssetMix.Of(portfolio.Lines
            .Select(line => (line.TargetWeight, instruments[line.InstrumentId].AssetCategories))
            .ToList()))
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
