extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-disclosure "The form of a new version" (BO-DS10 to BO-DS12).</summary>
public partial class DisclosureStatementFormTests
{
    private static readonly string[] All = ["Products", "Limits", "Reliability", "Fees", "Conflicts", "Complaints", "Duties"];

    private static DisclosureSectionRow Row(DisclosureStatementForm form, string section) =>
        form.Rows.Single(row => row.Section == section);

    /// <summary>BO-DS10.</summary>
    [Test]
    public void TheForm_OpensWithTheTextsOfTheCurrentVersion_AnEmptyNote_AndNothingTicked()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.Version(2));

        form.Replaces.ShouldBe(2);
        form.ChangeNote.ShouldBeEmpty();
        form.Rows.Select(row => row.Section).ShouldBe(All);
        form.Rows.Select(row => row.Stage).ShouldBe([.. Enumerable.Repeat("NatureAndScope", 5), "Advice", "Advice"]);
        Row(form, "Products").Text.ShouldBe(DisclosureStatementDocuments.Products);
        Row(form, "Fees").Text.ShouldBe(DisclosureStatementDocuments.NewFees);
        Row(form, "Reliability").Text.ShouldBeEmpty();
        form.Rows.ShouldAllBe(row => !row.Ticked);
    }

    [Test]
    public void ForVersion0_TheFormOpensEmpty()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.None());

        form.Replaces.ShouldBe(0);
        form.Rows.Select(row => row.Section).ShouldBe(All);
        form.Rows.ShouldAllBe(row => row.Text == "" && !row.Ticked && !row.CanTick);
    }

    /// <summary>BO-DS11: a section that has a text now may be ticked or not, whether its text was changed or not.</summary>
    [Test]
    public void ASectionWithATextNow_MayBeTicked_AndItsTickIsKeptWhileItsTextIsAway()
    {
        var fees = Row(DisclosureStatementForm.From(DisclosureStatementDocuments.First()), "Fees");
        (fees.CanTick, fees.Ticked, fees.IsFirstText).ShouldBe((true, false, false));

        fees.Ticked = true;
        fees.Ticked.ShouldBeTrue();

        fees.Text = "   ";
        (fees.CanTick, fees.Ticked).ShouldBe((false, false));

        fees.Text = "Another text.";
        (fees.CanTick, fees.Ticked).ShouldBe((true, true));
    }

    /// <summary>BO-DS11: a first text always counts as a change, and removing it restores the checkbox as it was.</summary>
    [Test]
    public void AFirstText_IsTicked_AndCannotBeUnticked()
    {
        var reliability = Row(DisclosureStatementForm.From(DisclosureStatementDocuments.First()), "Reliability");
        (reliability.CanTick, reliability.Ticked, reliability.IsFirstText).ShouldBe((false, false, false));

        reliability.Text = "An event of 2026-05-01.";
        (reliability.CanTick, reliability.Ticked, reliability.IsFirstText).ShouldBe((false, true, true));
        reliability.Ticked = false;
        reliability.Ticked.ShouldBeTrue();

        reliability.Text = "";
        (reliability.CanTick, reliability.Ticked, reliability.IsFirstText).ShouldBe((false, false, false));
    }

    /// <summary>BO-DS12: the characters as they are stored, without the spaces around them.</summary>
    [Test]
    public void ATextAndTheNote_AreCounted_AndOneThatIsTooLongIsNotSent()
    {
        (DisclosureStatementForm.TextLength, DisclosureStatementForm.NoteLength).ShouldBe((4000, 1000));
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.First());
        var limits = Row(form, "Limits");

        limits.Text = " " + new string('a', 3_990) + " ";
        (limits.Left, limits.IsTooLong, form.CanGoOn).ShouldBe((10, false, true));
        limits.Text = new string('a', 4_000);
        (limits.Left, limits.IsTooLong, form.CanGoOn).ShouldBe((0, false, true));
        limits.Text = new string('a', 4_003);
        (limits.Left, limits.IsTooLong, form.CanGoOn).ShouldBe((-3, true, false));

        limits.Text = "Short.";
        form.ChangeNote = new string('b', 1_000);
        (form.NoteLeft, form.CanGoOn).ShouldBe((0, true));
        form.ChangeNote = new string('b', 1_001);
        (form.NoteLeft, form.CanGoOn).ShouldBe((-1, false));
    }

    [TestCase(3_100, "3,100 characters left")]
    [TestCase(1, "1 character left")]
    [TestCase(0, "0 characters left")]
    [TestCase(-1, "1 character too many")]
    [TestCase(-1_200, "1,200 characters too many")]
    public void TheNumberThatIsLeft_IsSaidInWords(int left, string words) => DisclosureText.Left(left).ShouldBe(words);

    /// <summary>BO-DS12: "Nothing is changed." with equal texts and no tick. Spaces around a text, the line ends of a browser and
    /// the note are no change.</summary>
    [Test]
    public void WithEqualTextsAndNoTick_NothingIsChanged()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.First());
        form.IsChanged.ShouldBeFalse();

        form.ChangeNote = "A note alone.";
        Row(form, "Products").Text = DisclosureStatementDocuments.Products.Replace("\n", "\r\n") + "\n";
        Row(form, "Reliability").Text = "  ";
        (form.IsChanged, form.CanGoOn).ShouldBe((false, false));

        Row(form, "Fees").Ticked = true;
        (form.IsChanged, form.CanGoOn).ShouldBe((true, true));

        Row(form, "Fees").Ticked = false;
        Row(form, "Duties").Text = "";
        (form.IsChanged, form.CanGoOn).ShouldBe((true, true));

        DisclosureStatementForm.From(DisclosureStatementDocuments.None()).IsChanged.ShouldBeFalse();
    }
}
