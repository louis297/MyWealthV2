using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R21, R23, R24: who is under due diligence, and what the record and each related party
/// still lack.</summary>
public class DueDiligenceMissingTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly DateTimeOffset At = new(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);
    private static readonly DueDiligenceRelationship Relationship = DueDiligenceRelationship.Create("Savings.", null, null, null);

    [Test]
    public void AnIndividualWithNoRelatedParty_LacksWhatItLackedBefore()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        record.Missing().ShouldBe(
            [DueDiligenceItem.FamilyName, DueDiligenceItem.DateOfBirth, DueDiligenceItem.Address, DueDiligenceItem.Purpose]);
    }

    [Test]
    public void AnEmptyTrust_LacksEachOfItsNames_InTheOrderOfR23()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);

        WithoutCircumstance(record).ShouldBe(
        [
            DueDiligenceItem.LegalName, DueDiligenceItem.LegalForm, DueDiligenceItem.Country, DueDiligenceItem.Address,
            DueDiligenceItem.Structure, DueDiligenceItem.Purpose, DueDiligenceItem.Trustee, DueDiligenceItem.BeneficialOwner,
            DueDiligenceItem.Beneficiaries, DueDiligenceItem.LoginHolder
        ]);
    }

    [Test]
    public void AnEmptyCompany_LacksItsNumber_ButNoTrusteeAndNoBeneficiaries()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Company, 5, At);

        WithoutCircumstance(record).ShouldBe(
        [
            DueDiligenceItem.LegalName, DueDiligenceItem.LegalForm, DueDiligenceItem.Country,
            DueDiligenceItem.RegistrationNumber, DueDiligenceItem.Address, DueDiligenceItem.Structure,
            DueDiligenceItem.Purpose, DueDiligenceItem.BeneficialOwner, DueDiligenceItem.LoginHolder
        ]);
    }

    [Test]
    public void AWholeTrust_LacksNothing_AndDescribedBeneficiaries_StandInForNamedOnes()
    {
        var record = Trust(Trust(classes: true), Robin());

        WithoutCircumstance(record).ShouldBeEmpty();

        record = Trust(Trust(classes: false), Robin(), Beneficiary("Kai", dateOfBirth: true));
        WithoutCircumstance(record).ShouldBeEmpty();

        record = Trust(Trust(classes: false), Robin());
        WithoutCircumstance(record).ShouldBe([DueDiligenceItem.Beneficiaries]);
    }

    [Test]
    public void ATrustWhoseTrusteeIsNotNamed_LacksTrustee()
    {
        var record = Trust(Trust(classes: true), Robin(positions: [PartyPosition.Settlor]));

        WithoutCircumstance(record).ShouldBe([DueDiligenceItem.Trustee]);
    }

    [Test]
    public void ATrustWithNoLoginHolder_LacksLoginHolder_AndAnIndividualNeverDoes()
    {
        WithoutCircumstance(Trust(Trust(classes: true), Robin(holdsLogin: false))).ShouldBe([DueDiligenceItem.LoginHolder]);

        var individual = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        individual.Prepare(HolderKind.Individual, [Customer(person: Jordan())], Relationship, 6, At);
        individual.Missing().ShouldBeEmpty();
    }

    [Test]
    public void ARecordWithARelatedPartyThatLacksSomething_LacksRelatedParty_Last()
    {
        var record = Trust(Trust(classes: true), Robin(), Jamie());

        WithoutCircumstance(record).ShouldBe([DueDiligenceItem.RelatedParty]);
    }

    [Test]
    public void APartyUnderDueDiligence_IsAskedForADateOfBirthAndAnAddress()
    {
        var record = Trust(Trust(classes: true), Robin(), Jamie());
        var jamie = record.PartiesIn(record.CurrentSubmission)[2];

        record.UnderDueDiligence(jamie).ShouldBeTrue();
        record.MissingOf(jamie).ShouldBe([DueDiligenceItem.DateOfBirth, DueDiligenceItem.Address]);
    }

    [Test]
    public void APartyThatIsNotUnderDueDiligence_IsAskedForANameOnly()
    {
        var record = Trust(Trust(classes: true), Robin(), Settlor(familyName: null), TrusteeCompany(legalName: null));
        var parties = record.PartiesIn(record.CurrentSubmission);

        record.UnderDueDiligence(parties[2]).ShouldBeFalse();
        record.MissingOf(parties[2]).ShouldBe([DueDiligenceItem.FamilyName]);
        record.UnderDueDiligence(parties[3]).ShouldBeFalse();
        record.MissingOf(parties[3]).ShouldBe([DueDiligenceItem.LegalName]);
    }

    [Test]
    public void ANamedBeneficiary_IsAskedForADateOfBirth_AndNoAddress()
    {
        var record = Trust(Trust(classes: false), Robin(), Beneficiary("Kai", dateOfBirth: false));
        var kai = record.PartiesIn(record.CurrentSubmission)[2];

        record.MissingOf(kai).ShouldBe([DueDiligenceItem.DateOfBirth]);
    }

    [Test]
    public void APartyThatActsWithoutAnAuthority_LacksAuthority()
    {
        var record = Trust(Trust(classes: true), Robin(authority: null));
        var robin = record.PartiesIn(record.CurrentSubmission)[1];

        record.MissingOf(robin).ShouldBe([DueDiligenceItem.Authority]);
        WithoutCircumstance(record).ShouldBe([DueDiligenceItem.RelatedParty]);
    }

    [Test]
    public void TheCustomerParty_IsAlwaysUnderDueDiligence()
    {
        var record = Trust(Trust(classes: true), Robin());

        record.UnderDueDiligence(record.CustomerParty).ShouldBeTrue();
    }

    /// <summary>What the record lacks, but the circumstance a trust needs, which is R26's.</summary>
    private static IReadOnlyList<DueDiligenceItem> WithoutCircumstance(DueDiligenceRecord record) =>
        record.Missing().Where(item => item != DueDiligenceItem.Circumstance).ToList();

    private static DueDiligenceRecord Trust(EntityParticulars trust, params DueDiligencePartyEntry[] related)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);
        record.Prepare(HolderKind.Trust, [Customer(entity: trust), .. related], Relationship, 6, At);
        return record;
    }

    private static DueDiligencePartyEntry Customer(PersonParticulars? person = null, EntityParticulars? entity = null) =>
        new(null, PartyRole.Customer, person, entity);

    private static EntityParticulars Trust(bool classes) => EntityParticulars.Create(
        "Harper Family Trust", "Discretionary family trust", "NZ", null, new DateOnly(2015, 6, 2),
        Address.Create(["18 Example Road"], "NZ"), "Three trustees.", classes ? "The children." : null, null, Today);

    private static DueDiligencePartyEntry Robin(
        PartyPosition[]? positions = null, bool holdsLogin = true, string? authority = "Trustee under the deed.") =>
        Related(
            PersonParticulars.Create("Robin", null, "Harper", new DateOnly(1971, 9, 4), Address.Create(["18 Example Road"], "NZ"), Today),
            positions ?? [PartyPosition.Trustee, PartyPosition.Settlor],
            [BeneficialOwnershipBasis.Control],
            true,
            authority,
            holdsLogin);

    private static DueDiligencePartyEntry Jamie() =>
        Related(
            PersonParticulars.Create("Jamie", null, "Harper", null, null, Today),
            [PartyPosition.Trustee, PartyPosition.Settlor],
            [BeneficialOwnershipBasis.Control],
            false,
            null,
            false);

    private static DueDiligencePartyEntry Settlor(string? familyName) =>
        Related(PersonParticulars.Create("Pat", null, familyName, null, null, Today), [PartyPosition.Settlor], null, false, null, false);

    private static DueDiligencePartyEntry Beneficiary(string firstName, bool dateOfBirth) =>
        Related(
            PersonParticulars.Create(firstName, null, "Harper", dateOfBirth ? new DateOnly(2001, 4, 2) : null, null, Today),
            [PartyPosition.Beneficiary],
            null,
            false,
            null,
            false);

    private static DueDiligencePartyEntry TrusteeCompany(string? legalName) =>
        new(
            null,
            PartyRole.Related,
            null,
            EntityParticulars.Create(legalName, null, null, null, null, null, null, null, null, Today),
            PartyStanding.Create(HolderKind.Trust, PartyKind.Entity, [PartyPosition.Trustee], null, false, null, false, null));

    private static DueDiligencePartyEntry Related(
        PersonParticulars person,
        PartyPosition[] positions,
        BeneficialOwnershipBasis[]? owner,
        bool acts,
        string? authority,
        bool holdsLogin) =>
        new(
            null,
            PartyRole.Related,
            person,
            null,
            PartyStanding.Create(HolderKind.Trust, PartyKind.Person, positions, owner, acts, authority, holdsLogin, null));

    private static PersonParticulars Jordan() => PersonParticulars.Create(
        "Jordan", null, "Lee", new DateOnly(1984, 3, 17), Address.Create(["12 Example Street"], "NZ"), Today);
}
