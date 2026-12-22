using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

/// <summary>Rich-demo-seed R39: which Customers of the Custodial accounts get which fact find and which assessments. The
/// whole run of the functional tests has three of these Customers; the plan at scale 1 has the ordinary ones too.</summary>
public class RichSeedAdvicePlanTests
{
    private static readonly DateOnly RunDay = new(2026, 12, 23);
    private static readonly RiskQuestionnaireVersion Questionnaire = RiskQuestionnaireVersion.Starting(1);

    private static readonly RichSeedSettings Full = new(RichSeedSettings.DefaultSeed, 1m);
    private static readonly RichSeedSettings Small = new(RichSeedSettings.DefaultSeed, 0.125m);

    [Test]
    public void AtEveryScale_EachCustomerOfACustodialAccount_IsPlannedOnce()
    {
        foreach (var settings in new[] { Full, Small })
        {
            var people = RichSeedPeople.Plan(settings);

            var planned = RichSeedAdvice.Plan(settings, people, RunDay);

            planned.Count.ShouldBe(RichSeedCustodial.AccountCount(settings));
            planned.Select(entry => entry.Customer).Distinct().Count().ShouldBe(planned.Count);
            planned.ShouldAllBe(entry => !entry.Customer.Disabled);
        }
    }

    [Test]
    public void AtEveryScale_TheFirstThreeCustomers_HoldWhatIsOutOfTheOrdinary()
    {
        foreach (var settings in new[] { Full, Small })
        {
            var planned = RichSeedAdvice.Plan(settings, RichSeedPeople.Plan(settings), RunDay);
            planned.Count.ShouldBeGreaterThanOrEqualTo(3);

            // No goals yet, and one assessment, withdrawn.
            planned[0].FactFind.ShouldNotBeNull().Goals.ShouldBeNull();
            planned[0].Assessments.ShouldHaveSingleItem().Withdrawal.ShouldNotBeNullOrWhiteSpace();

            // Two assessments, the later one lower than its answers give.
            planned[1].Assessments.Count.ShouldBe(2);
            planned[1].Assessments[0].Profile.ShouldBeNull();
            planned[1].Assessments[1].StatedOn.ShouldBeGreaterThan(planned[1].Assessments[0].StatedOn);
            var lowered = Position(planned[1].Assessments[1].Profile);
            lowered.ShouldBeLessThan(Outcome(planned[1].Assessments[1]).WorkedOutProfile.Position);

            // No fact find, and a profile above the ceiling of its answers.
            planned[2].FactFind.ShouldBeNull();
            var above = planned[2].Assessments.ShouldHaveSingleItem();
            Position(above.Profile).ShouldBeGreaterThan(Outcome(above).Ceiling.ShouldNotBeNull().Position);
        }
    }

    [Test]
    public void EveryOtherCustomer_HasACompleteFactFindInNzd_AndOneAssessmentWithTheWorkedOutProfile()
    {
        var planned = RichSeedAdvice.Plan(Full, RichSeedPeople.Plan(Full), RunDay);

        planned.Count.ShouldBeGreaterThan(3);
        foreach (var entry in planned.Skip(3))
        {
            var factFind = entry.FactFind.ShouldNotBeNull();
            var situation = factFind.Situation.ShouldNotBeNull();
            situation.Lines.ShouldNotBeNull().Count.ShouldBeInRange(3, 6);
            situation.Lines.ShouldAllBe(line => line!.Currency == "NZD" && line.Amount > 0m);
            situation.SavingsPerYear.ShouldNotBeNull().Currency.ShouldBe("NZD");
            factFind.Needs.ShouldNotBeNull();
            factFind.Experience.ShouldNotBeNull();
            factFind.Goals.ShouldNotBeNull().Items.ShouldNotBeNull().Count.ShouldBeInRange(1, 3);

            var assessment = entry.Assessments.ShouldHaveSingleItem();
            (assessment.Profile, assessment.Reason, assessment.Withdrawal).ShouldBe((null, null, null));
        }
    }

    [Test]
    public void EveryAssessment_AnswersTheStartingQuestionnaire_AndGivesAReasonWhenItSetsAnotherProfile()
    {
        var planned = RichSeedAdvice.Plan(Full, RichSeedPeople.Plan(Full), RunDay);

        planned.Count.ShouldBeGreaterThan(0);
        foreach (var assessment in planned.SelectMany(entry => entry.Assessments))
        {
            RiskProfileAssessment.Refusals(Questionnaire, Answers(assessment), assessment.Profile, assessment.Reason).ShouldBeEmpty();
            assessment.StatedOn.ShouldBeLessThanOrEqualTo(RunDay);
        }
    }

    [Test]
    public void TheSameSeed_PlansTheSameFacts()
    {
        var people = RichSeedPeople.Plan(Full);

        Amounts().ShouldNotBeEmpty();
        Amounts().ShouldBe(Amounts());

        List<decimal?> Amounts() => RichSeedAdvice.Plan(Full, people, RunDay)
            .SelectMany(entry => entry.FactFind?.Situation?.Lines ?? [])
            .Select(line => line!.Amount)
            .ToList();
    }

    private static int Position(string? profile) => Questionnaire.ProfileNamed(profile).ShouldNotBeNull().Position;

    private static RiskOutcome Outcome(RichSeedAdvice.PlannedAssessment assessment) => Questionnaire.Outcome(Answers(assessment));

    private static List<RiskAnswerChoice> Answers(RichSeedAdvice.PlannedAssessment assessment) =>
        assessment.Answers.Select((answer, index) => new RiskAnswerChoice(index + 1, answer)).ToList();
}
