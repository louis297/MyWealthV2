namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>One number per band of a row of the monitoring settings.</summary>
public sealed class BandNumbers
{
    public int? Low { get; set; }

    public int? Medium { get; set; }

    public int? High { get; set; }

    public static BandNumbers From(BandNumbersItem item) => new() { Low = item.Low, Medium = item.Medium, High = item.High };

    public bool IsFull => Low is not null && Medium is not null && High is not null;

    public BandNumbersItem ToBody(NumberLimits limits) =>
        new(Bounded(limits, Low), Bounded(limits, Medium), Bounded(limits, High));

    internal static int Bounded(NumberLimits limits, int? value) => limits.Clamp(value) ?? limits.Min;
}

/// <summary>Back-office-due-diligence "Account monitoring" (BO-D14): the five rules, the ten numbers and the body.</summary>
public sealed class MonitoringForm
{
    public const string NoRule = "With no rule on, the check raises no alert. People of the firm can still raise one by hand.";

    private MonitoringForm(MonitoringSettingsItem settings)
    {
        Rules =
        [
            new NamedChoice("PayerName", "Payer name: the payer of a deposit is not the customer"),
            new NamedChoice("ExpectedDeposits", "Expected deposits: more came in than the record expects"),
            new NamedChoice("InAndOut", "In and out: money comes in and goes out within days"),
            new NamedChoice("NewPayee", "New payee: a withdrawal to a bank account verified days ago"),
            new NamedChoice("OwnerChange", "Owner change: securities change their beneficial owner")
        ];
        foreach (var rule in Rules)
        {
            rule.Ticked = settings.Rules.Contains(rule.Name);
        }

        ExpectedDepositsPercent = BandNumbers.From(settings.ExpectedDepositsPercent);
        InAndOutDays = BandNumbers.From(settings.InAndOutDays);
        NewPayeeDays = BandNumbers.From(settings.NewPayeeDays);
        InAndOutPercent = settings.InAndOutPercent;
    }

    /// <summary>The five rules, in the order of the group.</summary>
    public IReadOnlyList<NamedChoice> Rules { get; }

    public BandNumbers ExpectedDepositsPercent { get; }

    public BandNumbers InAndOutDays { get; }

    public BandNumbers NewPayeeDays { get; }

    public int? InAndOutPercent { get; set; }

    /// <summary>The group set from the item; a missing member reads as the starting values (account-monitoring R30).</summary>
    public static MonitoringForm From(MonitoringSettingsItem? item) =>
        new(item ?? new MonitoringSettingsItem(
            ["PayerName", "ExpectedDeposits", "InAndOut", "NewPayee", "OwnerChange"],
            new BandNumbersItem(200, 150, 100), new BandNumbersItem(7, 14, 30), 50, new BandNumbersItem(7, 14, 30)));

    public string? NoRuleNotice => Rules.Any(rule => rule.Ticked) ? null : NoRule;

    /// <summary>S5: every number of the group must hold a number.</summary>
    public bool CanSave =>
        ExpectedDepositsPercent.IsFull && InAndOutDays.IsFull && NewPayeeDays.IsFull && InAndOutPercent is not null;

    /// <summary>S6: all five members; the numbers of a rule that is not ticked are sent as they are.</summary>
    public MonitoringSettingsItem ToBody() =>
        new(Rules.Where(rule => rule.Ticked).Select(rule => rule.Name).ToList(),
            ExpectedDepositsPercent.ToBody(DueDiligenceLimits.ExpectedDepositsPercent),
            InAndOutDays.ToBody(DueDiligenceLimits.InAndOutDays),
            BandNumbers.Bounded(DueDiligenceLimits.InAndOutPercent, InAndOutPercent),
            NewPayeeDays.ToBody(DueDiligenceLimits.NewPayeeDays));
}

/// <summary>Back-office-due-diligence "Record keeping" (BO-D15).</summary>
public sealed class RecordKeepingForm
{
    public int? RetentionYears { get; set; }

    public int? ReviewOverdueDays { get; set; }

    /// <summary>The group set from the item; a missing member reads as the starting values
    /// (due-diligence-file-and-register R11).</summary>
    public static RecordKeepingForm From(RecordKeepingItem? item)
    {
        var settings = item ?? new RecordKeepingItem(5, 30);
        return new RecordKeepingForm { RetentionYears = settings.RetentionYears, ReviewOverdueDays = settings.ReviewOverdueDays };
    }

    public bool CanSave => RetentionYears is not null && ReviewOverdueDays is not null;

    public RecordKeepingItem ToBody() =>
        new(BandNumbers.Bounded(DueDiligenceLimits.RetentionYears, RetentionYears),
            BandNumbers.Bounded(DueDiligenceLimits.ReviewOverdueDays, ReviewOverdueDays));
}
