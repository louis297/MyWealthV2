extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-disclosure "Check and save" (BO-DS13 to BO-DS15).</summary>
public partial class DisclosureStatementFormTests
{
    private const string NoneTicked =
        "No section is named as changed materially. Nothing is asked of anyone: a customer who was given a section before still reads as given, also where its text is another now.";

    private const string EmptyFirstStage =
        "No section of the first stage has a text. Every customer then reads as not given all of it.";

    private const string SettingIsOn =
        "This firm gives advice only after its disclosure. An advice record for a customer who reads as changed or not given is refused until the customer is given it.";

    private const string NothingIsSent = "Nothing is sent to a customer, and no disclosure line and no advice record is changed.";

    private static string Becomes(int number) =>
        $"Version {number} becomes the firm's disclosure statement at once. A version is never changed or removed: a correction is another version.";

    private static string Ticked(string names) =>
        $"Changed materially: {names}. A customer who was given one of these before then reads as changed, until a person of the firm gives it again or explains the change.";

    /// <summary>BO-DS13: the first version of a firm, whose texts are all first texts.</summary>
    [Test]
    public void TheStep_OfAFirstVersion_NamesEverySectionThatGetsAText()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.None());
        Row(form, "Fees").Text = "No fee.";
        Row(form, "Products").Text = "Our own portfolios.";

        form.Step(adviceNeedsDisclosure: false).ShouldBe([Becomes(1), Ticked("Products and providers, Fees"), NothingIsSent]);
        form.Step(adviceNeedsDisclosure: true)
            .ShouldBe([Becomes(1), Ticked("Products and providers, Fees"), SettingIsOn, NothingIsSent]);
    }

    /// <summary>BO-DS13: a correction with no tick; the setting asks nothing new of anyone then.</summary>
    [Test]
    public void TheStep_OfACorrection_NamesTheTextsThatAreAnother_AndAreNotTicked()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.First());
        Row(form, "Limits").Text = "A correction.";
        Row(form, "Duties").Text = "Another correction.";

        form.Step(adviceNeedsDisclosure: true).ShouldBe(
        [
            Becomes(2), NoneTicked, "The text is another and the section is not ticked: Limits of the advice, Duties.", NothingIsSent
        ]);
    }

    /// <summary>BO-DS13: a section that loses its text is named once, as such, and only a tick of the first stage brings the
    /// sentence of the setting.</summary>
    [Test]
    public void TheStep_NamesTheSectionsThatLoseTheirText()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.First());
        Row(form, "Conflicts").Text = " ";
        Row(form, "Complaints").Ticked = true;

        form.Step(adviceNeedsDisclosure: true).ShouldBe(
        [
            Becomes(2), Ticked("Complaints and dispute resolution"),
            "No text any more: Conflicts of interest and incentives. A section with no text is asked of nobody.", NothingIsSent
        ]);

        Row(form, "Fees").Ticked = true;
        form.Step(adviceNeedsDisclosure: true).ShouldContain(SettingIsOn);
        form.Step(adviceNeedsDisclosure: false).ShouldNotContain(SettingIsOn);
    }

    [Test]
    public void TheStep_SaysThatTheFirstStageHasNoTextLeft()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.First());
        foreach (var row in form.Rows.Where(row => row.Stage == "NatureAndScope"))
        {
            row.Text = "";
        }

        form.Step(adviceNeedsDisclosure: false).ShouldBe(
        [
            Becomes(2), NoneTicked,
            "No text any more: Products and providers, Limits of the advice, Fees, Conflicts of interest and incentives. A section with no text is asked of nobody.",
            EmptyFirstStage, NothingIsSent
        ]);
        form.Step(adviceNeedsDisclosure: true).ShouldBe(
        [
            Becomes(2), NoneTicked,
            "No text any more: Products and providers, Limits of the advice, Fees, Conflicts of interest and incentives. A section with no text is asked of nobody.",
            EmptyFirstStage, SettingIsOn, NothingIsSent
        ]);
    }

    /// <summary>BO-DS14: the whole document, with the first texts among the material changes.</summary>
    [Test]
    public void TheBody_IsTheWholeDocument()
    {
        var form = DisclosureStatementForm.From(DisclosureStatementDocuments.First());
        Row(form, "Reliability").Text = " An event of 2026-05-01. ";
        Row(form, "Fees").Ticked = true;
        Row(form, "Conflicts").Text = "";
        form.ChangeNote = "  ";

        var body = form.ToBody();

        (body.Replaces, body.ChangeNote).ShouldBe((1, null));
        body.Sections.Select(section => section.Section).ShouldBe(["Products", "Limits", "Reliability", "Fees", "Complaints", "Duties"]);
        body.Sections.ShouldContain(new DisclosureSectionInput("Reliability", "An event of 2026-05-01."));
        body.Sections.ShouldContain(new DisclosureSectionInput("Products", DisclosureStatementDocuments.Products));
        body.MaterialChanges.ShouldBe(["Reliability", "Fees"]);

        form.ChangeNote = " Our fee rises. ";
        form.ToBody().ChangeNote.ShouldBe("Our fee rises.");
    }

    /// <summary>BO-DS15.</summary>
    [Test]
    public void ARefusal_GoesToItsPart_AndAStaleVersionIsSaidApart()
    {
        var stale = DisclosureWriteRefusal.From(new PlatformApiException(409, """{"status":409,"code":"stale_row_version"}"""));
        var refused = DisclosureWriteRefusal.From(new PlatformApiException(
            400,
            """{"status":400,"errors":{"Sections":["The sections are wrong."],"MaterialChanges":["The changes are wrong."],"ChangeNote":["The note is wrong."]}}"""));
        var other = DisclosureWriteRefusal.From(new PlatformApiException(400, """{"status":400,"errors":{"Replaces":["Replaces is required."]}}"""));
        var failed = DisclosureWriteRefusal.From(new PlatformApiException(503, "The platform does not answer."));

        (stale.IsStale, stale.AtParts.Count, stale.Other).ShouldBe((true, 0, null));
        DisclosureText.Stale.ShouldBe("Someone wrote a new version while this form was open. Open the new version and make your change again.");
        (refused.IsStale, refused.Other).ShouldBe((false, null));
        (refused.AtParts["Sections"], refused.AtParts["MaterialChanges"], refused.AtParts["ChangeNote"])
            .ShouldBe(("The sections are wrong.", "The changes are wrong.", "The note is wrong."));
        (other.IsStale, other.AtParts.Count, other.Other).ShouldBe((false, 0, """{"status":400,"errors":{"Replaces":["Replaces is required."]}}"""));
        failed.Other.ShouldBe("The platform does not answer.");
    }
}
