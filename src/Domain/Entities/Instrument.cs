using MyWealthV2.Domain.Instruments;

namespace MyWealthV2.Domain.Entities;

public class Instrument : BaseAuditableEntity
{
    private readonly List<InstrumentFifTreatment> _fifTreatments = [];
    private readonly List<InstrumentAssetCategory> _assetCategories = [];

    private Instrument()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public string Symbol { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string QuoteCurrency { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>Fund-units R3: the managed fund this Instrument is the unit of; <c>null</c> on every other one. Never
    /// changes.</summary>
    public int? ManagedFundId { get; private set; }

    /// <summary>Fund-units R3: the unit of a managed fund, which only its fund issues, cancels, prices and renames.</summary>
    public bool IsFundUnit => ManagedFundId is not null;

    /// <summary>Instrument-tax-attributes R4: the country the issuer is tax resident in, or none.</summary>
    public string? IssuerCountry { get; private set; }

    /// <summary>Instrument-tax-attributes R9: the FIF treatment rows, at most one per tax year.</summary>
    public IReadOnlyList<InstrumentFifTreatment> FifTreatments => _fifTreatments;

    /// <summary>Portfolio-purpose R4: the asset categories, at most one row per category. No row means not categorised.</summary>
    public IReadOnlyList<InstrumentAssetCategory> AssetCategories => _assetCategories;

    /// <summary>Portfolio-purpose R6: where the asset categories come from, or what the asset is.</summary>
    public string? AssetCategoryNote { get; private set; }

    public static Instrument Create(
        int tenantId,
        string symbol,
        string name,
        Currency quoteCurrency,
        Guid? publicId = null)
    {
        EnsureQuoteCurrency(quoteCurrency);

        var instrument = new Instrument
        {
            TenantId = tenantId,
            Symbol = NormaliseSymbol(symbol),
            Name = NormaliseName(name),
            QuoteCurrency = quoteCurrency.Code,
            PublicId = publicId ?? Guid.NewGuid(),
            IsActive = true
        };
        instrument.AddDomainEvent(new InstrumentCreated(instrument));
        return instrument;
    }

    /// <summary>Fund-units R5: the unit of <paramref name="fund"/>: its name, quoted in its base currency, active, of an
    /// issuer in New Zealand and <see cref="FifTreatment.NotForeign"/> for <paramref name="taxYear"/>. Raises no event
    /// (R49).</summary>
    public static Instrument CreateUnit(ManagedFund fund, string symbol, int taxYear, Guid? publicId = null)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var unit = new Instrument
        {
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            Symbol = NormaliseSymbol(symbol),
            Name = NormaliseName(fund.Name),
            QuoteCurrency = fund.BaseCurrency.Trim(),
            PublicId = publicId ?? Guid.NewGuid(),
            IsActive = true
        };
        unit.SetTaxAttributes(Countries.NewZealand, [new FifTreatmentInput(taxYear, FifTreatment.NotForeign, null)], taxYear);
        return unit;
    }

    /// <summary>Fund-units R5: the name of a unit follows the name of its fund.</summary>
    public void RenameForFund(string name)
    {
        if (!IsFundUnit)
        {
            throw new DomainException("Only the unit of a managed fund takes the name of a fund.");
        }

        Name = NormaliseName(name);
    }

    public void Rename(string? name, string? symbol)
    {
        EnsureNotFundUnit();
        if (name is not null)
        {
            Name = NormaliseName(name);
        }

        if (symbol is not null)
        {
            Symbol = NormaliseSymbol(symbol);
        }
    }

    public void Disable()
    {
        EnsureNotFundUnit();
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        AddDomainEvent(new InstrumentDisabled(this));
    }

    public void Enable()
    {
        EnsureNotFundUnit();
        if (IsActive)
        {
            return;
        }

        IsActive = true;
        AddDomainEvent(new InstrumentEnabled(this));
    }

    /// <summary>
    /// Instrument-tax-attributes R5, R9, R12, R16: replaces the issuer country and every FIF treatment row with what
    /// the caller states. Raises no event (R20).
    /// </summary>
    public void SetTaxAttributes(string? issuerCountry, IReadOnlyList<FifTreatmentInput> rows, int latestTaxYear)
    {
        if (TaxAttributeRefusals(issuerCountry, rows, latestTaxYear) is [var first, ..])
        {
            throw new DomainException(first.Message);
        }

        IssuerCountry = NormaliseCountry(issuerCountry);

        var stated = rows.ToDictionary(row => row.TaxYear);
        _fifTreatments.RemoveAll(row => !stated.ContainsKey(row.TaxYear));
        foreach (var row in rows)
        {
            var note = NormaliseNote(row.Note);
            if (_fifTreatments.Find(existing => existing.TaxYear == row.TaxYear) is { } existing)
            {
                existing.Set(row.Treatment, note);
            }
            else
            {
                _fifTreatments.Add(InstrumentFifTreatment.Create(TenantId, row.TaxYear, row.Treatment, note));
            }
        }

        _fifTreatments.Sort((left, right) => left.TaxYear.CompareTo(right.TaxYear));
    }

    /// <summary>
    /// Instrument-tax-attributes R10, R11: the treatment of a tax year. The latest row not after the year stands for
    /// it, unless that row is an exemption for an earlier year. No such row → <see cref="FifTreatment.NotClassified"/>.
    /// </summary>
    public FifTreatment FifTreatmentFor(int taxYear) =>
        FifTreatmentRowFor(taxYear)?.Treatment ?? FifTreatment.NotClassified;

    /// <summary>R11, R28: the row <see cref="FifTreatmentFor"/> took its answer from, or none when not classified.</summary>
    public InstrumentFifTreatment? FifTreatmentRowFor(int taxYear)
    {
        var row = _fifTreatments.Where(candidate => candidate.TaxYear <= taxYear).MaxBy(candidate => candidate.TaxYear);
        if (row is null || (row.TaxYear != taxYear && row.Treatment.IsExemption()))
        {
            return null;
        }

        return row;
    }

    /// <summary>R5, R9, R12: every reason the tax attributes cannot be stored, keyed by field; empty when they can.</summary>
    public static IReadOnlyList<TaxAttributeRefusal> TaxAttributeRefusals(
        string? issuerCountry,
        IReadOnlyList<FifTreatmentInput> rows,
        int latestTaxYear)
    {
        var refusals = new List<TaxAttributeRefusal>();
        var country = NormaliseCountry(issuerCountry);
        var countryKnown = country is not null && Countries.IsKnown(country);
        if (country is not null && !countryKnown)
        {
            refusals.Add(new(nameof(IssuerCountry), "IssuerCountry must be an ISO 3166-1 alpha-2 country code."));
        }

        if (rows.Count > MaxFifTreatments)
        {
            refusals.Add(new(nameof(FifTreatments), $"At most {MaxFifTreatments} FIF treatments can be entered."));
        }

        if (rows.GroupBy(row => row.TaxYear).Any(group => group.Count() > 1))
        {
            refusals.Add(new(nameof(FifTreatments), "Each tax year can be entered once."));
        }

        if (rows.Count > 0 && country is null)
        {
            refusals.Add(new(nameof(IssuerCountry), "IssuerCountry is required when a FIF treatment is set."));
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var prefix = $"{nameof(FifTreatments)}[{index}].";
            if (row.TaxYear < FirstTaxYear || row.TaxYear > latestTaxYear)
            {
                refusals.Add(new(prefix + nameof(FifTreatmentInput.TaxYear),
                    $"TaxYear must be between {FirstTaxYear} and {latestTaxYear}."));
            }

            if (!row.Treatment.IsStored())
            {
                refusals.Add(new(prefix + nameof(FifTreatmentInput.Treatment),
                    "Treatment must be NotForeign, ExemptAsxListed, ExemptOther, Attributing, or AttributingNoFdr."));
            }
            else if (countryKnown && AgreementRefusal(country!, row.Treatment) is { } disagreement)
            {
                refusals.Add(new(prefix + nameof(FifTreatmentInput.Treatment), disagreement));
            }

            var note = NormaliseNote(row.Note);
            if (note is { Length: > MaxNoteLength })
            {
                refusals.Add(new(prefix + nameof(FifTreatmentInput.Note), $"Note must be at most {MaxNoteLength} characters."));
            }
            else if (note is null && row.Treatment == FifTreatment.ExemptOther)
            {
                refusals.Add(new(prefix + nameof(FifTreatmentInput.Note), "Note is required for ExemptOther: name the exemption."));
            }
        }

        return refusals;
    }

    /// <summary>
    /// Portfolio-purpose R5, R6, R8: replaces every asset category row and the note with what the caller states. Raises no
    /// event (R35).
    /// </summary>
    public void SetAssetCategories(IReadOnlyList<AssetCategoryInput> rows, string? note)
    {
        if (AssetCategoryRefusals(rows, note) is [var first, ..])
        {
            throw new DomainException(first.Message);
        }

        _assetCategories.RemoveAll(existing => rows.All(row => row.Category != existing.Category));
        foreach (var row in rows)
        {
            if (_assetCategories.Find(existing => existing.Category == row.Category) is { } existing)
            {
                existing.Set((int)row.Percent);
            }
            else
            {
                _assetCategories.Add(InstrumentAssetCategory.Create(TenantId, row.Category, (int)row.Percent));
            }
        }

        _assetCategories.Sort((left, right) => left.Category.CompareTo(right.Category));
        AssetCategoryNote = NormaliseNote(note);
    }

    /// <summary>Portfolio-purpose R5, R6: every reason the asset categories cannot be stored, keyed by field; empty when they
    /// can.</summary>
    public static IReadOnlyList<AssetCategoryRefusal> AssetCategoryRefusals(IReadOnlyList<AssetCategoryInput> rows, string? note)
    {
        var refusals = new List<AssetCategoryRefusal>();
        if (rows.Count > 0
            && (rows.Any(row => !Enum.IsDefined(row.Category)
                                || row.Percent is < 1m or > 100m
                                || row.Percent != decimal.Truncate(row.Percent))
                || rows.DistinctBy(row => row.Category).Count() != rows.Count
                || rows.Sum(row => row.Percent) != 100m))
        {
            refusals.Add(new(nameof(AssetCategories), AssetCategoriesMessage));
        }

        var normalised = NormaliseNote(note);
        if (normalised is { Length: > MaxNoteLength } || (normalised is not null && rows.Count == 0))
        {
            refusals.Add(new(nameof(AssetCategoryNote),
                $"AssetCategoryNote must be at most {MaxNoteLength} characters, and is taken only with at least one category."));
        }
        else if (normalised is null && rows.Any(row => row.Category == AssetCategory.Other))
        {
            refusals.Add(new(nameof(AssetCategoryNote),
                "AssetCategoryNote is required when a category is Other: say what the asset is."));
        }

        return refusals;
    }

    /// <summary>Portfolio-purpose R5: the message of every refusal of the rows.</summary>
    public const string AssetCategoriesMessage =
        "AssetCategories must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";

    /// <summary>Fund-units R6: the refusal of a rename, a disable and an enable of a unit.</summary>
    public const string UnitChangedOnFundMessage = "The unit of a managed fund is changed on its fund.";

    /// <summary>R9: the first tax year a row may be for, a guard against typing errors.</summary>
    public const int FirstTaxYear = 2008;

    /// <summary>R9: the most rows an Instrument may have.</summary>
    public const int MaxFifTreatments = 50;

    /// <summary>R9, and portfolio-purpose R6: the longest note of a FIF treatment row and of the asset categories.</summary>
    public const int MaxNoteLength = 500;

    /// <summary>R12: the treatments the issuer country allows.</summary>
    private static string? AgreementRefusal(string country, FifTreatment treatment)
    {
        if (country == Countries.NewZealand)
        {
            return treatment == FifTreatment.NotForeign ? null : "An issuer resident in New Zealand is NotForeign.";
        }

        return treatment switch
        {
            FifTreatment.NotForeign => "NotForeign is for an issuer resident in New Zealand.",
            FifTreatment.ExemptAsxListed when country != Countries.Australia => "ExemptAsxListed is for an issuer resident in Australia.",
            _ => null
        };
    }

    private static string? NormaliseCountry(string? country) => country?.Trim().ToUpperInvariant();

    private static string? NormaliseNote(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static string NormaliseSymbol(string symbol)
    {
        var normalised = symbol?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalised) || normalised.Length > 32
            || normalised.Any(ch => !char.IsAsciiLetterUpper(ch) && !char.IsAsciiDigit(ch) && ch is not '.' and not '-'))
        {
            throw new DomainException("Symbol must be 1 to 32 characters in [A-Z0-9.-].");
        }

        return normalised;
    }

    private static string NormaliseName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 1 or > 200)
        {
            throw new DomainException("Name is required.");
        }

        return trimmed;
    }

    /// <summary>Fund-units R6.</summary>
    private void EnsureNotFundUnit()
    {
        if (IsFundUnit)
        {
            throw new DomainException(UnitChangedOnFundMessage);
        }
    }

    private static void EnsureQuoteCurrency(Currency currency)
    {
        if (currency is null || string.IsNullOrWhiteSpace(currency.Code))
        {
            throw new DomainException("Quote currency is required.");
        }

        if (!currency.IsActive)
        {
            throw new DomainException("Quote currency must be enabled.");
        }
    }
}
