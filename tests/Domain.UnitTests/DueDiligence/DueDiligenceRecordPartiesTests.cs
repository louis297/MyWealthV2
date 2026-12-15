using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R4, R6, R8 to R12, R14: the kinds of holder, the Customer party of each, when the
/// kind may change, and the related parties of a submission.</summary>
public class DueDiligenceRecordPartiesTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly DateTimeOffset At = new(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);
    private static readonly DueDiligenceActor Adviser = new(5, "Alex Adviser");
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    [TestCase(HolderKind.Company)]
    [TestCase(HolderKind.Trust)]
    public void Open_ACompanyOrATrust_HasACustomerPartyOfTheKindEntity_WithNothingFilledIn(HolderKind kind)
    {
        var record = DueDiligenceRecord.Open(7, 42, kind, 5, At);

        record.HolderKind.ShouldBe(kind);
        var party = record.Parties.ShouldHaveSingleItem();
        party.Kind.ShouldBe(PartyKind.Entity);
        party.Role.ShouldBe(PartyRole.Customer);
        record.CurrentSubmission.EntityOf(party).ShouldBe(EntityParticulars.Empty);
        record.CurrentSubmission.Particulars.ShouldBeEmpty();
        record.CurrentSubmission.Parties.ShouldHaveSingleItem().Party.ShouldBeSameAs(party);
    }

    [Test]
    public void Open_AnIndividual_HasACustomerPartyOfTheKindPerson_InItsSubmission()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        record.CustomerParty.Kind.ShouldBe(PartyKind.Person);
        record.CurrentSubmission.Parties.ShouldHaveSingleItem().Party.ShouldBeSameAs(record.CustomerParty);
        record.CurrentSubmission.EntityParticulars.ShouldBeEmpty();
    }

    [Test]
    public void Open_RefusesAFourthKind()
    {
        Should.Throw<DomainException>(() => DueDiligenceRecord.Open(7, 42, (HolderKind)3, 5, At));
    }

    [Test]
    public void Prepare_ATrust_StoresTheEntityOfItsCustomerParty()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);
        var trust = Trust();

        record.Prepare(HolderKind.Trust, [Customer(entity: trust)], DueDiligenceRelationship.Empty, 6, At);

        record.CurrentSubmission.EntityOf(record.CustomerParty).ShouldBe(trust);
        record.CurrentSubmission.EntityParticulars.ShouldHaveSingleItem().LegalName.ShouldBe("Harper Family Trust");
    }

    [Test]
    public void Prepare_RefusesACustomerEntryOfTheWrongObjectForTheKind()
    {
        var individual = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        var company = DueDiligenceRecord.Open(7, 43, HolderKind.Company, 5, At);

        Should.Throw<DomainException>(() => individual.Prepare(
            HolderKind.Individual, [Customer(entity: Trust())], DueDiligenceRelationship.Empty, 6, At));
        Should.Throw<DomainException>(() => company.Prepare(
            HolderKind.Company, [Customer(person: PersonParticulars.Empty)], DueDiligenceRelationship.Empty, 6, At));
    }

    [Test]
    public void Prepare_RefusesNoCustomerEntry_AndTwo()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        Should.Throw<DomainException>(() => record.Prepare(HolderKind.Individual, [], DueDiligenceRelationship.Empty, 6, At));
        Should.Throw<DomainException>(() => record.Prepare(
            HolderKind.Individual,
            [Customer(person: PersonParticulars.Empty), Customer(person: PersonParticulars.Empty)],
            DueDiligenceRelationship.Empty,
            6,
            At));
    }

    [Test]
    public void Prepare_RefusesAnIdThatIsNotTheCustomerParty()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        Should.Throw<DomainException>(() => record.Prepare(
            HolderKind.Individual,
            [new DueDiligencePartyEntry(Guid.NewGuid(), PartyRole.Customer, PersonParticulars.Empty, null)],
            DueDiligenceRelationship.Empty,
            6,
            At));
    }

    [Test]
    public void BeneficiaryClasses_OnACompany_AreRefused()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Company, 5, At);
        var withClasses = EntityParticulars.Create(
            "Example Joinery Limited", null, null, null, null, null, null, "The staff.", null, Today);

        Should.Throw<DomainException>(() => record.Prepare(
                HolderKind.Company, [Customer(entity: withClasses)], DueDiligenceRelationship.Empty, 6, At))
            .Message.ShouldBe(EntityParticulars.BeneficiaryClassesMessage);
    }

    [Test]
    public void TheKind_ChangesBeforeADecision_AndTheCustomerPartyKeepsItsId_AndTakesTheNewKind()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, Jordan(), DueDiligenceRelationship.Empty, 6, At);
        var party = record.CustomerParty;
        var publicId = party.PublicId;

        record.Prepare(HolderKind.Trust, [Customer(entity: Trust())], DueDiligenceRelationship.Empty, 6, At, withEvidence: []);

        record.HolderKind.ShouldBe(HolderKind.Trust);
        record.CustomerParty.ShouldBeSameAs(party);
        party.PublicId.ShouldBe(publicId);
        party.Kind.ShouldBe(PartyKind.Entity);
        record.CurrentSubmission.Particulars.ShouldBeEmpty();
        record.CurrentSubmission.EntityOf(party).ShouldBe(Trust());

        record.Prepare(HolderKind.Individual, Jordan(), DueDiligenceRelationship.Empty, 6, At);

        party.Kind.ShouldBe(PartyKind.Person);
        record.CurrentSubmission.EntityParticulars.ShouldBeEmpty();
        record.CurrentSubmission.ParticularsOf(party).ShouldBe(Jordan());
    }

    [Test]
    public void TheKind_DoesNotChange_WhileTheCustomerPartyHasEvidence()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        Should.Throw<DomainException>(() => record.Prepare(
                HolderKind.Company, [Customer(entity: EntityParticulars.Empty)], DueDiligenceRelationship.Empty, 6, At,
                withEvidence: [record.CustomerParty.PublicId]))
            .Message.ShouldBe(DueDiligenceRecord.KindFixedMessage);
        record.KindChangeRefusal(HolderKind.Company, customerHasEvidence: true).ShouldBe(DueDiligenceRecord.KindFixedMessage);
        record.KindChangeRefusal(HolderKind.Individual, customerHasEvidence: true).ShouldBeNull();
        record.KindChangeRefusal(HolderKind.Company, customerHasEvidence: false).ShouldBeNull();
    }

    [Test]
    public void TheKind_DoesNotChange_OnceTheRecordHasADecision()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, Jordan(), Relationship(), 6, At);
        record.Submit(Adviser, At, anythingUnverified: false, []);
        record.Approve(Taylor, At, DueDiligenceLevel.Standard, new RiskRating("Low", RiskBand.Low), "Reason.", null, Adviser);
        record.StartSubmission(Adviser, At);

        record.KindChangeRefusal(HolderKind.Trust, customerHasEvidence: false).ShouldBe(DueDiligenceRecord.KindFixedMessage);
        Should.Throw<DomainException>(() => record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust())], Relationship(), 6, At));
        record.Prepare(HolderKind.Individual, Jordan(), Relationship(), 6, At);
        record.HolderKind.ShouldBe(HolderKind.Individual);
    }

    [Test]
    public void Prepare_AddsARelatedPersonAndARelatedEntity_InTheOrderOfTheBody()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);

        record.Prepare(
            HolderKind.Trust,
            [Customer(entity: Trust()), Robin(), TrusteeCompany()],
            DueDiligenceRelationship.Empty,
            6,
            At);

        record.Parties.Count.ShouldBe(3);
        var parties = record.PartiesIn(record.CurrentSubmission);
        parties.Select(party => (party.Kind, party.Role)).ShouldBe(
            [(PartyKind.Entity, PartyRole.Customer), (PartyKind.Person, PartyRole.Related), (PartyKind.Entity, PartyRole.Related)]);
        var robin = parties[1];
        record.CurrentSubmission.ParticularsOf(robin).FamilyName.ShouldBe("Harper");
        record.CurrentSubmission.StandingOf(robin)!.Positions.ShouldBe([PartyPosition.Trustee, PartyPosition.Settlor]);
        record.CurrentSubmission.StandingOf(robin)!.HoldsLogin.ShouldBeTrue();
        record.CurrentSubmission.EntityOf(parties[2])!.LegalName.ShouldBe("Example Trustees (2015) Limited");
        record.FormerParties.ShouldBeEmpty();
    }

    [Test]
    public void Prepare_KeepsARelatedPartyByItsId_AndChangesWhatItIs()
    {
        var record = Harper();
        var robin = record.PartiesIn(record.CurrentSubmission)[1];

        record.Prepare(
            HolderKind.Trust,
            [Customer(entity: Trust()), Robin(robin.PublicId, positions: [PartyPosition.Trustee])],
            DueDiligenceRelationship.Empty,
            6,
            At);

        record.PartiesIn(record.CurrentSubmission)[1].ShouldBeSameAs(robin);
        record.CurrentSubmission.StandingOf(robin)!.Positions.ShouldBe([PartyPosition.Trustee]);
    }

    [Test]
    public void APartyLeftOut_WithoutEvidence_IsDeleted()
    {
        var record = Harper();
        var company = record.PartiesIn(record.CurrentSubmission)[2];

        record.Prepare(HolderKind.Trust, [Customer(entity: Trust()), Robin()], DueDiligenceRelationship.Empty, 6, At, withEvidence: []);

        record.Parties.ShouldNotContain(company);
        record.CurrentSubmission.Parties.Select(row => row.Party).ShouldNotContain(company);
        record.CurrentSubmission.EntityParticulars.Select(row => row.Party).ShouldNotContain(company);
        record.FormerParties.ShouldBeEmpty();
    }

    [Test]
    public void APartyLeftOut_WithEvidence_IsAFormerParty_AndMayBeNamedAgain()
    {
        var record = Harper();
        var company = record.PartiesIn(record.CurrentSubmission)[2];
        var robinId = record.PartiesIn(record.CurrentSubmission)[1].PublicId;

        record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust()), Robin(robinId)], DueDiligenceRelationship.Empty, 6, At,
            withEvidence: [company.PublicId]);

        record.Parties.ShouldContain(company);
        record.FormerParties.ShouldBe([company]);
        record.PartiesIn(record.CurrentSubmission).ShouldNotContain(company);
        record.CurrentSubmission.StandingOf(company).ShouldBeNull();

        record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust()), Robin(robinId), TrusteeCompany(company.PublicId)],
            DueDiligenceRelationship.Empty, 6, At, withEvidence: [company.PublicId]);

        record.PartiesIn(record.CurrentSubmission).ShouldContain(company);
        record.FormerParties.ShouldBeEmpty();
        record.CurrentSubmission.EntityOf(company)!.LegalName.ShouldBe("Example Trustees (2015) Limited");
    }

    [Test]
    public void Prepare_RefusesAnIdOfTheCustomerParty_OfAnotherKind_OrTwice_OnARelatedEntry()
    {
        var record = Harper();
        var robin = record.PartiesIn(record.CurrentSubmission)[1];

        foreach (var parties in new DueDiligencePartyEntry[][]
                 {
                     [Customer(entity: Trust()), Robin(record.CustomerParty.PublicId)],
                     [Customer(entity: Trust()), TrusteeCompany(robin.PublicId)],
                     [Customer(entity: Trust()), Robin(robin.PublicId), Robin(robin.PublicId)],
                     [Customer(entity: Trust()), Robin(Guid.NewGuid())]
                 })
        {
            Should.Throw<DomainException>(() => record.Prepare(HolderKind.Trust, parties, DueDiligenceRelationship.Empty, 6, At))
                .Message.ShouldBe(DueDiligenceRecord.PartiesMessage);
        }
    }

    [Test]
    public void Prepare_Takes30Parties_AndRefusesTheThirtyFirst()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);
        var parties = new List<DueDiligencePartyEntry> { Customer(entity: Trust()) };
        parties.AddRange(Enumerable.Range(0, 29).Select(_ => Robin(holdsLogin: false)));

        record.Prepare(HolderKind.Trust, parties, DueDiligenceRelationship.Empty, 6, At);
        record.PartiesIn(record.CurrentSubmission).Count.ShouldBe(30);

        parties.Add(Robin(holdsLogin: false));
        Should.Throw<DomainException>(() => record.Prepare(HolderKind.Trust, parties, DueDiligenceRelationship.Empty, 6, At))
            .Message.ShouldBe(DueDiligenceRecord.PartiesLimitMessage);
    }

    [Test]
    public void Prepare_RefusesTwoLoginHolders_AndPositionsOfAnotherKind()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);

        Should.Throw<DomainException>(() => record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust()), Robin(), Robin()], DueDiligenceRelationship.Empty, 6, At));
        Should.Throw<DomainException>(() => record.Prepare(
            HolderKind.Company, [Customer(entity: EntityParticulars.Empty), Robin(holdsLogin: false)],
            DueDiligenceRelationship.Empty, 6, At));
    }

    [Test]
    public void AnIndividual_MayHaveARelatedPartyThatActsOnBehalf()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        var attorney = new DueDiligencePartyEntry(
            null, PartyRole.Related, PersonParticulars.Create("Sam", null, "Lee", null, null, Today), null,
            PartyStanding.Create(HolderKind.Individual, PartyKind.Person, [], null, true, "Enduring power of attorney.", false, null));

        record.Prepare(HolderKind.Individual, [Customer(person: Jordan()), attorney], DueDiligenceRelationship.Empty, 6, At);

        record.PartiesIn(record.CurrentSubmission).Count.ShouldBe(2);
        record.HolderKind.ShouldBe(HolderKind.Individual);
    }

    private static DueDiligenceRecord Harper()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);
        record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust()), Robin(), TrusteeCompany()], DueDiligenceRelationship.Empty, 6, At);
        return record;
    }

    private static DueDiligencePartyEntry Robin(Guid? id = null, PartyPosition[]? positions = null, bool holdsLogin = true) =>
        new(
            id,
            PartyRole.Related,
            PersonParticulars.Create("Robin", null, "Harper", new DateOnly(1971, 9, 4), null, Today),
            null,
            PartyStanding.Create(
                HolderKind.Trust,
                PartyKind.Person,
                positions ?? [PartyPosition.Trustee, PartyPosition.Settlor],
                [BeneficialOwnershipBasis.Control],
                actsOnBehalf: true,
                "Trustee under the deed.",
                holdsLogin,
                null));

    private static DueDiligencePartyEntry TrusteeCompany(Guid? id = null) =>
        new(
            id,
            PartyRole.Related,
            null,
            EntityParticulars.Create("Example Trustees (2015) Limited", null, null, null, null, null, null, null, null, Today),
            PartyStanding.Create(HolderKind.Trust, PartyKind.Entity, [PartyPosition.Trustee], null, false, null, false, "Independent."));

    private static DueDiligencePartyEntry Customer(PersonParticulars? person = null, EntityParticulars? entity = null) =>
        new(null, PartyRole.Customer, person, entity);

    private static EntityParticulars Trust() => EntityParticulars.Create(
        "Harper Family Trust", "Discretionary family trust", "NZ", null, new DateOnly(2015, 6, 2),
        Address.Create(["18 Example Road", "Karori", "Wellington 6012"], "NZ"),
        "Three trustees, who decide together.", "The children and grandchildren.", null, Today);

    private static PersonParticulars Jordan() => PersonParticulars.Create(
        "Jordan", "Mere", "Lee", new DateOnly(1984, 3, 17),
        Address.Create(["12 Example Street", "Kelburn", "Wellington 6012"], "NZ"), Today);

    private static DueDiligenceRelationship Relationship() =>
        DueDiligenceRelationship.Create("Savings.", null, null, null);
}
