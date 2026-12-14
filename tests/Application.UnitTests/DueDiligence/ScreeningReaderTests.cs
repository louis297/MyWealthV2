using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R16, R41: covers and screened, worked out at the read and never stored.</summary>
public class ScreeningReaderTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    private static PersonParticulars Sam(string familyName = "Rivers") =>
        PersonParticulars.Create("Sam", null, familyName, new DateOnly(1990, 8, 12), null, Today);

    private static DueDiligenceRecord Record(PersonParticulars? particulars = null)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, particulars ?? Sam(), DueDiligenceRelationship.Create("Savings.", null, null, null), 5, At);
        return record;
    }

    private static DueDiligenceScreening OwnSearch(PersonParticulars? particulars = null) =>
        DueDiligenceScreening.OwnSearch(7, 0, 0, 0, particulars ?? Sam(), "Searched.", Today, Taylor, At);

    private static DueDiligenceScreening Pending(PersonParticulars? particulars = null) =>
        DueDiligenceScreening.Request(7, 0, 0, 0, particulars ?? Sam(), ScreeningTrigger.Submission, "simulator", null, At);

    private static ScreeningHit Hit(DueDiligenceScreening screening, ScreeningHitKind kind = ScreeningHitKind.PoliticallyExposedPerson) =>
        ScreeningHit.Open(screening, null, new ScreeningEntry(kind, "Sam Rivers", null, null, "Sample list", "Sample entry.", null), At);

    [Test]
    public void ACustomerWithNoRecord_IsNotAsked_AndNotScreened()
    {
        var screening = ScreeningReader.Of(null, [], []);

        screening.State.ShouldBe(ScreeningState.NotAsked);
        screening.Screened.ShouldBeFalse();
        screening.Parties.ShouldBeEmpty();
    }

    [Test]
    public void NoScreening_IsNotAsked_AndNotScreened()
    {
        var screening = ScreeningReader.Of(Record(), [], []);

        screening.State.ShouldBe(ScreeningState.NotAsked);
        screening.Screened.ShouldBeFalse();
        screening.Covered.ShouldBeFalse();
        var party = screening.Parties.ShouldHaveSingleItem();
        party.Covering.ShouldBeNull();
        party.Pending.ShouldBeNull();
        party.Screened.ShouldBeFalse();
    }

    [Test]
    public void APendingScreening_Waits_AndIsNotScreened()
    {
        var pending = Pending();

        var screening = ScreeningReader.Of(Record(), [pending], []);

        screening.State.ShouldBe(ScreeningState.Waiting);
        screening.Screened.ShouldBeFalse();
        screening.Parties[0].Pending.ShouldBeSameAs(pending);
    }

    [Test]
    public void ACoveringScreening_IsAnswered_AndScreened()
    {
        var own = OwnSearch();

        var screening = ScreeningReader.Of(Record(), [own, Pending()], []);

        screening.State.ShouldBe(ScreeningState.Answered);
        screening.Screened.ShouldBeTrue();
        screening.Covered.ShouldBeTrue();
        screening.Parties[0].Covering.ShouldBeSameAs(own);
        screening.HitsToDecide.ShouldBe(0);
    }

    [Test]
    public void AScreeningOfAnotherName_DoesNotCover()
    {
        var screening = ScreeningReader.Of(Record(Sam("Lee")), [OwnSearch()], []);

        screening.State.ShouldBe(ScreeningState.NotAsked);
        screening.Screened.ShouldBeFalse();
    }

    [Test]
    public void ACoveringScreeningWithAnOpenHit_IsAnswered_ButNotScreened()
    {
        var own = OwnSearch();

        var screening = ScreeningReader.Of(Record(), [own], [Hit(own)]);

        screening.State.ShouldBe(ScreeningState.Answered);
        screening.Covered.ShouldBeTrue();
        screening.Screened.ShouldBeFalse();
        screening.HitsToDecide.ShouldBe(1);
        screening.HasHitToDecide.ShouldBeTrue();
        screening.Parties[0].Screened.ShouldBeFalse();
    }

    [Test]
    public void AnOpenHitOfAnEarlierName_StillWaitsForADecision()
    {
        var old = OwnSearch(Sam("Lee"));
        var current = OwnSearch();

        var screening = ScreeningReader.Of(Record(), [old, current], [Hit(old)]);

        screening.Covered.ShouldBeTrue();
        screening.Screened.ShouldBeFalse();
    }

    [Test]
    public void AHitProposedAsNotAMatch_StillWaitsForADecision()
    {
        var own = OwnSearch();
        var hit = Hit(own);
        hit.Dismiss(Taylor, At, "Born 1961.");

        var screening = ScreeningReader.Of(Record(), [own], [hit]);

        screening.Screened.ShouldBeFalse();
        screening.HitsToDecide.ShouldBe(1);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ADecidedHit_LetsThePartyBeScreened(bool match)
    {
        var own = OwnSearch();
        var hit = Hit(own);
        if (match)
        {
            hit.Match(Taylor, At, "Our customer.");
        }
        else
        {
            hit.Dismiss(Taylor, At, "Born 1961.");
            hit.Confirm(new DueDiligenceActor(9, "Riley Admin"), At, null);
        }

        var screening = ScreeningReader.Of(Record(), [own], [hit]);

        screening.Screened.ShouldBeTrue();
        screening.HitsToDecide.ShouldBe(0);
    }

    [Test]
    public void TheMatches_ListTheirKinds_InTheirOrder()
    {
        var own = OwnSearch();
        var sanctions = Hit(own, ScreeningHitKind.Sanctions);
        var exposed = Hit(own);
        var notOne = Hit(own, ScreeningHitKind.Sanctions);
        sanctions.Match(Taylor, At, "Our customer.");
        exposed.Match(Taylor, At, "Our customer.");

        ScreeningReader.Of(Record(), [own], [sanctions, exposed, notOne]).Matches
            .ShouldBe([ScreeningHitKind.PoliticallyExposedPerson, ScreeningHitKind.Sanctions]);
    }

    [Test]
    public void NoMatch_ListsNoKind()
    {
        var own = OwnSearch();

        ScreeningReader.Of(Record(), [own], [Hit(own)]).Matches.ShouldBeEmpty();
    }
}
