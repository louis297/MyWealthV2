using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-enhanced R4 to R12, R16 to R19, R29: the level of a submission, what it asks for, and the
/// level of a decision.</summary>
public class DueDiligenceLevelTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);
    private static readonly DueDiligenceActor Adviser = new(5, "Alex Adviser");
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");
    private const string SourceOfWealth = "Founded and ran a freight business for twenty years and sold it in 2026.";
    private const string SourceOfFunds = "Proceeds of the sale of Tan Freight Pty Ltd in March 2026.";

    private static readonly EnhancedDueDiligence Enhanced = EnhancedDueDiligence.Create(
        [EnhancedCircumstance.AssessedRisk],
        "Non-resident, and a first deposit of about NZD 1.5 million.",
        [ExaminedSource.SourceOfWealth, ExaminedSource.SourceOfFunds]);

    private static PersonParticulars Morgan() =>
        PersonParticulars.Create("Morgan", null, "Tan", new DateOnly(1971, 8, 2), Address.Create(["1 Example Street", "Sydney"], "AU"), Today);

    private static DueDiligenceRelationship Relationship(string? sourceOfWealth = SourceOfWealth, string? sourceOfFunds = SourceOfFunds) =>
        DueDiligenceRelationship.Create("Investing the proceeds of a sale.", sourceOfFunds, null, null, sourceOfWealth);

    private static DueDiligenceRecord Prepared(EnhancedDueDiligence? enhanced, DueDiligenceRelationship? relationship = null)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, Morgan(), relationship ?? Relationship(), 5, At, enhanced);
        return record;
    }

    [Test]
    public void ARecordWithoutAnEnhancedPart_IsPreparedAtTheStandardLevel()
    {
        var record = Prepared(null);

        record.LevelOfCurrentSubmission.ShouldBe(DueDiligenceLevel.Standard);
        record.CurrentSubmission.Enhanced.ShouldBeNull();
        DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At).LevelOfCurrentSubmission.ShouldBe(DueDiligenceLevel.Standard);
    }

    [Test]
    public void ARecordWithAnEnhancedPart_IsPreparedAtTheEnhancedLevel_AndKeepsIt()
    {
        var record = Prepared(Enhanced);

        record.LevelOfCurrentSubmission.ShouldBe(DueDiligenceLevel.Enhanced);
        record.CurrentSubmission.Enhanced.ShouldBe(Enhanced);
        record.CurrentSubmission.SourceOfWealth.ShouldBe(SourceOfWealth);
        record.CurrentSubmission.Relationship.SourceOfWealth.ShouldBe(SourceOfWealth);
    }

    [Test]
    public void AWriteWithoutTheEnhancedPart_ReturnsToTheStandardLevel_AndKeepsTheSourceOfWealth()
    {
        var record = Prepared(Enhanced);

        record.Prepare(HolderKind.Individual, Morgan(), Relationship(), 5, At.AddHours(1));

        record.LevelOfCurrentSubmission.ShouldBe(DueDiligenceLevel.Standard);
        record.CurrentSubmission.Enhanced.ShouldBeNull();
        record.CurrentSubmission.SourceOfWealth.ShouldBe(SourceOfWealth);
    }

    [Test]
    public void TheSourceOfWealth_IsTrimmed_AndOneOf1001IsRefused()
    {
        DueDiligenceRelationship.Create(null, null, null, null, "  " + SourceOfWealth + " ").SourceOfWealth.ShouldBe(SourceOfWealth);
        DueDiligenceRelationship.Create(null, null, null, null, "   ").SourceOfWealth.ShouldBeNull();
        DueDiligenceRelationship.TextRefusalOf("SourceOfWealth", new string('s', 1001))!.Field.ShouldBe("SourceOfWealth");
        Should.Throw<DomainException>(() => DueDiligenceRelationship.Create(null, null, null, null, new string('s', 1001)));
    }

    [Test]
    public void ANewSubmission_CopiesTheEnhancedPart_AndTheSourceOfWealth_AndADiscardClearsThem()
    {
        var record = Prepared(Enhanced);
        record.Submit(Adviser, At, anythingUnverified: false, []);
        record.Approve(Taylor, At, DueDiligenceLevel.Enhanced, new RiskRating("High", RiskBand.High), "Reason.", null, Adviser);

        var next = record.StartSubmission(Adviser, At.AddDays(1));

        next.Enhanced.ShouldBe(Enhanced);
        next.SourceOfWealth.ShouldBe(SourceOfWealth);
        record.LevelOfCurrentSubmission.ShouldBe(DueDiligenceLevel.Enhanced);

        record.Discard(Adviser, At.AddDays(2));

        next.Enhanced.ShouldBeNull();
        next.SourceOfWealth.ShouldBeNull();
        record.ApprovedSubmission!.Enhanced.ShouldBe(Enhanced);
    }

    [Test]
    public void Missing_AtTheEnhancedLevel_ListsEachExaminedSourceThatIsNotStated_AfterTheFour()
    {
        Prepared(Enhanced).Missing().ShouldBeEmpty();
        Prepared(Enhanced, Relationship(sourceOfWealth: null)).Missing().ShouldBe([DueDiligenceItem.SourceOfWealth]);
        Prepared(Enhanced, Relationship(sourceOfWealth: null, sourceOfFunds: null)).Missing()
            .ShouldBe([DueDiligenceItem.SourceOfWealth, DueDiligenceItem.SourceOfFunds]);

        var fundsOnly = EnhancedDueDiligence.Create([EnhancedCircumstance.AssessedRisk], "Reason.", [ExaminedSource.SourceOfFunds]);
        Prepared(fundsOnly, Relationship(sourceOfWealth: null)).Missing().ShouldBeEmpty();

        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, PersonParticulars.Empty, DueDiligenceRelationship.Empty, 5, At, Enhanced);
        record.Missing().ShouldBe(
        [
            DueDiligenceItem.FamilyName, DueDiligenceItem.DateOfBirth, DueDiligenceItem.Address, DueDiligenceItem.Purpose,
            DueDiligenceItem.SourceOfWealth, DueDiligenceItem.SourceOfFunds
        ]);
    }

    [Test]
    public void Missing_AtTheStandardLevel_NeverListsASource()
    {
        Prepared(null, Relationship(sourceOfWealth: null, sourceOfFunds: null)).Missing().ShouldBeEmpty();
    }

    [Test]
    public void AsksFor_IsTheNameAndTheDateOfBirth_AtTheStandardLevel()
    {
        var record = Prepared(null);

        record.AsksFor(record.CustomerParty).ShouldBe([VerifiedParticular.Name, VerifiedParticular.DateOfBirth]);
    }

    [Test]
    public void AsksFor_AddsTheAddressAndEachExaminedSource_AtTheEnhancedLevel()
    {
        var both = Prepared(Enhanced);
        both.AsksFor(both.CustomerParty).ShouldBe(
        [
            VerifiedParticular.Name, VerifiedParticular.DateOfBirth, VerifiedParticular.Address,
            VerifiedParticular.SourceOfWealth, VerifiedParticular.SourceOfFunds
        ]);

        var fundsOnly = Prepared(EnhancedDueDiligence.Create([EnhancedCircumstance.HighRiskCountry], "Reason.", [ExaminedSource.SourceOfFunds]));
        fundsOnly.AsksFor(fundsOnly.CustomerParty).ShouldBe(
            [VerifiedParticular.Name, VerifiedParticular.DateOfBirth, VerifiedParticular.Address, VerifiedParticular.SourceOfFunds]);
    }

    [Test]
    public void Unverified_ListsOnlyWhatTheLevelAsksFor()
    {
        var record = Prepared(Enhanced);
        var party = record.CustomerParty;
        var particulars = record.CurrentSubmission.ParticularsOf(party);
        var relationship = record.CurrentSubmission.Relationship;
        var identity = IdentityVerification.Record(
            7, 1, 11, particulars, [VerifiedParticular.Name, VerifiedParticular.DateOfBirth], VerificationMethod.Other, [],
            Today, null, null, "Seen.", 5, "Alex Adviser", At);
        var address = IdentityVerification.Record(
            7, 1, 11, particulars, [VerifiedParticular.Address], VerificationMethod.Other, [], Today, null, null, "Bill.", 5,
            "Alex Adviser", At);

        IdentityVerification.Unverified([identity], particulars, record.AsksFor(party), relationship)
            .ShouldBe([VerifiedParticular.Address, VerifiedParticular.SourceOfWealth, VerifiedParticular.SourceOfFunds]);
        IdentityVerification.Unverified([identity, address], particulars, Prepared(null).AsksFor(party), relationship).ShouldBeEmpty();
    }

    [Test]
    public void IsReady_AtTheEnhancedLevel_NeedsEachExaminedSourceStated()
    {
        Prepared(Enhanced).IsReady(anythingUnverified: false).ShouldBeTrue();
        Prepared(Enhanced, Relationship(sourceOfFunds: null)).IsReady(anythingUnverified: false).ShouldBeFalse();
        Should.Throw<DomainException>(() =>
            Prepared(Enhanced, Relationship(sourceOfFunds: null)).Submit(Adviser, At, anythingUnverified: false, []));
    }

    private static readonly RiskRating High = new("High", RiskBand.High);

    private static DueDiligenceRecord Submitted(EnhancedDueDiligence? enhanced)
    {
        var record = Prepared(enhanced);
        record.Submit(Adviser, At, anythingUnverified: false, []);
        return record;
    }

    [Test]
    public void Approve_AtTheOtherLevel_IsRefused_InBothDirections()
    {
        Should.Throw<DomainException>(() =>
                Submitted(null).Approve(Taylor, At, DueDiligenceLevel.Enhanced, High, "Reason.", null, Adviser))
            .Message.ShouldBe("Level must be Standard, the level the record was prepared at.");
        Should.Throw<DomainException>(() =>
                Submitted(Enhanced).Approve(Taylor, At, DueDiligenceLevel.Standard, High, "Reason.", null, Adviser))
            .Message.ShouldBe("Level must be Enhanced, the level the record was prepared at.");
    }

    [Test]
    public void Approve_AtTheLevelOfTheSubmission_KeepsTheLevel_AndTheIndicatorsItIsGiven()
    {
        var record = Submitted(Enhanced);

        record.Approve(Taylor, At, DueDiligenceLevel.Enhanced, High, "Reason.", null, Adviser,
            [DueDiligenceIndicator.AddressOverseas, DueDiligenceIndicator.TaxResidencyOverseas]);

        var approved = record.ApprovedSubmission!;
        approved.Level.ShouldBe(DueDiligenceLevel.Enhanced);
        approved.ShownIndicators.ShouldBe([DueDiligenceIndicator.AddressOverseas, DueDiligenceIndicator.TaxResidencyOverseas]);
        approved.ShownAddressOverseas.ShouldBe(true);
        approved.ShownHighRiskRating.ShouldBe(false);
    }

    [Test]
    public void Decline_KeepsTheIndicatorsItIsGiven_AndADecisionWithoutThemKeepsNone()
    {
        var declined = Submitted(null);
        declined.Decline(Taylor, At, "The source of funds is not shown.", Adviser, [DueDiligenceIndicator.HighRiskRating]);
        declined.CurrentSubmission.ShownIndicators.ShouldBe([DueDiligenceIndicator.HighRiskRating]);

        var empty = Submitted(null);
        empty.Approve(Taylor, At, DueDiligenceLevel.Standard, High, "Reason.", null, Adviser, []);
        empty.ApprovedSubmission!.ShownIndicators.ShouldBeEmpty();

        var none = Submitted(null);
        none.Approve(Taylor, At, DueDiligenceLevel.Standard, High, "Reason.", null, Adviser);
        none.ApprovedSubmission!.ShownIndicators.ShouldBeNull();
    }

    [Test]
    public void ASubmissionNotDecided_KeepsNoIndicator()
    {
        Prepared(Enhanced).CurrentSubmission.ShownIndicators.ShouldBeNull();
    }
}
