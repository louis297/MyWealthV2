using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Instruments;

public sealed class InstrumentDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    public required string Symbol { get; init; }

    public required string Name { get; init; }

    public required string QuoteCurrency { get; init; }

    public required bool IsActive { get; init; }

    public required string RowVersion { get; init; }

    /// <summary>Simulated instruments R6: the connection that serves the symbol, or <c>null</c>.</summary>
    public string? MarketDataConnection { get; init; }

    /// <summary>Fund-units R5: the managed fund the Instrument is the unit of, or <c>null</c>.</summary>
    public Guid? ManagedFundId { get; init; }

    public string? ManagedFundName { get; init; }

    /// <summary>Instrument-tax-attributes R21: the issuer country, or <c>null</c>.</summary>
    public string? IssuerCountry { get; init; }

    /// <summary>Instrument-tax-attributes R21: every FIF treatment row, sorted by tax year.</summary>
    public IReadOnlyList<FifTreatmentDto> FifTreatments { get; init; } = [];

    /// <summary>Portfolio-purpose R10: every asset category row, in the order of the categories; empty when not categorised.</summary>
    public IReadOnlyList<AssetCategoryDto> AssetCategories { get; init; } = [];

    /// <summary>Portfolio-purpose R10: the note of the asset categories, or <c>null</c>.</summary>
    public string? AssetCategoryNote { get; init; }

    /// <summary><paramref name="fund"/> is the managed fund of a unit Instrument. No connection serves a unit, whatever its
    /// symbol ends with (fund-units R5, R7).</summary>
    public static InstrumentDto From(Instrument instrument, Tenant tenant, string? marketDataConnection = null, ManagedFund? fund = null) => new()
    {
        Id = instrument.PublicId,
        TenantId = tenant.PublicId,
        Symbol = instrument.Symbol,
        Name = instrument.Name,
        QuoteCurrency = instrument.QuoteCurrency,
        IsActive = instrument.IsActive,
        RowVersion = Convert.ToBase64String(instrument.RowVersion ?? []),
        MarketDataConnection = instrument.IsFundUnit ? null : marketDataConnection,
        ManagedFundId = fund?.PublicId,
        ManagedFundName = fund?.Name,
        IssuerCountry = instrument.IssuerCountry,
        FifTreatments = instrument.FifTreatments
            .OrderBy(row => row.TaxYear)
            .Select(row => new FifTreatmentDto(row.TaxYear, row.Treatment.ToString(), row.Note))
            .ToList(),
        AssetCategories = AssetCategoryDto.From(instrument.AssetCategories),
        AssetCategoryNote = instrument.AssetCategoryNote
    };
}

/// <summary>One FIF treatment row of the instrument item: the treatment by name.</summary>
public sealed record FifTreatmentDto(int TaxYear, string Treatment, string? Note);
