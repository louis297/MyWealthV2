namespace MyWealthV2.Domain.FactFinds;

/// <summary>
/// Fact-finds R5, R6: what one write says of a fact find, the four parts as they were sent. A part that is <c>null</c> was
/// not asked yet. A value inside a part may be <c>null</c> here; <see cref="Refusals"/> says what cannot be stored.
/// </summary>
public sealed class FactFindContent(
    FactFindSituation? situation,
    FactFindText? needs,
    FactFindText? experience,
    FactFindGoals? goals)
{
    /// <summary>R9: the lines a situation holds at most.</summary>
    public const int MaxLines = 50;

    /// <summary>R16: the goals a fact find holds at most.</summary>
    public const int MaxGoals = 20;

    public const int NameMaxLength = 100;

    public const int TextMaxLength = 2000;

    /// <summary>R9, R11, R16: an amount is below this one.</summary>
    public const decimal AmountLimit = 1_000_000_000_000m;

    public const string SituationMessage = "Situation must hold a line, SavingsPerYear or a Note.";

    public const string LinesLimitMessage = "Lines must hold at most 50 entries.";

    public const string LineKindMessage = "Kind of a line is required and must be Income, Spending, Asset or Debt.";

    public const string LineNameMessage = "Name of a line is required and must be at most 100 characters.";

    public const string LineAmountMessage =
        "Amount of a line is required and must be more than 0 and below 1,000,000,000,000, with at most 4 decimal places.";

    public const string LineCurrencyMessage = "Currency of a line is required and must be an enabled currency of the catalog.";

    public const string SavingsAmountMessage =
        "Amount of SavingsPerYear is required and must be 0 or more and below 1,000,000,000,000, with at most 4 decimal places.";

    public const string SavingsCurrencyMessage =
        "Currency of SavingsPerYear is required and must be an enabled currency of the catalog.";

    public const string NoteMessage = "Note must be at most 2000 characters.";

    public const string NeedsTextMessage = "Needs.Text is required and must be at most 2000 characters.";

    public const string ExperienceTextMessage = "Experience.Text is required and must be at most 2000 characters.";

    public const string GoalsCountMessage = "Goals must hold 1 to 20 goals.";

    public const string GoalNameMessage = "Name of a goal is required and must be at most 100 characters.";

    public const string GoalImportanceMessage =
        "Importance of a goal is required and must be Essential, Important or NiceToHave.";

    public const string GoalAmountMessage =
        "Amount of a goal must be more than 0 and below 1,000,000,000,000, with at most 4 decimal places.";

    public const string GoalCurrencyMessage = "Currency of a goal's amount is required and must be an enabled currency of the catalog.";

    public const string GoalTargetDateMessage = "TargetDate of a goal must be a date from 1900-01-01 to 2200-12-31.";

    public const string GoalIdMessage = "Id of a goal must be a goal of this fact find, and at most once.";

    /// <summary>R7: the first day a part can be stated on, and R16 the first day of a goal.</summary>
    public static readonly DateOnly EarliestDay = new(1900, 1, 1);

    /// <summary>R16: the last day of a goal.</summary>
    public static readonly DateOnly LatestTargetDate = new(2200, 12, 31);

    /// <summary>A write that carries nothing.</summary>
    public static FactFindContent Empty { get; } = new(null, null, null, null);

    public FactFindSituation? Situation { get; } = situation;

    public FactFindText? Needs { get; } = needs;

    public FactFindText? Experience { get; } = experience;

    public FactFindGoals? Goals { get; } = goals;

    /// <summary>R7: the refusal of the stated day of <paramref name="part"/>.</summary>
    public static string StatedOnMessage(string part) =>
        $"{part}.StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    /// <summary>R6, R7, R9, R11, R12, R14 to R17: everything about the shape of the parts that cannot be stored, each once
    /// at its key; empty when they can. Whether a stated day is too late and whether a currency is enabled is the
    /// caller's.</summary>
    public IReadOnlyList<FactFindRefusal> Refusals()
    {
        var refusals = new List<FactFindRefusal>();
        if (Situation is not null)
        {
            AddStatedOnRefusal(refusals, nameof(Situation), Situation.StatedOn);
            AddSituationRefusals(refusals, Situation);
        }

        AddTextRefusals(refusals, nameof(Needs), Needs, NeedsTextMessage);
        AddTextRefusals(refusals, nameof(Experience), Experience, ExperienceTextMessage);
        if (Goals is not null)
        {
            AddStatedOnRefusal(refusals, nameof(Goals), Goals.StatedOn);
            AddGoalRefusals(refusals, Goals.Items);
        }

        return refusals.Distinct().ToList();
    }

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static void AddStatedOnRefusal(List<FactFindRefusal> refusals, string part, DateOnly? statedOn)
    {
        if (statedOn is not { } day || day < EarliestDay)
        {
            refusals.Add(new FactFindRefusal(part, StatedOnMessage(part)));
        }
    }

    private static void AddTextRefusals(List<FactFindRefusal> refusals, string part, FactFindText? sent, string message)
    {
        if (sent is null)
        {
            return;
        }

        AddStatedOnRefusal(refusals, part, sent.StatedOn);
        if (!HasLength(sent.Text, TextMaxLength))
        {
            refusals.Add(new FactFindRefusal(part, message));
        }
    }

    private static void AddSituationRefusals(List<FactFindRefusal> refusals, FactFindSituation situation)
    {
        var note = Normalise(situation.Note);
        if (situation.Lines.Count == 0 && situation.SavingsPerYear is null && note is null)
        {
            refusals.Add(new FactFindRefusal(nameof(Situation), SituationMessage));
        }

        if (situation.Lines.Count > MaxLines)
        {
            refusals.Add(new FactFindRefusal(nameof(situation.Lines), LinesLimitMessage));
        }

        foreach (var line in situation.Lines)
        {
            AddIf(line.Kind is not { } kind || !Enum.IsDefined(kind), LineKindMessage);
            AddIf(!HasLength(line.Name, NameMaxLength), LineNameMessage);
            AddIf(!IsAmount(line.Amount) || line.Amount == 0m, LineAmountMessage);
            AddIf(Normalise(line.Currency) is null, LineCurrencyMessage);
        }

        if (situation.SavingsPerYear is { } savings)
        {
            if (!IsAmount(savings.Amount))
            {
                refusals.Add(new FactFindRefusal(nameof(situation.SavingsPerYear), SavingsAmountMessage));
            }

            if (Normalise(savings.Currency) is null)
            {
                refusals.Add(new FactFindRefusal(nameof(situation.SavingsPerYear), SavingsCurrencyMessage));
            }
        }

        if (note is { Length: > TextMaxLength })
        {
            refusals.Add(new FactFindRefusal(nameof(situation.Note), NoteMessage));
        }

        void AddIf(bool refused, string message)
        {
            if (refused)
            {
                refusals.Add(new FactFindRefusal(nameof(situation.Lines), message));
            }
        }
    }

    private static void AddGoalRefusals(List<FactFindRefusal> refusals, IReadOnlyList<FactFindGoalEntry> goals)
    {
        AddIf(goals.Count is 0 or > MaxGoals, GoalsCountMessage);
        foreach (var goal in goals)
        {
            AddIf(!HasLength(goal.Name, NameMaxLength), GoalNameMessage);
            AddIf(goal.Importance is not { } importance || !Enum.IsDefined(importance), GoalImportanceMessage);
            if (goal.Amount is { } amount)
            {
                AddIf(!IsAmount(amount.Amount) || amount.Amount == 0m, GoalAmountMessage);
                AddIf(Normalise(amount.Currency) is null, GoalCurrencyMessage);
            }

            AddIf(goal.TargetDate is { } day && (day < EarliestDay || day > LatestTargetDate), GoalTargetDateMessage);
        }

        AddIf(
            goals.Where(goal => goal.Id is not null).GroupBy(goal => goal.Id).Any(group => group.Count() > 1),
            GoalIdMessage);

        void AddIf(bool refused, string message)
        {
            if (refused)
            {
                refusals.Add(new FactFindRefusal(nameof(Goals), message));
            }
        }
    }

    private static bool HasLength(string? text, int longest) => Normalise(text) is { } value && value.Length <= longest;

    /// <summary>0 or more, below the limit, with at most 4 decimal places.</summary>
    private static bool IsAmount(decimal? sent) =>
        sent is { } amount && amount >= 0m && amount < AmountLimit && amount == decimal.Round(amount, 4);
}

/// <summary>Fact-finds §4.3: the financial situation as sent.</summary>
public sealed class FactFindSituation(
    DateOnly? statedOn, IReadOnlyList<FactFindLineEntry> lines, FactFindAmount? savingsPerYear, string? note)
{
    public DateOnly? StatedOn { get; } = statedOn;

    public IReadOnlyList<FactFindLineEntry> Lines { get; } = lines;

    public FactFindAmount? SavingsPerYear { get; } = savingsPerYear;

    public string? Note { get; } = note;
}

/// <summary>Fact-finds R9: one line as sent.</summary>
public sealed class FactFindLineEntry(FactFindLineKind? kind, string? name, decimal? amount, string? currency)
{
    public FactFindLineKind? Kind { get; } = kind;

    public string? Name { get; } = name;

    public decimal? Amount { get; } = amount;

    public string? Currency { get; } = currency;
}

/// <summary>Fact-finds R14, R15: the needs or the investment experience as sent.</summary>
public sealed class FactFindText(DateOnly? statedOn, string? text)
{
    public DateOnly? StatedOn { get; } = statedOn;

    public string? Text { get; } = text;
}

/// <summary>Fact-finds §4.5: the goals as sent.</summary>
public sealed class FactFindGoals(DateOnly? statedOn, IReadOnlyList<FactFindGoalEntry> items)
{
    public DateOnly? StatedOn { get; } = statedOn;

    public IReadOnlyList<FactFindGoalEntry> Items { get; } = items;
}

/// <summary>Fact-finds R16, R17: one goal as sent, with the id the read returned, or none for a new goal.</summary>
public sealed class FactFindGoalEntry(
    Guid? id, string? name, FactFindAmount? amount, DateOnly? targetDate, GoalImportance? importance)
{
    public Guid? Id { get; } = id;

    public string? Name { get; } = name;

    public FactFindAmount? Amount { get; } = amount;

    public DateOnly? TargetDate { get; } = targetDate;

    public GoalImportance? Importance { get; } = importance;
}

/// <summary>An amount in a currency as sent.</summary>
public sealed class FactFindAmount(decimal? amount, string? currency)
{
    public decimal? Amount { get; } = amount;

    public string? Currency { get; } = currency;
}
