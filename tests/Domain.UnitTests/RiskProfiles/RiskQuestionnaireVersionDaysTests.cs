using System.Globalization;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.RiskProfiles;

/// <summary>Risk-profiles R21: the stated days that the answers to a version of the questionnaire may have.</summary>
public class RiskQuestionnaireVersionDaysTests
{
    [TestCase("1900-01-01")]
    [TestCase("2027-01-01")]
    public void TheCurrentVersion_TakesAnyDay(string statedOn)
    {
        RiskQuestionnaireVersion.TakesAnswersOf(DateOnly.Parse(statedOn, CultureInfo.InvariantCulture), null).ShouldBeTrue();
    }

    // The next version was written at 20:00 UTC on 9 December, which is 09:00 on the 10th in New Zealand.
    [TestCase("2026-12-09T20:00:00Z", "2025-03-01", true)]
    [TestCase("2026-12-09T20:00:00Z", "2026-12-09", true)]
    [TestCase("2026-12-09T20:00:00Z", "2026-12-10", true)]
    [TestCase("2026-12-09T20:00:00Z", "2026-12-11", false)]
    // In winter New Zealand is 12 hours ahead: at 11:59 UTC it is still the 9th there, and at 12:00 UTC it is the 10th.
    [TestCase("2026-06-09T11:59:00Z", "2026-06-09", true)]
    [TestCase("2026-06-09T11:59:00Z", "2026-06-10", false)]
    [TestCase("2026-06-09T12:00:00Z", "2026-06-10", true)]
    [TestCase("2026-06-09T12:00:00Z", "2026-06-11", false)]
    public void AnEarlierVersion_TakesADayUpToTheDayInNewZealandOnWhichTheNextOneWasWritten(
        string replacedAt, string statedOn, bool taken)
    {
        RiskQuestionnaireVersion
            .TakesAnswersOf(
                DateOnly.Parse(statedOn, CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(replacedAt, CultureInfo.InvariantCulture))
            .ShouldBe(taken);
    }
}
