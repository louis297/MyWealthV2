namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-disclosure "The setting" (BO-DS6, BO-DS7): the checkbox, and whether a Save turns it on.</summary>
public sealed class DisclosureSettingForm
{
    private readonly bool _stored;

    private DisclosureSettingForm(bool stored) => NeedsDisclosure = _stored = stored;

    public bool NeedsDisclosure { get; set; }

    /// <summary>The checkbox set from the item; a missing member reads as off (advice-disclosure R30).</summary>
    public static DisclosureSettingForm From(DisclosureSettingsItem? item) => new(item?.AdviceNeedsDisclosure ?? false);

    /// <summary>BO-DS7: a Save that turns the setting on asks first. One that turns it off does not.</summary>
    public bool TurnsOn => NeedsDisclosure && !_stored;

    /// <summary>BO-DS7: what is asked, with a sentence more when no section of the first stage has a text in
    /// <paramref name="statement"/>.</summary>
    public static IReadOnlyList<string> Question(string tenant, DisclosureStatementItem statement)
    {
        var firstStageHasText = statement.Sections.Any(section => section is { Stage: DisclosureSectionItem.NatureAndScope, Text: not null });
        return firstStageHasText
            ? [DisclosureText.TurnOnQuestion(tenant)]
            : [DisclosureText.TurnOnQuestion(tenant), DisclosureText.TurnOnWithNoFirstStage];
    }

    public DisclosureSettingsItem ToBody() => new(NeedsDisclosure);
}
