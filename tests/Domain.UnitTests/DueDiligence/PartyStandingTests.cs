using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R16 to R21: what a related party is to the Customer.</summary>
public class PartyStandingTests
{
    [Test]
    public void PartyPositions_OfEachKind_AreItsFour_AndNoneForAnIndividual()
    {
        PartyPositions.Of(HolderKind.Trust).ShouldBe(
            [PartyPosition.Trustee, PartyPosition.Settlor, PartyPosition.Protector, PartyPosition.Beneficiary]);
        PartyPositions.Of(HolderKind.Company).ShouldBe(
        [
            PartyPosition.Director, PartyPosition.Shareholder, PartyPosition.NomineeDirector,
            PartyPosition.NomineeShareholder
        ]);
        PartyPositions.Of(HolderKind.Individual).ShouldBeEmpty();
    }

    [Test]
    public void Create_KeepsThePositionsAndTheBasesInTheirOrder_AndTrimsTheTexts()
    {
        var standing = PartyStanding.Create(
            HolderKind.Trust,
            PartyKind.Person,
            [PartyPosition.Settlor, PartyPosition.Trustee],
            [BeneficialOwnershipBasis.Control, BeneficialOwnershipBasis.Ownership],
            actsOnBehalf: true,
            " Trustee under the deed. ",
            holdsLogin: true,
            " Gives instructions. ");

        standing.Positions.ShouldBe([PartyPosition.Trustee, PartyPosition.Settlor]);
        standing.BeneficialOwner.ShouldBe([BeneficialOwnershipBasis.Ownership, BeneficialOwnershipBasis.Control]);
        standing.ActsOnBehalf.ShouldBeTrue();
        standing.Authority.ShouldBe("Trustee under the deed.");
        standing.HoldsLogin.ShouldBeTrue();
        standing.Note.ShouldBe("Gives instructions.");
    }

    [Test]
    public void APositionOfAnotherKind_AnUnknownOne_ARepeat_OrAFifth_AreRefused_AtPositions()
    {
        foreach (var positions in new PartyPosition[][]
                 {
                     [PartyPosition.Director],
                     [(PartyPosition)8],
                     [PartyPosition.Trustee, PartyPosition.Trustee],
                     [PartyPosition.Trustee, PartyPosition.Settlor, PartyPosition.Protector, PartyPosition.Beneficiary, PartyPosition.Trustee]
                 })
        {
            Refusals(HolderKind.Trust, PartyKind.Person, positions: positions).ShouldBe(
                [new DueDiligenceRefusal("Positions", PartyStanding.PositionsMessage)]);
        }

        Refusals(HolderKind.Individual, PartyKind.Person, positions: [PartyPosition.Trustee], actsOnBehalf: true)
            .ShouldBe([new DueDiligenceRefusal("Positions", PartyStanding.PositionsMessage)]);
    }

    [Test]
    public void ABeneficialOwner_WithOneBasisOrTwo_IsTaken()
    {
        Refusals(HolderKind.Company, PartyKind.Person, beneficialOwner: [BeneficialOwnershipBasis.Ownership]).ShouldBeEmpty();
        Refusals(HolderKind.Company, PartyKind.Person, beneficialOwner: [BeneficialOwnershipBasis.Control, BeneficialOwnershipBasis.Ownership])
            .ShouldBeEmpty();
    }

    [Test]
    public void ABeneficialOwnershipWithNoBasis_ARepeat_OrAnUnknownOne_IsRefused_AtBeneficialOwner()
    {
        foreach (var bases in new BeneficialOwnershipBasis[][]
                 {
                     [],
                     [BeneficialOwnershipBasis.Control, BeneficialOwnershipBasis.Control],
                     [(BeneficialOwnershipBasis)2]
                 })
        {
            Refusals(HolderKind.Company, PartyKind.Person, beneficialOwner: bases).ShouldBe(
                [new DueDiligenceRefusal("BeneficialOwner", PartyStanding.BeneficialOwnerMessage)]);
        }
    }

    [Test]
    public void AnEntity_IsNoBeneficialOwner()
    {
        Refusals(HolderKind.Company, PartyKind.Entity, positions: [PartyPosition.Shareholder], beneficialOwner: [BeneficialOwnershipBasis.Ownership])
            .ShouldBe([new DueDiligenceRefusal("BeneficialOwner", PartyStanding.BeneficialOwnerPersonMessage)]);
    }

    [Test]
    public void AnAuthority_IsTakenOnlyForAPartyThatActs_AndUpTo500Characters()
    {
        Refusals(HolderKind.Company, PartyKind.Person, positions: [PartyPosition.Director], authority: "Resolution.")
            .ShouldBe([new DueDiligenceRefusal("Authority", PartyStanding.AuthorityWithoutActingMessage)]);
        Refusals(HolderKind.Company, PartyKind.Person, actsOnBehalf: true, authority: new string('a', 500)).ShouldBeEmpty();
        Refusals(HolderKind.Company, PartyKind.Person, actsOnBehalf: true, authority: new string('a', 501))
            .ShouldBe([new DueDiligenceRefusal("Authority", PartyStanding.AuthorityMessage)]);
        Refusals(HolderKind.Company, PartyKind.Entity, actsOnBehalf: true, authority: "Resolution.").ShouldBeEmpty();
    }

    [Test]
    public void TheLogin_IsHeldOnlyByAPersonWhoActs()
    {
        Refusals(HolderKind.Trust, PartyKind.Person, actsOnBehalf: true, holdsLogin: true).ShouldBeEmpty();
        Refusals(HolderKind.Trust, PartyKind.Person, positions: [PartyPosition.Trustee], holdsLogin: true)
            .ShouldBe([new DueDiligenceRefusal("HoldsLogin", PartyStanding.HoldsLoginMessage)]);
        Refusals(HolderKind.Trust, PartyKind.Entity, actsOnBehalf: true, holdsLogin: true)
            .ShouldBe([new DueDiligenceRefusal("HoldsLogin", PartyStanding.HoldsLoginMessage)]);
    }

    [Test]
    public void ANote_IsUpTo1000Characters()
    {
        Refusals(HolderKind.Trust, PartyKind.Person, positions: [PartyPosition.Settlor], note: new string('n', 1000)).ShouldBeEmpty();
        Refusals(HolderKind.Trust, PartyKind.Person, positions: [PartyPosition.Settlor], note: new string('n', 1001))
            .ShouldBe([new DueDiligenceRefusal("Note", PartyStanding.NoteMessage)]);
    }

    [Test]
    public void APartyThatIsNothingToTheCustomer_IsRefused_AtParties()
    {
        Refusals(HolderKind.Trust, PartyKind.Person, note: "A friend.")
            .ShouldBe([new DueDiligenceRefusal("Parties", PartyStanding.NothingMessage)]);
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    [TestCase(true, true, true)]
    public void UnderDueDiligence_IsABeneficialOwner_OrAPartyThatActs(bool owner, bool acts, bool under)
    {
        var standing = PartyStanding.Create(
            HolderKind.Trust,
            PartyKind.Person,
            [PartyPosition.Settlor],
            owner ? [BeneficialOwnershipBasis.Control] : null,
            acts,
            null,
            false,
            null);

        standing.UnderDueDiligence.ShouldBe(under);
    }

    [Test]
    public void Create_ThrowsTheFirstRefusal()
    {
        Should.Throw<DomainException>(() => PartyStanding.Create(
                HolderKind.Trust, PartyKind.Person, [], null, false, null, false, null))
            .Message.ShouldBe(PartyStanding.NothingMessage);
    }

    private static IReadOnlyList<DueDiligenceRefusal> Refusals(
        HolderKind holderKind,
        PartyKind kind,
        PartyPosition[]? positions = null,
        BeneficialOwnershipBasis[]? beneficialOwner = null,
        bool actsOnBehalf = false,
        string? authority = null,
        bool holdsLogin = false,
        string? note = null) =>
        PartyStanding.RefusalsOf(holderKind, kind, positions ?? [], beneficialOwner, actsOnBehalf, authority, holdsLogin, note);
}
