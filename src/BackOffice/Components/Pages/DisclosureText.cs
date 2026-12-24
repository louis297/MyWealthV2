using System.Globalization;

namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-disclosure "Words": what the pages of the disclosure statement and of its setting say. None of them says
/// that a text holds what a rule asks for, and none stands in the place of a text of the firm (BO-DS17).</summary>
public static class DisclosureText
{
    /// <summary>The member of <c>errors</c> of the setting (advice-disclosure R30).</summary>
    public const string SettingMember = "";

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
