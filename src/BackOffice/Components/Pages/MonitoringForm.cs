namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>One number per band of a row of the monitoring settings.</summary>
public sealed class BandNumbers
{
    public int? Low { get; set; }

    public int? Medium { get; set; }

    public int? High { get; set; }
}

/// <summary>Back-office-due-diligence "Account monitoring" (BO-D14): the five rules, the ten numbers and the body.</summary>
public sealed class MonitoringForm
{
    public IReadOnlyList<NamedChoice> Rules { get; } = [];

    public BandNumbers ExpectedDepositsPercent { get; } = new();

    public BandNumbers InAndOutDays { get; } = new();

    public BandNumbers NewPayeeDays { get; } = new();

    public int? InAndOutPercent { get; set; }

    public static MonitoringForm From(MonitoringSettingsItem? item) => new();

    public string? NoRuleNotice => null;

    public bool CanSave => false;

    public MonitoringSettingsItem ToBody() => new([], new(0, 0, 0), new(0, 0, 0), 0, new(0, 0, 0));
}

/// <summary>Back-office-due-diligence "Record keeping" (BO-D15).</summary>
public sealed class RecordKeepingForm
{
    public int? RetentionYears { get; set; }

    public int? ReviewOverdueDays { get; set; }

    public static RecordKeepingForm From(RecordKeepingItem? item) => new();

    public bool CanSave => false;

    public RecordKeepingItem ToBody() => new(0, 0);
}
