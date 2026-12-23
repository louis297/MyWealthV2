using System.Text.RegularExpressions;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-advice BO-A16: no page of the cut says that a questionnaire or a setting is a good one, or that a firm
/// meets a rule. The project copies the sources of the pages beside the tests.</summary>
public class BackOfficeAdviceWordsTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "back-office-advice");

    [Test]
    public void NoSourceOfThePages_HoldsAWordThatVouches()
    {
        var sources = Directory.GetFiles(Folder).ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
        foreach (var page in new[] { "TenantAdvice.razor.txt", "TenantRiskQuestionnaireNew.razor.txt", "TenantRiskQuestionnaireVersion.razor.txt", "RiskQuestionnaireBlock.razor.txt", "AdviceText.cs.txt", "TenantProjectionAssumptionsNew.razor.txt", "TenantProjectionAssumptionsVersion.razor.txt", "ProjectionAssumptionsBlock.razor.txt", "ProjectionAssumptionsForm.cs.txt" })
            sources.Keys.ShouldContain(page);

        foreach (var (name, source) in sources)
            Regex.Matches(source, @"\b(valid|validated|suitable|compliant)\b", RegexOptions.IgnoreCase)
                .Select(match => match.Value)
                .ShouldBeEmpty($"in {name}");
    }
}
