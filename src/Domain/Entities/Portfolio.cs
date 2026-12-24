using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.Entities;

public class Portfolio : BaseAuditableEntity
{
    private readonly List<PortfolioLine> _lines = [];
    private readonly List<PortfolioSuitedProfile> _suitedProfiles = [];

    private Portfolio()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string BaseCurrency { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public decimal DriftAbsolute { get; private set; }

    public decimal DriftRelative { get; private set; }

    public decimal MinimumTrade { get; private set; }

    public decimal CashResidualPercent { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<PortfolioLine> Lines => _lines;

    /// <summary>Portfolio-purpose R13: what the portfolio is, in the firm's words.</summary>
    public string? Description { get; private set; }

    /// <summary>Portfolio-purpose R13: what the portfolio aims at and over what time, in the firm's words.</summary>
    public string? Objective { get; private set; }

    /// <summary>Portfolio-purpose R14, R15: the risk profiles the firm says the portfolio suits, in no order. A name may have
    /// left the firm's list.</summary>
    public IReadOnlyList<PortfolioSuitedProfile> SuitedProfiles => _suitedProfiles;

    /// <summary>Portfolio-purpose R20: the last write of the purpose, one that cleared it too. Null until the first.</summary>
    public DateTimeOffset? PurposeStatedAt { get; private set; }

    /// <summary>Portfolio-purpose R20: the person of the last write of the purpose. Null for a SystemAdmin, who has no Tenant.</summary>
    public int? PurposeStatedByUserId { get; private set; }

    /// <summary>Portfolio-purpose R20: the name of that person as it was then. Null while nobody is known.</summary>
    public string? PurposeStatedByName { get; private set; }

    public static Portfolio Create(
        int tenantId,
        string name,
        Currency baseCurrency,
        IReadOnlyList<(int InstrumentId, decimal TargetWeight)> lines,
        Guid? publicId = null,
        PortfolioPurpose? purpose = null)
    {
        if (baseCurrency is null || string.IsNullOrWhiteSpace(baseCurrency.Code))
        {
            throw new DomainException("Currency is required.");
        }

        var portfolio = new Portfolio
        {
            TenantId = tenantId,
            Name = NormaliseName(name),
            BaseCurrency = baseCurrency.Code.Trim().ToUpperInvariant(),
            PublicId = publicId ?? Guid.NewGuid(),
            IsActive = true,
            DriftAbsolute = 1m,
            DriftRelative = 5m,
            MinimumTrade = 100m,
            CashResidualPercent = 1m
        };
        portfolio.ReplaceLineWeights(lines);

        // Portfolio-purpose R20: a purpose that states nothing leaves no time and no person.
        if (purpose is not null
            && (NormaliseText(purpose.Description) is not null
                || NormaliseText(purpose.Objective) is not null
                || purpose.SuitedProfiles.Count > 0))
        {
            portfolio.StatePurpose(
                purpose.Description, purpose.Objective, purpose.SuitedProfiles, purpose.StatedAt, purpose.StatedBy);
        }

        portfolio.AddDomainEvent(new PortfolioCreated(portfolio));
        return portfolio;
    }

    public void Disable()
    {
        IsActive = false;
    }

    public void ApplySettings(PortfolioSettings settings)
    {
        if (settings.DriftAbsolute < 0m || settings.DriftRelative < 0m || settings.MinimumTrade < 0m
            || settings.CashResidualPercent is < 0m or > 100m)
        {
            throw new DomainException("Portfolio settings are invalid.");
        }

        DriftAbsolute = settings.DriftAbsolute;
        DriftRelative = settings.DriftRelative;
        MinimumTrade = settings.MinimumTrade;
        CashResidualPercent = settings.CashResidualPercent;
    }

    public void Rename(string name)
    {
        Name = NormaliseName(name);
    }

    public void ReplaceLines(IReadOnlyList<(int InstrumentId, decimal TargetWeight)> lines)
    {
        var next = BuildLines(TenantId, lines);
        if (SameWeights(next))
        {
            return;
        }

        _lines.Clear();
        _lines.AddRange(next);
        AddDomainEvent(new PortfolioWeightsChanged(this));
    }

    /// <summary>Portfolio-purpose R13: the longest description and the longest objective.</summary>
    public const int PurposeTextMaxLength = 1000;

    /// <summary>Portfolio-purpose R14: the most suited profiles, as many as a questionnaire can have.</summary>
    public const int MaxSuitedProfiles = RiskQuestionnaireContent.MaxProfiles;

    public const string SuitedProfilesMessage =
        "SuitedProfiles must name risk profiles of the firm's current risk questionnaire, each once.";

    /// <summary>Portfolio-purpose R12: whether the firm states a description, an objective or a suited profile.</summary>
    public bool HasPurpose => Description is not null || Objective is not null || _suitedProfiles.Count > 0;

    /// <summary>
    /// Portfolio-purpose R13, R14, R17, R20: replaces the description, the objective and the suited profiles with what the
    /// caller states, and the person and the time of the last write with those of this one. That each name is on the firm's
    /// current list is held by the caller, which reads it. Raises no event (R19).
    /// </summary>
    public void StatePurpose(
        string? description, string? objective, IReadOnlyList<string> suitedProfiles, DateTimeOffset at, PurposeAuthor? by = null)
    {
        if (PurposeRefusals(description, objective, suitedProfiles) is [var first, ..])
        {
            throw new DomainException(first.Message);
        }

        Description = NormaliseText(description);
        Objective = NormaliseText(objective);
        var names = suitedProfiles.Select(name => name.Trim()).ToList();
        _suitedProfiles.RemoveAll(existing => names.All(name => !IsSameProfile(name, existing.Name)));
        foreach (var name in names)
        {
            if (_suitedProfiles.Find(existing => IsSameProfile(name, existing.Name)) is { } existing)
            {
                existing.Respell(name);
            }
            else
            {
                _suitedProfiles.Add(PortfolioSuitedProfile.Create(TenantId, name));
            }
        }

        PurposeStatedAt = at;
        PurposeStatedByUserId = by?.UserId;
        PurposeStatedByName = by?.Name;
    }

    /// <summary>Portfolio-purpose R13, R14: every reason a purpose cannot be stored that needs no list of profiles, keyed by
    /// field; empty when there is none.</summary>
    public static IReadOnlyList<PortfolioPurposeRefusal> PurposeRefusals(
        string? description, string? objective, IReadOnlyList<string?> suitedProfiles)
    {
        var refusals = new List<PortfolioPurposeRefusal>();
        if (NormaliseText(description) is { Length: > PurposeTextMaxLength })
        {
            refusals.Add(new(nameof(Description), $"Description must be at most {PurposeTextMaxLength} characters."));
        }

        if (NormaliseText(objective) is { Length: > PurposeTextMaxLength })
        {
            refusals.Add(new(nameof(Objective), $"Objective must be at most {PurposeTextMaxLength} characters."));
        }

        var names = suitedProfiles.Select(NormaliseText).ToList();
        if (names.Count > MaxSuitedProfiles
            || names.Any(name => name is not { Length: <= RiskQuestionnaireContent.ProfileNameMaxLength })
            || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
        {
            refusals.Add(new(nameof(SuitedProfiles), SuitedProfilesMessage));
        }

        return refusals;
    }

    /// <summary>
    /// Portfolio-purpose R28: whether the firm named <paramref name="profileName"/> among the suited profiles.
    /// <paramref name="currentList"/> is the firm's current list of risk profiles; a name that is off it counts for nothing.
    /// </summary>
    public SuitedProfileMatch MatchFor(string profileName, IReadOnlyCollection<string> currentList)
    {
        var onList = _suitedProfiles.Where(row => currentList.Any(name => IsSameProfile(name, row.Name))).ToList();
        if (onList.Count == 0)
        {
            return SuitedProfileMatch.NotStated;
        }

        return onList.Exists(row => IsSameProfile(profileName.Trim(), row.Name))
            ? SuitedProfileMatch.Named
            : SuitedProfileMatch.NotNamed;
    }

    private static bool IsSameProfile(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static string? NormaliseText(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string NormaliseName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 1 or > 200)
        {
            throw new DomainException("Name is required.");
        }

        return trimmed;
    }

    private void ReplaceLineWeights(IReadOnlyList<(int InstrumentId, decimal TargetWeight)> lines)
    {
        var next = BuildLines(TenantId, lines);
        _lines.Clear();
        _lines.AddRange(next);
    }

    private bool SameWeights(IReadOnlyList<PortfolioLine> next)
    {
        if (_lines.Count != next.Count)
        {
            return false;
        }

        return _lines.All(line => next.Any(other =>
            other.InstrumentId == line.InstrumentId && other.TargetWeight == line.TargetWeight));
    }

    private static List<PortfolioLine> BuildLines(
        int tenantId,
        IReadOnlyList<(int InstrumentId, decimal TargetWeight)> lines)
    {
        if (lines.Count == 0)
        {
            throw new DomainException("A portfolio needs at least one line.");
        }

        if (lines.Select(line => line.InstrumentId).Distinct().Count() != lines.Count)
        {
            throw new DomainException("A portfolio line instrument is duplicated.");
        }

        var rounded = new decimal[lines.Count];
        for (var index = 0; index < lines.Count; index++)
        {
            var weight = lines[index].TargetWeight;
            if (weight <= 0m || weight > 100m)
            {
                throw new DomainException("Each weight must be greater than 0 and at most 100.");
            }

            rounded[index] = decimal.Round(weight, 2, MidpointRounding.AwayFromZero);
            if (rounded[index] <= 0m || rounded[index] > 100m)
            {
                throw new DomainException("Each weight must be greater than 0 and at most 100.");
            }
        }

        var gap = 100m - rounded.Sum();
        if (gap != 0m && Math.Abs(gap) > 0.01m * lines.Count)
        {
            throw new DomainException("Weights must sum to 100.");
        }

        rounded[^1] += gap;
        if (rounded[^1] <= 0m || rounded[^1] > 100m)
        {
            throw new DomainException("Each weight must be greater than 0 and at most 100.");
        }

        var built = new List<PortfolioLine>(lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            built.Add(PortfolioLine.Create(tenantId, lines[index].InstrumentId, rounded[index], index));
        }

        return built;
    }
}
