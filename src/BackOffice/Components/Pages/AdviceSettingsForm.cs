namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-advice "Assignments" (BO-A2, BO-A3): the checkbox, the months, and whether a Save turns the
/// setting on.</summary>
public sealed class AdviceSettingsForm
{
    public static readonly NumberLimits MonthsLimits = new(1, 120, false);

    private readonly bool _stored;

    private AdviceSettingsForm(AdviceSettingsItem stored)
    {
        _stored = stored.AssignmentNeedsAdvice;
        NeedsAdvice = stored.AssignmentNeedsAdvice;
        Months = stored.AdviceMonths;
    }

    public bool NeedsAdvice { get; set; }

    /// <summary>Kept while the checkbox is off; the platform reads it only while it is on.</summary>
    public int? Months { get; set; }

    /// <summary>The group set from the item; a missing member reads as the starting values (advice-assignments R12).</summary>
    public static AdviceSettingsForm From(AdviceSettingsItem? item) => new(item ?? new AdviceSettingsItem(false, 12));

    /// <summary>BO-A3: a Save that turns the setting on asks first. One that turns it off, or changes the months only,
    /// does not.</summary>
    public bool TurnsOn => NeedsAdvice && !_stored;

    public bool CanSave => MonthsLimits.Holds(Months);

    public AdviceSettingsItem ToBody() => new(NeedsAdvice, MonthsLimits.Clamp(Months) ?? MonthsLimits.Min);
}
