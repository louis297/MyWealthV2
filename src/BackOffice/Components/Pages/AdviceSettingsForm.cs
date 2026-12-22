namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-advice "Assignments" (BO-A2, BO-A3). Written by the next step.</summary>
public sealed class AdviceSettingsForm
{
    public static readonly NumberLimits MonthsLimits = new(0, 0, false);

    public bool NeedsAdvice { get; set; }

    public int? Months { get; set; }

    public bool TurnsOn => false;

    public bool CanSave => false;

    public static AdviceSettingsForm From(AdviceSettingsItem? item) => new();

    public AdviceSettingsItem ToBody() => new(false, 0);
}
