extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-due-diligence BO-D18: the Checks column, the failure labels and the country of a provider.</summary>
public class DueDiligenceTextTests
{
    private static readonly DateTimeOffset Earlier = new(2026, 12, 18, 2, 13, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 12, 18, 2, 14, 0, TimeSpan.Zero);

    [Test]
    public void Checks_OfAConnectionNeverUsed_SaysNoCheckSentYet()
    {
        DueDiligenceText.Checks(null).ShouldBe("No check sent yet");
        DueDiligenceText.Checks(new ProviderChecksItem(null, null, null)).ShouldBe("No check sent yet");
    }

    [Test]
    public void Checks_OfAConnectionThatAnswered_SaysWhen() =>
        DueDiligenceText.Checks(new ProviderChecksItem(Later, Earlier, "Timeout")).ShouldBe("Last answered 2026-12-18 02:14 UTC");

    [Test]
    public void Checks_OfAConnectionThatFailsSinceItsLastAnswer_SaysSinceWhenAndWhy()
    {
        DueDiligenceText.Checks(new ProviderChecksItem(Earlier, Later, "Timeout"))
            .ShouldBe("Failing since 2026-12-18 02:14 UTC: Provider did not answer in time");
        DueDiligenceText.Checks(new ProviderChecksItem(null, Later, "Unreachable"))
            .ShouldBe("Failing since 2026-12-18 02:14 UTC: Provider not reachable");
    }

    [TestCase("Unreachable", "Provider not reachable")]
    [TestCase("Timeout", "Provider did not answer in time")]
    [TestCase("Unauthorized", "Provider refused the key")]
    [TestCase("Unavailable", "Provider unavailable")]
    [TestCase("BadResponse", "Answer not understood")]
    [TestCase("InvalidAnswer", "Answer cannot be stored")]
    [TestCase("SomethingNew", "SomethingNew")]
    public void FailureLabel_NamesEachFailure_AndShowsAnyOtherAsItCame(string failure, string label) =>
        DueDiligenceText.FailureLabel(failure).ShouldBe(label);

    [Test]
    public void Country_IsTheNameWithTheCode_OrTheCodeAlone()
    {
        DueDiligenceText.Country("NZ", "New Zealand").ShouldBe("New Zealand (NZ)");
        DueDiligenceText.Country("XK", null).ShouldBe("XK");
    }
}
