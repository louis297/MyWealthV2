extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-due-diligence "Risk ratings" (BO-D5 to BO-D8).</summary>
public class RiskRatingsFormTests
{
    private static readonly IReadOnlyList<RiskRatingItem> Starting =
    [
        new("Low", "Low", false, null),
        new("Medium", "Medium", false, 24),
        new("High", "High", true, 12)
    ];

    private const string ConfirmTail =
        "Every approved due diligence record that carries one of these names gets a review reason at the next review check, and has no scheduled review until a person of the firm approves it again with a rating of the list. The reason stays if the name is put back later.";

    private static RiskRatingsForm StartingForm()
    {
        var form = RiskRatingsForm.From(Starting);
        form.Rows.Count.ShouldBe(Starting.Count);
        return form;
    }

    /// <summary>BO-D5: the rows of the item in their order.</summary>
    [Test]
    public void Rows_AreTheRatingsOfTheItem_InTheirOrder()
    {
        var form = StartingForm();

        form.Rows.Select(row => (row.Name, row.Band, row.RequiresEnhanced, row.ReviewMonths))
            .ShouldBe([("Low", "Low", false, (int?)null), ("Medium", "Medium", false, 24), ("High", "High", true, 12)]);
        RiskRatingsForm.Bands.ShouldBe(["Low", "Medium", "High"]);
    }

    /// <summary>BO-D5: Up and Down move a row; the first cannot go up and the last cannot go down.</summary>
    [Test]
    public void UpAndDown_MoveARow()
    {
        var form = StartingForm();

        form.CanMoveUp(0).ShouldBeFalse();
        form.CanMoveDown(2).ShouldBeFalse();
        form.CanMoveUp(2).ShouldBeTrue();
        form.CanMoveDown(0).ShouldBeTrue();

        form.MoveUp(2);
        form.Rows.Select(row => row.Name).ShouldBe(["Low", "High", "Medium"]);
        form.MoveDown(0);
        form.Rows.Select(row => row.Name).ShouldBe(["High", "Low", "Medium"]);
    }

    /// <summary>BO-D5: "Add rating" adds a row at the end with an empty name and the band Low, up to ten rows.</summary>
    [Test]
    public void AddRating_AddsALowRowAtTheEnd_UpToTen()
    {
        var form = StartingForm();

        form.CanAdd.ShouldBeTrue();
        form.Add();
        var added = form.Rows[^1];
        (added.Name, added.Band, added.RequiresEnhanced, added.ReviewMonths).ShouldBe(("", "Low", false, (int?)null));

        while (form.Rows.Count < RiskRatingsForm.MaxRows)
            form.Add();
        form.Rows.Count.ShouldBe(10);
        form.CanAdd.ShouldBeFalse();
    }

    /// <summary>BO-D5: "Remove" takes a row off and is disabled with one row.</summary>
    [Test]
    public void Remove_TakesARowOff_ButNotTheLastOne()
    {
        var form = StartingForm();

        form.Remove(1);
        form.Rows.Select(row => row.Name).ShouldBe(["Low", "High"]);
        form.CanRemove.ShouldBeTrue();
        form.Remove(0);
        form.CanRemove.ShouldBeFalse();
    }

    /// <summary>BO-D6: choosing a band sets the flag and the months of that row to the values of the band.</summary>
    [Test]
    public void ChoosingABand_SetsTheFlagAndTheMonthsOfThatRow()
    {
        var form = StartingForm();
        var low = form.Rows[0];

        form.SetBand(low, "High");
        (low.Band, low.RequiresEnhanced, low.ReviewMonths).ShouldBe(("High", true, (int?)12));
        form.SetBand(low, "Medium");
        (low.Band, low.RequiresEnhanced, low.ReviewMonths).ShouldBe(("Medium", false, (int?)24));
        form.SetBand(low, "Low");
        (low.Band, low.RequiresEnhanced, low.ReviewMonths).ShouldBe(("Low", false, (int?)null));
        form.Rows[1].ReviewMonths.ShouldBe(24);
    }

    /// <summary>BO-D7: the body is the rows in their order with all four members, an empty months field as null, and
    /// the months within 1 to 120.</summary>
    [Test]
    public void Body_IsTheRowsInTheirOrder_WithEveryMember()
    {
        var form = StartingForm();
        form.MoveUp(2);
        form.Rows[0].ReviewMonths = 0;
        form.Rows[2].ReviewMonths = 500;

        form.CanSave.ShouldBeTrue();
        form.ToBody().ShouldBe([
            new RiskRatingItem("Low", "Low", false, 1),
            new RiskRatingItem("High", "High", true, 12),
            new RiskRatingItem("Medium", "Medium", false, 120)
        ]);
    }

    [Test]
    public void Body_KeepsANameToFiftyCharacters()
    {
        var form = StartingForm();
        form.Rows[0].Name = new string('x', 60);

        form.ToBody()[0].Name.Length.ShouldBe(RiskRatingsForm.NameLength);
    }

    /// <summary>BO-D8: a rename takes the old name off; a change of case or of spaces at either end does not.</summary>
    [Test]
    public void NamesTakenOff_CountARename_ButNotACaseChange()
    {
        var form = StartingForm();
        form.NamesTakenOff().ShouldBeEmpty();
        form.ConfirmSentence().ShouldBeNull();

        form.Rows[0].Name = " low ";
        form.Rows[1].Name = "MEDIUM";
        form.NamesTakenOff().ShouldBeEmpty();

        form.Rows[2].Name = "High risk";
        form.NamesTakenOff().ShouldBe(["High"]);
        form.ConfirmSentence().ShouldBe("Taken off the list: High. " + ConfirmTail);
    }

    [Test]
    public void NamesTakenOff_CountARemovedRow_InTheOrderOfTheItem()
    {
        var form = RiskRatingsForm.From([.. Starting, new RiskRatingItem("Very high", "High", true, 6)]);

        form.Remove(3);
        form.Remove(2);
        form.Add();

        form.NamesTakenOff().ShouldBe(["High", "Very high"]);
        form.ConfirmSentence().ShouldBe("Taken off the list: High, Very high. " + ConfirmTail);
    }
}

/// <summary>Back-office-due-diligence "Review" (BO-D9).</summary>
public class ReviewFormTests
{
    [Test]
    public void Checkboxes_FollowTheChanges_AndTheMonthsFollowTheItem()
    {
        var form = ReviewForm.From(new ReviewSettingsItem(["BankAccountName"], 18));

        form.Changes.Select(change => (change.Name, change.Ticked))
            .ShouldBe([("TaxResidencyChanged", false), ("BankAccountName", true)]);
        form.Changes.Select(change => change.Label).ShouldBe([
            "Tax residency: the tax residency of the customer is no longer what the approval was shown",
            "Bank account name: a nominated bank account whose name does not hold the customer's name"
        ]);
        form.EnhancedReviewMonths.ShouldBe(18);
    }

    [Test]
    public void Body_IsTheTickedNamesInTheOrderOfTheGroup_AndTheMonthsOrNull()
    {
        var form = ReviewForm.From(new ReviewSettingsItem(["BankAccountName", "TaxResidencyChanged"], 12));

        form.ToBody().Changes.ShouldBe(["TaxResidencyChanged", "BankAccountName"]);
        form.ToBody().EnhancedReviewMonths.ShouldBe(12);

        foreach (var change in form.Changes)
            change.Ticked = false;
        form.EnhancedReviewMonths = null;
        form.CanSave.ShouldBeTrue();
        form.ToBody().Changes.ShouldBeEmpty();
        form.ToBody().EnhancedReviewMonths.ShouldBeNull();

        form.EnhancedReviewMonths = 121;
        form.ToBody().EnhancedReviewMonths.ShouldBe(120);
    }
}
