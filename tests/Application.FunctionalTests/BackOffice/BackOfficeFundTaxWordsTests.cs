using System.Text.RegularExpressions;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-fund-tax BO-T9 to BO-T11: what the two pages do not do and do not say. The project copies their sources, and
/// that of the client of the platform API, beside the tests.</summary>
public class BackOfficeFundTaxWordsTests
{
    private const string Client = "PlatformApi.cs.txt";

    private static readonly string[] Pages = ["TenantConfig.razor.txt", "TenantManagedFund.razor.txt", "FundTaxText.cs.txt"];

    /// <summary>A word that says what a fund is or what a breach or an error means, in the place of what the firm states.</summary>
    private static readonly Regex Vouches = new(
        @"\b(is (not )?a (multi-rate )?PIE|portfolio investment entity|meets?|complies|compliant|valid|correct price|serious|matters?|material)\b",
        RegexOptions.IgnoreCase);

    private static string Source(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "back-office-fund-tax", name));

    /// <summary>BO-T11.</summary>
    [Test]
    public void NoSourceOfThePages_SaysWhatAFundIs_OrWhatABreachMeans()
    {
        foreach (var page in Pages)
            Vouches.Matches(Source(page)).Select(match => match.Value).ShouldBeEmpty($"in {page}");
    }

    [Test]
    public void TheScan_FindsEachWord() =>
        Vouches.Matches("This fund is a PIE and meets the requirement. It is a multi-rate PIE. The breach matters, a serious and material one.")
            .Count.ShouldBe(6);

    /// <summary>BO-T9: the answer of the tax settings has the IRD number of the fund, and no page names it.</summary>
    [Test]
    public void NoSourceOfThePages_NamesAnIrdNumber()
    {
        foreach (var page in Pages)
            Regex.Matches(Source(page), @"\bIRD|IrdNumber", RegexOptions.IgnoreCase).Select(match => match.Value).ShouldBeEmpty($"in {page}");
    }

    /// <summary>BO-T10: every call under <c>/managed-funds</c> is a read.</summary>
    [Test]
    public void TheApiClient_WritesNothingUnderManagedFunds()
    {
        var source = Source(Client);

        var calls = Regex.Matches(source, @"HttpMethod\.(\w+),\s*\$?""(/managed-funds[^""]*)""")
            .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}").ToList();

        calls.ShouldBe([
            "Get /managed-funds?tenantId={tenantId}&pageSize=100", "Get /managed-funds/{id}", "Get /managed-funds/{fundId}/tax-settings"
        ]);
        Regex.Matches(source, @"""/managed-funds").Count.ShouldBe(calls.Count, "a path that is not beside its method");
    }

    /// <summary>BO-T10: no report is asked for, nothing is downloaded, and the routes of the people who deal in a fund are not called.</summary>
    [Test]
    public void NoSource_RequestsAReport_Downloads_OrCallsADealingFund()
    {
        foreach (var name in Pages.Append(Client))
            Regex.Matches(Source(name), "/dealing-funds|/download|/reports/request|/reports/executions").Select(match => match.Value)
                .ShouldBeEmpty($"in {name}");

        foreach (var page in Pages)
            Source(page).ShouldNotContain("HttpClient", customMessage: $"{page} calls the platform through IPlatformApi only");
    }
}
