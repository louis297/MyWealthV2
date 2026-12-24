using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-disclosure "Words": what the pages of the disclosure statement and of its setting say. None of them says
/// that a text holds what a rule asks for, and none stands in the place of a text of the firm (BO-DS17).</summary>
public static class DisclosureText
{
    /// <summary>The member of <c>errors</c> of the setting (advice-disclosure R30).</summary>
    public const string SettingMember = "Disclosure";

    public const string Setting = "Give advice only after disclosure";

    public const string SettingNote =
        "While this is on, an advice record is given only when the customer was given, on or before the day of the advice, every section of the first stage that has a text and the statement about their adviser, and none of them has changed materially since. Advice records that were given are not touched. Nothing else is stopped: not an assignment, a rebalance or an order. The sections given with the advice and an acknowledgement are not asked for.";

    /// <summary>BO-DS7: asked too when no section of the first stage has a text.</summary>
    public const string TurnOnWithNoFirstStage =
        "This firm has no text in any section of the first stage. With this on, no advice record of the firm can be given until a version has one.";

    public const string NoStatement =
        "This firm has no disclosure statement. The platform writes none: the words are the firm's own. Until a version is written, the people of the firm have nothing to record as given.";

    public const string NoText = "No text. The firm states nothing here.";

    public const string FeeSchedules = "Advisory fee schedules today";

    public const string NoFeeSchedule = "The firm has no advisory fee schedule today.";

    public const string FeeSchedulesNote =
        "The rates are read from the firm's fee schedules and are never typed here. Every read of this section shows the rates of its day beside it.";

    public const string ChangedInThisVersion = "Changed materially in this version";

    public const string NoLongerCurrent =
        "This version is no longer the current one. The disclosure lines that name it still read by it.";

    /// <summary>Over the form of a new version.</summary>
    public const string FormNote =
        "These are the firm's own words, and a customer reads them as they are written here. The platform does not check what a text says. The line under each section says what the section is for, as the platform reads the regulations. It is no advice about what a firm must write.";

    public const string ChangesMaterially = "This version changes this section materially";

    public const string FirstText = "A first text always counts as a change.";

    public const string TickHint =
        "Tick a section when a customer who was given it before should be given it again. A correction of a spelling needs no tick. A section may be ticked although its text is the same, when what the text points at has changed, such as the fee schedule.";

    public const string ChangeNote = "What this version changes";

    public const string ChangeNoteHint =
        "In words that a person of the firm could say to a customer. An adviser sees it beside each section that reads as changed.";

    public const string NothingChanged = "Nothing is changed.";

    /// <summary>BO-DS13: the sentences of the step, each only when it applies.</summary>
    public const string NothingChangedMaterially =
        "No section is named as changed materially. Nothing is asked of anyone: a customer who was given a section before still reads as given, also where its text is another now.";

    public const string FirstStageIsEmpty =
        "No section of the first stage has a text. Every customer then reads as not given all of it.";

    public const string SettingIsOn =
        "This firm gives advice only after its disclosure. An advice record for a customer who reads as changed or not given is refused until the customer is given it.";

    public const string NothingIsSent =
        "Nothing is sent to a customer, and no disclosure line and no advice record is changed.";

    /// <summary>BO-DS15.</summary>
    public const string Stale =
        "Someone wrote a new version while this form was open. Open the new version and make your change again.";

    public static string Becomes(int version) =>
        $"Version {version} becomes the firm's disclosure statement at once. A version is never changed or removed: a correction is another version.";

    public static string ChangedMaterially(string sections) =>
        $"Changed materially: {sections}. A customer who was given one of these before then reads as changed, until a person of the firm gives it again or explains the change.";

    public static string AnotherText(string sections) => $"The text is another and the section is not ticked: {sections}.";

    public static string NoTextAnyMore(string sections) => $"No text any more: {sections}. A section with no text is asked of nobody.";

    /// <summary>BO-DS14: on the page Advice, after the write.</summary>
    public static string Written(int version) =>
        $"Version {version} is now the firm's disclosure statement. No disclosure line is changed.";

    /// <summary>What a section is for, over its text in the form (advice-disclosure R6).</summary>
    public static string Purpose(string section) => section switch
    {
        "Products" => "The types of financial advice products the firm gives advice about. When it advises on the products of particular providers only: that it does, and who they are.",
        "Limits" => "The material limits or restrictions on the nature and scope of the advice.",
        "Reliability" => "Each reliability event that happened to the firm, with its date. Leave it empty when the firm states none.",
        DisclosureSectionItem.Fees => "The fees, expenses and other amounts a customer will or may pay for the advice: when, how much or how it is worked out, the terms of payment, and that acting on the advice will or may cost fees. Do not type the advisory fee rates: they are read from the fee schedules.",
        "Conflicts" => "Each conflict of interest and the steps taken to manage it. Each commission or other incentive: when it is given, by whom and to whom, its amount or value, and the steps taken.",
        "Complaints" => "How to complain, an overview of the firm's complaints process, and its dispute resolution scheme with its name, its contact details and that it is free and independent.",
        "Duties" => "The duties that bind the firm and the people who advise for it.",
        _ => ""
    };

    /// <summary>"3,900 characters left", or how many are too many.</summary>
    public static string Left(int left)
    {
        var count = Math.Abs(left).ToString("#,##0", CultureInfo.InvariantCulture);
        var characters = Math.Abs(left) == 1 ? "character" : "characters";
        return left < 0 ? $"{count} {characters} too many" : $"{count} {characters} left";
    }

    /// <summary>BO-DS7: asked before a Save that turns the setting on.</summary>
    public static string TurnOnQuestion(string tenant) =>
        $"Turn this on for {tenant}? From then the people of the firm can give an advice record only after the firm's disclosure. Check with the firm that it records its disclosure on the platform, and that each of its advisers has an adviser statement: a TenantAdmin of the firm writes those in the Adviser Portal, and the Back Office does not read them.";

    /// <summary>A section by its name (advice-disclosure R5).</summary>
    public static string Section(string section) => section switch
    {
        "Products" => "Products and providers",
        "Limits" => "Limits of the advice",
        "Reliability" => "Reliability events of the firm",
        DisclosureSectionItem.Fees => "Fees",
        "Conflicts" => "Conflicts of interest and incentives",
        "Complaints" => "Complaints and dispute resolution",
        "Duties" => "Duties",
        _ => section
    };

    /// <summary>The heading over the sections of a stage (advice-disclosure R6).</summary>
    public static string Stage(string stage) => stage switch
    {
        DisclosureSectionItem.NatureAndScope => "Given when the nature and scope of the advice is known",
        "Advice" => "Given with the advice",
        _ => stage
    };

    public static string Sections(IEnumerable<string> sections) => string.Join(", ", sections.Select(Section));

    public static string ChangedIn(int version) => $"Last changed materially in version {version}";

    /// <summary>"2027-03-10 02:15 UTC", as every page of the Back Office writes a time.</summary>
    public static string At(DateTimeOffset at) => at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    /// <summary>An amount that a band starts at: "500,000".</summary>
    public static string Amount(decimal amount) => amount.ToString("#,##0.####", CultureInfo.InvariantCulture);

    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
