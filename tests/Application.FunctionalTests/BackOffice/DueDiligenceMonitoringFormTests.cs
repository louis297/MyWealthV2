extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-due-diligence "Account monitoring" (BO-D14).</summary>
public class MonitoringFormTests
{
    private static readonly MonitoringSettingsItem Own =
        new(["OwnerChange", "InAndOut"], new(300, 250, 120), new(5, 10, 20), 60, new(3, 6, 9));

    [Test]
    public void Checkboxes_FollowTheRules_InTheOrderOfTheGroup_AndTheNumbersFollowTheItem()
    {
        var form = MonitoringForm.From(Own);

        form.Rules.Select(rule => (rule.Name, rule.Ticked)).ShouldBe([
            ("PayerName", false), ("ExpectedDeposits", false), ("InAndOut", true), ("NewPayee", false), ("OwnerChange", true)
        ]);
        form.Rules.Select(rule => rule.Label).ShouldBe([
            "Payer name: the payer of a deposit is not the customer",
            "Expected deposits: more came in than the record expects",
            "In and out: money comes in and goes out within days",
            "New payee: a withdrawal to a bank account verified days ago",
            "Owner change: securities change their beneficial owner"
        ]);
        (form.ExpectedDepositsPercent.Low, form.ExpectedDepositsPercent.Medium, form.ExpectedDepositsPercent.High).ShouldBe((300, 250, 120));
        (form.InAndOutDays.Low, form.InAndOutDays.Medium, form.InAndOutDays.High).ShouldBe((5, 10, 20));
        (form.NewPayeeDays.Low, form.NewPayeeDays.Medium, form.NewPayeeDays.High).ShouldBe((3, 6, 9));
        form.InAndOutPercent.ShouldBe(60);
    }

    /// <summary>BO-D14: all five members, the rules ticked in the order of the group, and the numbers of a rule that is
    /// not ticked as they are.</summary>
    [Test]
    public void Body_HasEveryMember_WithTheNumbersOfARuleNotTicked()
    {
        var form = MonitoringForm.From(Own);

        form.CanSave.ShouldBeTrue();
        var body = form.ToBody();
        body.Rules.ShouldBe(["InAndOut", "OwnerChange"]);
        body.ExpectedDepositsPercent.ShouldBe(new BandNumbersItem(300, 250, 120));
        body.InAndOutDays.ShouldBe(new BandNumbersItem(5, 10, 20));
        body.InAndOutPercent.ShouldBe(60);
        body.NewPayeeDays.ShouldBe(new BandNumbersItem(3, 6, 9));
    }

    /// <summary>BO-D4: every number stays within its row's limits, and a Save waits while one is empty.</summary>
    [Test]
    public void Numbers_StayWithinTheirLimits_AndNoneMayBeEmpty()
    {
        var form = MonitoringForm.From(Own);
        form.ExpectedDepositsPercent.Low = 50;
        form.InAndOutDays.High = 91;
        form.NewPayeeDays.Medium = 0;
        form.InAndOutPercent = 101;

        var body = form.ToBody();
        body.ExpectedDepositsPercent.Low.ShouldBe(100);
        body.InAndOutDays.High.ShouldBe(90);
        body.NewPayeeDays.Medium.ShouldBe(1);
        body.InAndOutPercent.ShouldBe(100);

        form.InAndOutDays.Medium = null;
        form.CanSave.ShouldBeFalse();
        form.InAndOutDays.Medium = 10;
        form.InAndOutPercent = null;
        form.CanSave.ShouldBeFalse();
    }

    /// <summary>BO-D14: with no rule ticked the group says the check raises no alert.</summary>
    [Test]
    public void NoRuleTicked_SaysTheCheckRaisesNoAlert()
    {
        var form = MonitoringForm.From(Own);
        form.NoRuleNotice.ShouldBeNull();

        foreach (var rule in form.Rules)
            rule.Ticked = false;

        form.NoRuleNotice.ShouldBe("With no rule on, the check raises no alert. People of the firm can still raise one by hand.");
        form.ToBody().Rules.ShouldBeEmpty();
    }
}

/// <summary>Back-office-due-diligence "Record keeping" (BO-D15).</summary>
public class RecordKeepingFormTests
{
    [Test]
    public void Fields_FollowTheItem_AndTheBodyHasBothNumbers()
    {
        var form = RecordKeepingForm.From(new RecordKeepingItem(7, 45));

        (form.RetentionYears, form.ReviewOverdueDays).ShouldBe(((int?)7, (int?)45));
        form.CanSave.ShouldBeTrue();
        form.ToBody().ShouldBe(new RecordKeepingItem(7, 45));
    }

    [Test]
    public void Numbers_StayWithinTheirLimits_AndNeitherMayBeEmpty()
    {
        var form = RecordKeepingForm.From(new RecordKeepingItem(7, 45));
        form.RetentionYears = 4;
        form.ReviewOverdueDays = 400;

        form.ToBody().ShouldBe(new RecordKeepingItem(5, 365));

        form.RetentionYears = null;
        form.CanSave.ShouldBeFalse();
    }
}
