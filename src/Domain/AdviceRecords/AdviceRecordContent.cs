using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>
/// Advice-records R9 to R16, R18: what one write says of an advice record, the whole document as it was sent.
/// <see cref="Refusals"/> says what cannot be stored. What a record still needs before it is given is not asked here (R21).
/// </summary>
public sealed class AdviceRecordContent(
    string? title,
    AdviceScope? scope = null,
    Guid? replaces = null,
    string? changeFromEarlier = null,
    IReadOnlyList<AdviceRecommendationEntry>? recommendations = null,
    string? otherAdvice = null,
    AdviceConduct? conduct = null,
    IReadOnlyList<GoalProjectionInputs>? projections = null)
{
    public const int TitleMaxLength = 100;

    /// <summary>R10, R12, R15, R16: the longest text of a scope, a recommendation, the conduct and the change.</summary>
    public const int TextMaxLength = 2000;

    public const int OtherAdviceMaxLength = 4000;

    public const int MaxRecommendations = 20;

    /// <summary>R13: the goals a recommendation names at most.</summary>
    public const int MaxGoals = 20;

    public const string TitleMessage = "Title is required and must be at most 100 characters.";

    public const string ScopeTextMessage = "Scope.Text must be at most 2000 characters.";

    public const string ScopeLimitsMessage = "Scope.Limits must be at most 2000 characters.";

    public const string ScopeExplainedOnMessage =
        "Scope.ExplainedOn must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string RecommendationsLimitMessage = "Recommendations must hold at most 20 entries.";

    public const string RecommendationIdMessage =
        "Id of a recommendation must be a recommendation of this record, and at most once.";

    public const string AccountMessage = "AccountId of a recommendation must be an open custodial account of the customer.";

    public const string AccountTwiceMessage = "AccountId may be named by at most one recommendation of a record.";

    public const string ActionMessage = "Action of a recommendation is required and must be Assign, Keep, Change or Remove.";

    public const string NewAccountMessage = "A recommendation with no AccountId is for a new account and must be an Assign.";

    public const string PortfolioRequiredMessage = "PortfolioId of a recommendation is required for Assign and Change.";

    public const string PortfolioNotTakenMessage = "PortfolioId of a recommendation is not taken for Keep and Remove.";

    public const string PortfolioMessage = "PortfolioId of a recommendation must be a portfolio of the firm.";

    public const string GoalsMessage =
        "GoalIds of a recommendation must be at most 20 goals of the customer's fact find, each at most once.";

    /// <summary>Goal-projections R27.</summary>
    public const int MaxProjections = 20;

    public const string ProjectionsLimitMessage = "Projections must hold at most 20 entries.";

    public const string ProjectionGoalTwiceMessage = "GoalId may be named by at most one projection of a record.";

    public const string ProjectionAccountTwiceMessage = "AccountIds may name an account in at most one projection of a record.";

    public const string OtherAdviceMessage = "OtherAdvice must be at most 4000 characters.";

    public const string ConflictsMessage = "Conduct.Conflicts must be at most 2000 characters.";

    public const string ExtraCareMessage = "Conduct.ExtraCare must be at most 2000 characters.";

    public const string ReplacesMessage = "Replaces must be a given advice record of the customer.";

    public const string ChangeFromEarlierMessage =
        "ChangeFromEarlier is taken only with Replaces and must be at most 2000 characters.";

    /// <summary>R10, R25: the first day a scope can be explained and advice can be given on.</summary>
    public static readonly DateOnly EarliestDay = new(1900, 1, 1);

    public string? Title { get; } = title;

    public AdviceScope? Scope { get; } = scope;

    public Guid? Replaces { get; } = replaces;

    public string? ChangeFromEarlier { get; } = changeFromEarlier;

    public IReadOnlyList<AdviceRecommendationEntry> Recommendations { get; } = recommendations ?? [];

    public string? OtherAdvice { get; } = otherAdvice;

    public AdviceConduct? Conduct { get; } = conduct;

    /// <summary>Goal-projections R27: the projections, each for one goal.</summary>
    public IReadOnlyList<GoalProjectionInputs> Projections { get; } = projections ?? [];

    /// <summary>R12: the refusal of the text <paramref name="field"/> of a recommendation.</summary>
    public static string RecommendationTextMessage(string field) => $"{field} of a recommendation must be at most 2000 characters.";

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>R9 to R16: everything about the shape of the document that cannot be stored, each once at its key; empty when
    /// it can. Whether a day is too late and whether an id is of this Customer or this Tenant is the caller's.</summary>
    public IReadOnlyList<AdviceRefusal> Refusals()
    {
        var refusals = new List<AdviceRefusal>();
        AddIf(Normalise(Title) is not { Length: <= TitleMaxLength }, nameof(Title), TitleMessage);
        AddIf(IsTooLong(Scope?.Text), nameof(Scope), ScopeTextMessage);
        AddIf(IsTooLong(Scope?.Limits), nameof(Scope), ScopeLimitsMessage);
        AddIf(Scope?.ExplainedOn < EarliestDay, nameof(Scope), ScopeExplainedOnMessage);
        AddIf(
            IsTooLong(ChangeFromEarlier) || (Replaces is null && Normalise(ChangeFromEarlier) is not null),
            nameof(ChangeFromEarlier),
            ChangeFromEarlierMessage);
        AddIf(IsTooLong(OtherAdvice, OtherAdviceMaxLength), nameof(OtherAdvice), OtherAdviceMessage);
        AddIf(IsTooLong(Conduct?.Conflicts), nameof(Conduct), ConflictsMessage);
        AddIf(IsTooLong(Conduct?.ExtraCare), nameof(Conduct), ExtraCareMessage);
        AddRecommendationRefusals();
        AddProjectionRefusals();
        return refusals.Distinct().ToList();

        void AddRecommendationRefusals()
        {
            AddIf(Recommendations.Count > MaxRecommendations, nameof(Recommendations), RecommendationsLimitMessage);
            AddIf(HasTwice(Recommendations.Select(entry => entry.Id)), nameof(Recommendations), RecommendationIdMessage);
            AddIf(HasTwice(Recommendations.Select(entry => entry.AccountId)), nameof(Recommendations), AccountTwiceMessage);
            foreach (var entry in Recommendations)
            {
                AddIf(entry.Action is not { } known || !Enum.IsDefined(known), nameof(Recommendations), ActionMessage);
                AddIf(entry is { AccountId: null, Action: not null and not AdviceAction.Assign }, nameof(Recommendations), NewAccountMessage);
                AddIf(
                    entry is { PortfolioId: null, Action: AdviceAction.Assign or AdviceAction.Change },
                    nameof(Recommendations),
                    PortfolioRequiredMessage);
                AddIf(
                    entry is { PortfolioId: not null, Action: AdviceAction.Keep or AdviceAction.Remove },
                    nameof(Recommendations),
                    PortfolioNotTakenMessage);
                AddIf(
                    entry.GoalIds.Count > MaxGoals || entry.GoalIds.Distinct().Count() != entry.GoalIds.Count,
                    nameof(Recommendations),
                    GoalsMessage);
                foreach (var (field, text) in entry.Texts())
                {
                    AddIf(IsTooLong(text), nameof(Recommendations), RecommendationTextMessage(field));
                }
            }
        }

        void AddProjectionRefusals()
        {
            AddIf(Projections.Count > MaxProjections, nameof(Projections), ProjectionsLimitMessage);
            AddIf(HasTwice(Projections.Select(inputs => inputs.GoalId)), nameof(Projections), ProjectionGoalTwiceMessage);
            AddIf(
                HasTwice(Projections.SelectMany(inputs => inputs.AccountIds.Distinct()).Select(id => (Guid?)id)),
                nameof(Projections),
                ProjectionAccountTwiceMessage);
            foreach (var refusal in Projections.SelectMany(inputs => inputs.Refusals()))
            {
                AddIf(true, nameof(Projections), refusal.Message);
            }
        }

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new AdviceRefusal(field, message));
            }
        }
    }

    private static bool HasTwice(IEnumerable<Guid?> ids) =>
        ids.Where(id => id is not null).GroupBy(id => id).Any(group => group.Count() > 1);

    private static bool IsTooLong(string? text, int longest = TextMaxLength) => Normalise(text) is { } value && value.Length > longest;
}

/// <summary>Advice-records R10: the nature and scope as sent.</summary>
public sealed class AdviceScope(string? text, string? limits, DateOnly? explainedOn)
{
    public string? Text { get; } = text;

    public string? Limits { get; } = limits;

    public DateOnly? ExplainedOn { get; } = explainedOn;
}

/// <summary>Advice-records R15: the firm's part as sent, which the Customer does not read.</summary>
public sealed class AdviceConduct(string? conflicts, string? extraCare)
{
    public string? Conflicts { get; } = conflicts;

    public string? ExtraCare { get; } = extraCare;
}

/// <summary>Advice-records R11 to R13: one recommendation as sent, with the id the read returned, or none for a new one. No
/// <see cref="AccountId"/> is a new account that the Customer does not have yet.</summary>
public sealed class AdviceRecommendationEntry(AdviceAction? action, Guid? accountId = null, Guid? portfolioId = null, Guid? id = null)
{
    public Guid? Id { get; } = id;

    public Guid? AccountId { get; } = accountId;

    public AdviceAction? Action { get; } = action;

    public Guid? PortfolioId { get; } = portfolioId;

    public IReadOnlyList<Guid> GoalIds { get; init; } = [];

    public string? Reasons { get; init; }

    public string? Benefits { get; init; }

    public string? Risks { get; init; }

    public string? Alternatives { get; init; }

    public string? WhatChanges { get; init; }

    public string? DepartureReason { get; init; }

    /// <summary>R12: the six texts with their names.</summary>
    internal IEnumerable<(string Field, string? Text)> Texts() =>
    [
        (nameof(Reasons), Reasons), (nameof(Benefits), Benefits), (nameof(Risks), Risks), (nameof(Alternatives), Alternatives),
        (nameof(WhatChanges), WhatChanges), (nameof(DepartureReason), DepartureReason)
    ];
}

/// <summary>What the ids of an <see cref="AdviceRecordContent"/> name, looked up and checked by the caller: the accounts of the
/// Customer, the portfolios of the Tenant, the goals of the fact find, the replaced record and what the projections name.</summary>
public sealed class AdviceReferences(
    IReadOnlyDictionary<Guid, int>? accounts = null,
    IReadOnlyDictionary<Guid, int>? portfolios = null,
    IReadOnlyDictionary<Guid, int>? goals = null,
    int? replacesId = null,
    GoalProjectionReferences? projections = null)
{
    private static readonly IReadOnlyDictionary<Guid, int> Nothing = new Dictionary<Guid, int>();

    public IReadOnlyDictionary<Guid, int> Accounts { get; } = accounts ?? Nothing;

    public IReadOnlyDictionary<Guid, int> Portfolios { get; } = portfolios ?? Nothing;

    public IReadOnlyDictionary<Guid, int> Goals { get; } = goals ?? Nothing;

    public int? ReplacesId { get; } = replacesId;

    /// <summary>Goal-projections R28: what the projections name, or null when the content has none.</summary>
    public GoalProjectionReferences? Projections { get; } = projections;
}
