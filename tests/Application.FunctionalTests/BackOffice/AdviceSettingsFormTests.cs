extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-advice "Assignments" (BO-A2, BO-A3).</summary>
public class AdviceSettingsFormTests
{
    [Test]
    public void TheForm_IsSetFromTheItem_AndSentWhole()
    {
        var form = AdviceSettingsForm.From(new AdviceSettingsItem(true, 18));

        (form.NeedsAdvice, form.Months).ShouldBe((true, 18));
        form.ToBody().ShouldBe(new AdviceSettingsItem(true, 18));
    }

    [Test]
    public void AMissingMember_ReadsAsTheStartingValues() =>
        AdviceSettingsForm.From(null).ToBody().ShouldBe(new AdviceSettingsItem(false, 12));

    /// <summary>BO-A3: only a Save that turns the setting on asks first.</summary>
    [TestCase(false, true, true)]
    [TestCase(false, false, false)]
    [TestCase(true, false, false)]
    [TestCase(true, true, false)]
    public void OnlyTurningItOn_Asks(bool stored, bool now, bool asks)
    {
        var form = AdviceSettingsForm.From(new AdviceSettingsItem(stored, 12));

        form.NeedsAdvice = now;
        form.Months = 24;

        form.TurnsOn.ShouldBe(asks);
    }

    [Test]
    public void TheQuestion_NamesTheTenant() =>
        AdviceText.TurnOnQuestion("North Advisory").ShouldBe(
            "Turn this on for North Advisory? From then the people of the firm can assign a portfolio only with advice. Check with the firm that it records its advice on the platform.");

    /// <summary>BO-A3: a whole number from 1 to 120, and no Save while it is empty. The months are sent while the checkbox is
    /// off too.</summary>
    [Test]
    public void TheMonths_AreFrom1To120_AndMayNotBeEmpty()
    {
        var form = AdviceSettingsForm.From(new AdviceSettingsItem(false, 12));
        (AdviceSettingsForm.MonthsLimits.Min, AdviceSettingsForm.MonthsLimits.Max).ShouldBe((1, 120));
        form.CanSave.ShouldBeTrue();

        form.Months = null;
        form.CanSave.ShouldBeFalse();

        form.Months = 500;
        form.CanSave.ShouldBeTrue();
        form.ToBody().ShouldBe(new AdviceSettingsItem(false, 120));
        form.Months = 0;
        form.ToBody().ShouldBe(new AdviceSettingsItem(false, 1));
    }
}
