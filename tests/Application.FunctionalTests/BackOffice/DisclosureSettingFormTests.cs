extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-disclosure "The setting" (BO-DS6, BO-DS7).</summary>
public class DisclosureSettingFormTests
{
    private const string Question =
        "Turn this on for North Advisory? From then the people of the firm can give an advice record only after the firm's disclosure. Check with the firm that it records its disclosure on the platform, and that each of its advisers has an adviser statement: a TenantAdmin of the firm writes those in the Adviser Portal, and the Back Office does not read them.";

    private const string EmptyFirstStage =
        "This firm has no text in any section of the first stage. With this on, no advice record of the firm can be given until a version has one.";

    [Test]
    public void TheForm_IsSetFromTheItem_AndSentWhole()
    {
        var form = DisclosureSettingForm.From(new DisclosureSettingsItem(true));

        form.NeedsDisclosure.ShouldBeTrue();
        form.ToBody().ShouldBe(new DisclosureSettingsItem(true));

        form.NeedsDisclosure = false;
        form.ToBody().ShouldBe(new DisclosureSettingsItem(false));
    }

    [Test]
    public void AMissingMember_ReadsAsOff() =>
        DisclosureSettingForm.From(null).ToBody().ShouldBe(new DisclosureSettingsItem(false));

    /// <summary>BO-DS7: only a Save that turns the setting on asks first.</summary>
    [TestCase(false, true, true)]
    [TestCase(false, false, false)]
    [TestCase(true, false, false)]
    [TestCase(true, true, false)]
    public void OnlyTurningItOn_Asks(bool stored, bool now, bool asks)
    {
        var form = DisclosureSettingForm.From(new DisclosureSettingsItem(stored));

        form.NeedsDisclosure = now;

        form.TurnsOn.ShouldBe(asks);
    }

    [Test]
    public void TheQuestion_NamesTheTenant_AndSaysNothingMore_WhileTheFirstStageHasAText() =>
        DisclosureSettingForm.Question("North Advisory", DisclosureStatementDocuments.Third()).ShouldBe([Question]);

    /// <summary>BO-DS7: a firm that has written none, and one whose only texts are of the second stage.</summary>
    [Test]
    public void TheQuestion_AlsoSaysThatTheFirstStageHasNoText()
    {
        var first = DisclosureStatementDocuments.First();
        var secondStageOnly = first with
        {
            Sections = first.Sections.Select(section => section.Stage == "Advice" ? section : section with { Text = null }).ToList()
        };

        DisclosureSettingForm.Question("North Advisory", DisclosureStatementDocuments.None()).ShouldBe([Question, EmptyFirstStage]);
        DisclosureSettingForm.Question("North Advisory", secondStageOnly).ShouldBe([Question, EmptyFirstStage]);
    }
}
