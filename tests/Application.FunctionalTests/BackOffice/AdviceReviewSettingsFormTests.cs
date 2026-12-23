extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-advice "Review of advice" (BO-A20 to BO-A22).</summary>
public class AdviceReviewSettingsFormTests
{
    private const string Last = "AssignedWithoutAdvice";

    private static readonly string[] All =
        ["FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged", "PortfolioWeightsChanged", Last];

    private static void ShouldBe(AdviceReviewSettingsItem item, int? review, int? riskProfile, params string[] kinds)
    {
        (item.ReviewMonths, item.RiskProfileMonths).ShouldBe((review, riskProfile));
        item.Kinds.ShouldBe(kinds);
    }

    [Test]
    public void TheForm_IsSetFromTheItem_AndSentWhole_WithTheNamesInOrder()
    {
        var form = AdviceReviewSettingsForm.From(new AdviceReviewSettingsItem(6, null, [Last, "FactFindChanged"]));

        (form.ReviewMonths, form.RiskProfileMonths).ShouldBe((6, null));
        AdviceReviewSettingsForm.Kinds.ShouldBe(All);
        All.Where(form.Names).ShouldBe(["FactFindChanged", Last]);
        ShouldBe(form.ToBody(), 6, null, "FactFindChanged", Last);

        form.Tick("FactFindChanged", false);
        form.Tick("PortfolioWeightsChanged", true);
        ShouldBe(form.ToBody(), 6, null, "PortfolioWeightsChanged", Last);
    }

    [Test]
    public void AMissingMember_ReadsAsTheStartingValues() =>
        ShouldBe(AdviceReviewSettingsForm.From(null).ToBody(), 12, 36, "FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged");

    /// <summary>BO-A21: from 1 to 120, and empty is sent as null.</summary>
    [Test]
    public void TheMonths_AreFrom1To120_OrEmpty()
    {
        var form = AdviceReviewSettingsForm.From(null);
        (AdviceReviewSettingsForm.MonthsLimits.Min, AdviceReviewSettingsForm.MonthsLimits.Max, AdviceReviewSettingsForm.MonthsLimits.MayBeEmpty)
            .ShouldBe((1, 120, true));

        (form.ReviewMonths, form.RiskProfileMonths) = (null, 500);
        (form.ToBody().ReviewMonths, form.ToBody().RiskProfileMonths).ShouldBe((null, 120));
        (form.ReviewMonths, form.RiskProfileMonths) = (0, null);
        (form.ToBody().ReviewMonths, form.ToBody().RiskProfileMonths).ShouldBe((1, null));
    }

    /// <summary>BO-A22: only a Save that newly ticks the last checkbox asks first.</summary>
    [TestCase(false, true, true)]
    [TestCase(false, false, false)]
    [TestCase(true, false, false)]
    [TestCase(true, true, false)]
    public void OnlyTurningTheLastOneOn_Asks(bool stored, bool now, bool asks)
    {
        var form = AdviceReviewSettingsForm.From(new AdviceReviewSettingsItem(12, 36, stored ? [Last] : []));

        form.Tick(Last, now);
        form.Tick("PortfolioWeightsChanged", true);
        form.ReviewMonths = null;

        form.TurnsOn.ShouldBe(asks);
    }

    [Test]
    public void TheQuestion_NamesTheTenant() =>
        AdviceText.TurnOnAssignedWithoutAdviceQuestion("North Advisory").ShouldBe(
            "Turn this on for North Advisory? At the next daily check every assignment of the firm that names no advice gets a reason.");

    /// <summary>BO-A21: a refusal goes to the group with the server's sentence, and a 409 above it.</summary>
    [Test]
    public void ARefusal_GoesToTheGroup_AndAStaleTenantAboveIt()
    {
        var refused = new PlatformApiException(400, """{"status":400,"errors":{"AdviceReview":["The server's sentence."]}}""");
        var stale = new PlatformApiException(409, """{"status":409,"code":"stale_row_version"}""");

        DueDiligenceSave.Refusal(refused, AdviceText.ReviewSettingsMember).ShouldBe(new SaveRefusal("The server's sentence.", null));
        DueDiligenceSave.Refusal(stale, AdviceText.ReviewSettingsMember)
            .ShouldBe(new SaveRefusal(null, "This tenant changed. Reload the page."));
    }
}
