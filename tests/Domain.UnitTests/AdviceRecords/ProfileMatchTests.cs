using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.AdviceRecords.AdviceContents;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Advice-records R22: the profile match of a recommendation.</summary>
public class ProfileMatchTests
{
    private static readonly string[] List = ["Conservative", "Balanced", "Growth"];

    [TestCase(SuitedProfileMatch.Named, ProfileMatch.Named)]
    [TestCase(SuitedProfileMatch.NotNamed, ProfileMatch.NotNamed)]
    [TestCase(SuitedProfileMatch.NotStated, ProfileMatch.NotStated)]
    public void TheAnswerOfThePortfolio_MapsToTheMatch_AndNoAssessmentIsNoProfile(SuitedProfileMatch answer, ProfileMatch match)
    {
        ProfileMatches.Of(answer, hasProfile: true).ShouldBe(match);
        ProfileMatches.Of(answer, hasProfile: false).ShouldBe(ProfileMatch.NoProfile);
    }

    [Test]
    public void ARecommendationOfNoPortfolio_HasNoMatch()
    {
        ProfileMatches.Of(null, hasProfile: true).ShouldBeNull();
        ProfileMatches.Of(null, hasProfile: false).ShouldBeNull();
        var basis = Basis(held: PortfolioId, match: SuitedProfileMatch.NotNamed);

        Row(Entry(AdviceAction.Remove, AnAccount)).MatchIn(basis).ShouldBeNull();
        Row(Entry(AdviceAction.Keep, AnAccount)).MatchIn(Basis(held: null)).ShouldBeNull();
        Row(Entry(AdviceAction.Keep, AnAccount)).MatchIn(basis).ShouldBe(ProfileMatch.NotNamed, "a Keep is of the portfolio the account follows");
        Row(Entry(AdviceAction.Change, AnAccount, OtherPortfolio)).MatchIn(basis).ShouldBe(ProfileMatch.Named, "a Change is of the one it names");
        Row(Entry(portfolio: APortfolio)).MatchIn(basis).ShouldBe(ProfileMatch.NotNamed);
    }

    [Test]
    public void AProfileWhoseNameLeftTheFirmsList_IsNeverNamed()
    {
        Match(["Aggressive"], "Aggressive").ShouldBe(ProfileMatch.NotStated);
        Match(["Aggressive", "Growth"], "Aggressive").ShouldBe(ProfileMatch.NotNamed);
        Match(["Growth"], "Growth").ShouldBe(ProfileMatch.Named);

        static ProfileMatch? Match(string[] suited, string profile)
        {
            var portfolio = Portfolio.Create(TenantId, "Growth 80/20", Currency.Create("NZD", "New Zealand Dollar", 2), [(10, 100m)]);
            portfolio.StatePurpose(null, null, suited, At);
            return ProfileMatches.Of(portfolio.MatchFor(profile, List), hasProfile: true);
        }
    }

    private static AdviceRecommendation Row(AdviceRecommendationEntry entry) => Open(Of(entry)).Recommendations[0];
}
