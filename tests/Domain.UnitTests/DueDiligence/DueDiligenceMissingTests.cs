using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R21, R23 to R27: who is under due diligence, what the record and each related party
/// still lack, and what the kind of holder and a nominee require of the enhanced part.</summary>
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

    [Test]
    public void ATrust_LacksCircumstance_UntilItsEnhancedPartNamesPersonalAssetVehicle()
    {
        var record = Trust(Trust(classes: true), Robin());
        record.Missing().ShouldBe([DueDiligenceItem.Circumstance]);

        record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust(classes: true)), Robin(record.PartiesIn(record.CurrentSubmission)[1].PublicId)],
            Relationship, 6, At, Enhanced(EnhancedCircumstance.AssessedRisk));
        record.Missing().ShouldBe([DueDiligenceItem.SourceOfWealth, DueDiligenceItem.Circumstance]);

        record.Prepare(
            HolderKind.Trust, [Customer(entity: Trust(classes: true)), Robin(record.PartiesIn(record.CurrentSubmission)[1].PublicId)],
            WithWealth, 6, At, Enhanced(EnhancedCircumstance.PersonalAssetVehicle));
        record.Missing().ShouldBeEmpty();
    }

    [Test]
    public void ACompanyWithANominee_LacksCircumstance_UntilItsEnhancedPartNamesNomineeArrangement()
    {
        Company(Lee()).Missing().ShouldBeEmpty();
        Company(Lee(), Nominee()).Missing().ShouldBe([DueDiligenceItem.Circumstance]);
        Company(Lee(), Nominee(director: true)).Missing().ShouldBe([DueDiligenceItem.Circumstance]);
        Company(Enhanced(EnhancedCircumstance.PersonalAssetVehicle), Lee(), Nominee()).Missing()
            .ShouldBe([DueDiligenceItem.Circumstance]);
        Company(Enhanced(EnhancedCircumstance.NomineeArrangement), Lee(), Nominee()).Missing().ShouldBeEmpty();
    }

    [Test]
    public void Prepare_RefusesACircumstanceTheKindCannotHave_AndAStatementOfR27ThatDoesNotFit()
    {
        Should.Throw<DomainException>(() => Trust(
                Trust(classes: true), [Robin()], Enhanced(EnhancedCircumstance.NomineeArrangement)))
            .Message.ShouldBe(EnhancedDueDiligence.CircumstancesOfKindMessage);
        Should.Throw<DomainException>(() => Company(
                Enhanced(EnhancedCircumstance.PersonalAssetVehicle, riskMitigated: "Low."), Lee()))
            .Message.ShouldBe(EnhancedDueDiligence.RiskMitigatedMessage);
        Should.Throw<DomainException>(() => Trust(
                Trust(classes: true), [Robin()],
                Enhanced([EnhancedCircumstance.PersonalAssetVehicle, EnhancedCircumstance.HighRiskCountry], riskMitigated: "Low.")))
            .Message.ShouldBe(EnhancedDueDiligence.RiskMitigatedMessage);
    }

    [Test]
    public void WithRiskMitigated_TheEnhancedLevelAsksForNoAddressAndNoSource_ButTheSourceIsStillStated()
    {
        var plain = Trust(Trust(classes: true), [Robin()], Enhanced(EnhancedCircumstance.PersonalAssetVehicle));
        var mitigated = Trust(Trust(classes: true), [Robin()], Enhanced(EnhancedCircumstance.PersonalAssetVehicle, riskMitigated: "Low."));

        plain.AsksFor(plain.CustomerParty).ShouldBe(
            [VerifiedParticular.Name, VerifiedParticular.Address, VerifiedParticular.SourceOfWealth, VerifiedParticular.Structure]);
        mitigated.AsksFor(mitigated.CustomerParty).ShouldBe([VerifiedParticular.Name, VerifiedParticular.Structure]);
        mitigated.Missing().ShouldBe([DueDiligenceItem.SourceOfWealth]);
        mitigated.CurrentSubmission.Enhanced!.RiskMitigated.ShouldBe("Low.");
    }

    private static readonly DueDiligenceRelationship WithWealth =
        DueDiligenceRelationship.Create("Savings.", null, null, null, "Sale of a business.");

    private static EnhancedDueDiligence Enhanced(EnhancedCircumstance circumstance, string? riskMitigated = null) =>
        Enhanced([circumstance], riskMitigated);

    private static EnhancedDueDiligence Enhanced(EnhancedCircumstance[] circumstances, string? riskMitigated = null) =>
        EnhancedDueDiligence.Create(circumstances, "The customer is a trust.", [ExaminedSource.SourceOfWealth], riskMitigated);

    private static DueDiligenceRecord Trust(EntityParticulars trust, DueDiligencePartyEntry[] related, EnhancedDueDiligence enhanced)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Trust, 5, At);
        record.Prepare(HolderKind.Trust, [Customer(entity: trust), .. related], Relationship, 6, At, enhanced);
        return record;
    }

    private static DueDiligenceRecord Company(params DueDiligencePartyEntry[] related) => Company(null, related);

    private static DueDiligenceRecord Company(EnhancedDueDiligence? enhanced, params DueDiligencePartyEntry[] related)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Company, 5, At);
        var company = EntityParticulars.Create(
            "Example Joinery Limited", "Company", "NZ", "1234567", null, Address.Create(["4 Example Lane"], "NZ"),
            "One director.", null, null, Today);
        record.Prepare(HolderKind.Company, [Customer(entity: company), .. related], WithWealth, 6, At, enhanced);
        return record;
    }

    private static DueDiligencePartyEntry Lee() =>
        new(
            null,
            PartyRole.Related,
            PersonParticulars.Create("Lee", null, "Carter", new DateOnly(1980, 2, 3), Address.Create(["4 Example Lane"], "NZ"), Today),
            null,
            PartyStanding.Create(
                HolderKind.Company, PartyKind.Person, [PartyPosition.Director, PartyPosition.Shareholder],
                [BeneficialOwnershipBasis.Ownership, BeneficialOwnershipBasis.Control], true, "Director.", true, null));

    private static DueDiligencePartyEntry Nominee(bool director = false) =>
        new(
            null,
            PartyRole.Related,
            PersonParticulars.Create("Morgan", null, "Reid", null, null, Today),
            null,
            PartyStanding.Create(
                HolderKind.Company, PartyKind.Person,
                [director ? PartyPosition.NomineeDirector : PartyPosition.NomineeShareholder], null, false, null, false, null));

    [Test]
    public void AccountNames_AreTheFamilyNameOfAnIndividual_TheLegalNameOfACompany_AndOfATrustAlsoEachTrusteesFamilyName()
    {
        var individual = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        individual.Prepare(HolderKind.Individual, [Customer(person: Jordan())], Relationship, 6, At);
        var trust = Trust(Trust(classes: true), Robin(), Settlor("Smith"));
        var company = Company(Lee());

        individual.AccountNamesOf(individual.CurrentSubmission).ShouldBe(["Lee"]);
        company.AccountNamesOf(company.CurrentSubmission).ShouldBe(["Example Joinery Limited"]);
        trust.AccountNamesOf(trust.CurrentSubmission).ShouldBe(["Harper Family Trust", "Harper"]);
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
        Robin(null, positions, holdsLogin, authority);

    private static DueDiligencePartyEntry Robin(
        Guid? id, PartyPosition[]? positions = null, bool holdsLogin = true, string? authority = "Trustee under the deed.") =>
        Related(
            id,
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
        Related(null, person, positions, owner, acts, authority, holdsLogin);

    private static DueDiligencePartyEntry Related(
        Guid? id,
        PersonParticulars person,
        PartyPosition[] positions,
        BeneficialOwnershipBasis[]? owner,
        bool acts,
        string? authority,
        bool holdsLogin) =>
        new(
            id,
            PartyRole.Related,
            person,
            null,
            PartyStanding.Create(HolderKind.Trust, PartyKind.Person, positions, owner, acts, authority, holdsLogin, null));

    private static PersonParticulars Jordan() => PersonParticulars.Create(
        "Jordan", null, "Lee", new DateOnly(1984, 3, 17), Address.Create(["12 Example Street"], "NZ"), Today);
}
