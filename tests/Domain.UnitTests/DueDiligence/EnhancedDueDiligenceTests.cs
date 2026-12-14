using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-enhanced R6 to R9: the enhanced part of a submission.</summary>
public class EnhancedDueDiligenceTests
{
    private const string Reason = "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business.";

    [Test]
    public void Create_KeepsTheCircumstancesAndTheSourcesInTheirOrder_AndTheReasonTrimmed()
    {
        var enhanced = EnhancedDueDiligence.Create(
            [EnhancedCircumstance.AssessedRisk, EnhancedCircumstance.HighRiskCountry],
            "  " + Reason + " ",
            [ExaminedSource.SourceOfFunds, ExaminedSource.SourceOfWealth]);

        enhanced.Circumstances.ShouldBe([EnhancedCircumstance.HighRiskCountry, EnhancedCircumstance.AssessedRisk]);
        enhanced.Reason.ShouldBe(Reason);
        enhanced.Examines.ShouldBe([ExaminedSource.SourceOfWealth, ExaminedSource.SourceOfFunds]);
        enhanced.ExaminesSource(ExaminedSource.SourceOfWealth).ShouldBeTrue();
    }

    [Test]
    public void Create_TakesOneCircumstance_AndAllFour()
    {
        EnhancedDueDiligence.Create([EnhancedCircumstance.PoliticallyExposedPerson], Reason, [ExaminedSource.SourceOfWealth])
            .Circumstances.ShouldBe([EnhancedCircumstance.PoliticallyExposedPerson]);
        EnhancedDueDiligence.Create(Enum.GetValues<EnhancedCircumstance>(), Reason, [ExaminedSource.SourceOfFunds])
            .Circumstances.Count.ShouldBe(4);
    }

    [Test]
    public void Create_TakesOneExaminedSource()
    {
        var enhanced = EnhancedDueDiligence.Create([EnhancedCircumstance.AssessedRisk], Reason, [ExaminedSource.SourceOfFunds]);

        enhanced.Examines.ShouldBe([ExaminedSource.SourceOfFunds]);
        enhanced.ExaminesSource(ExaminedSource.SourceOfWealth).ShouldBeFalse();
    }

    private static IEnumerable<TestCaseData> WrongCircumstances()
    {
        yield return new TestCaseData((object?)null).SetName("NoList");
        yield return new TestCaseData((object)Array.Empty<EnhancedCircumstance>()).SetName("NoCircumstance");
        yield return new TestCaseData((object)new[] { EnhancedCircumstance.AssessedRisk, EnhancedCircumstance.AssessedRisk })
            .SetName("ARepeat");
        yield return new TestCaseData((object)new[] { (EnhancedCircumstance)4 }).SetName("AnUndefinedValue");
    }

    [TestCaseSource(nameof(WrongCircumstances))]
    public void ARefusedListOfCircumstances_IsRefusedAtCircumstances(EnhancedCircumstance[]? circumstances)
    {
        EnhancedDueDiligence.RefusalsOf(circumstances, Reason, [ExaminedSource.SourceOfWealth])
            .ShouldBe([new DueDiligenceRefusal("Circumstances", EnhancedDueDiligence.CircumstancesMessage)]);
        Should.Throw<DomainException>(() => EnhancedDueDiligence.Create(circumstances!, Reason, [ExaminedSource.SourceOfWealth]))
            .Message.ShouldBe(EnhancedDueDiligence.CircumstancesMessage);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void NoReason_IsRefusedAtReason(string? reason)
    {
        EnhancedDueDiligence.RefusalsOf([EnhancedCircumstance.AssessedRisk], reason, [ExaminedSource.SourceOfWealth])
            .ShouldBe([new DueDiligenceRefusal("Reason", EnhancedDueDiligence.ReasonMessage)]);
    }

    [Test]
    public void AReasonOf1000_IsTaken_AndOneOf1001IsRefused()
    {
        EnhancedDueDiligence.Create([EnhancedCircumstance.AssessedRisk], new string('r', 1000), [ExaminedSource.SourceOfWealth])
            .Reason.Length.ShouldBe(1000);
        EnhancedDueDiligence.RefusalsOf([EnhancedCircumstance.AssessedRisk], new string('r', 1001), [ExaminedSource.SourceOfWealth])
            .ShouldBe([new DueDiligenceRefusal("Reason", EnhancedDueDiligence.ReasonMessage)]);
    }

    private static IEnumerable<TestCaseData> WrongSources()
    {
        yield return new TestCaseData((object?)null).SetName("NoList");
        yield return new TestCaseData((object)Array.Empty<ExaminedSource>()).SetName("NoSource");
        yield return new TestCaseData((object)new[] { ExaminedSource.SourceOfFunds, ExaminedSource.SourceOfFunds }).SetName("ARepeat");
        yield return new TestCaseData((object)new[] { (ExaminedSource)2 }).SetName("AnUndefinedValue");
    }

    [TestCaseSource(nameof(WrongSources))]
    public void ARefusedListOfSources_IsRefusedAtExamines(ExaminedSource[]? examines)
    {
        EnhancedDueDiligence.RefusalsOf([EnhancedCircumstance.AssessedRisk], Reason, examines)
            .ShouldBe([new DueDiligenceRefusal("Examines", EnhancedDueDiligence.ExaminesMessage)]);
    }

    [Test]
    public void EveryFieldMissing_IsRefusedAtEachOfTheThree()
    {
        EnhancedDueDiligence.RefusalsOf(null, null, null).Select(refusal => refusal.Field)
            .ShouldBe(["Circumstances", "Reason", "Examines"]);
    }

    [Test]
    public void NoMessage_HoldsTheReason()
    {
        var reason = "Secret reason about the Customer " + new string('x', 1000);

        EnhancedDueDiligence.RefusalsOf([EnhancedCircumstance.AssessedRisk], reason, [ExaminedSource.SourceOfWealth])
            .ShouldAllBe(refusal => !refusal.Message.Contains("Secret"));
    }

    [Test]
    public void TwoPartsWithTheSameValues_AreEqual()
    {
        EnhancedDueDiligence.Create([EnhancedCircumstance.AssessedRisk], Reason, [ExaminedSource.SourceOfWealth])
            .ShouldBe(EnhancedDueDiligence.Create([EnhancedCircumstance.AssessedRisk], " " + Reason, [ExaminedSource.SourceOfWealth]));
    }
}
