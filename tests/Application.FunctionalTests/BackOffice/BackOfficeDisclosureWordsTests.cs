extern alias BackOfficeHost;

using System.Text.RegularExpressions;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-disclosure BO-DS17, BO-DS18: no page of the cut says that a text holds what a rule asks for, and the Back
/// Office reads nothing of what a firm records on its own. The project copies the sources of the pages beside the tests.</summary>
public class BackOfficeDisclosureWordsTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "back-office-disclosure");

    private static readonly Regex Forbidden = new(@"\b(valid|compliant|complete|approved|required by law)\b", RegexOptions.IgnoreCase);

    [Test]
    public void NoSourceOfThePages_HoldsAWordThatVouches()
    {
        var sources = Directory.GetFiles(Folder).ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
        foreach (var page in new[]
                 {
                     "TenantAdvice.razor.txt", "TenantDisclosureStatementNew.razor.txt", "TenantDisclosureStatementVersion.razor.txt",
                     "DisclosureStatementBlock.razor.txt", "DisclosureStatementForm.cs.txt", "DisclosureSettingForm.cs.txt",
                     "DisclosureWriteRefusal.cs.txt", "DisclosureText.cs.txt"
                 })
            sources.Keys.ShouldContain(page);

        foreach (var (name, source) in sources)
            Forbidden.Matches(source).Select(match => match.Value).ShouldBeEmpty($"in {name}");
    }

    [Test]
    public void TheScan_FindsEachWord() =>
        Forbidden.Matches("Valid and compliant: a complete text, approved and required by law.").Count.ShouldBe(5);

    /// <summary>BO-DS18: the API client has no read of an adviser statement, of a disclosure line or of an advice record.</summary>
    [Test]
    public void TheApiClient_ReadsNothingThatAFirmRecordsOnItsOwn() =>
        typeof(IPlatformApi).GetMethods().Select(method => method.Name)
            .Where(name => Regex.IsMatch(name, "AdviserStatement|DisclosureLine|Disclosures|AdviceRecord"))
            .ShouldBeEmpty();
}
