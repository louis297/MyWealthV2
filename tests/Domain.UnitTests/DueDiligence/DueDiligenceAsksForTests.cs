using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R30: what the level of the current submission asks to be verified on each party.</summary>
public class DueDiligenceAsksForTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly DateTimeOffset At = new(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);

    private static readonly DueDiligenceRelationship Relationship =
        DueDiligenceRelationship.Create("Savings.", "Salary.", null, null, "A business.");

    private static readonly VerifiedParticular Name = VerifiedParticular.Name;
    private static readonly VerifiedParticular DateOfBirth = VerifiedParticular.DateOfBirth;
    private static readonly VerifiedParticular Address = VerifiedParticular.Address;
    private static readonly VerifiedParticular Wealth = VerifiedParticular.SourceOfWealth;
    private static readonly VerifiedParticular Structure = VerifiedParticular.Structure;
    private static readonly VerifiedParticular Authority = VerifiedParticular.Authority;

    [Test]
    public void AtTheStandardLevel_EachRowOfTheTable()
    {
        var record = Company(enhanced: null);
        var (customer, lee, attorney, company, nominee) = Parties(record);

        record.AsksFor(customer).ShouldBe([Name, Structure]);
        record.AsksFor(lee).ShouldBe([Name, DateOfBirth, Authority]);
        record.AsksFor(attorney).ShouldBe([Name, Authority]);
        record.AsksFor(company).ShouldBeEmpty();
        record.AsksFor(nominee).ShouldBeEmpty();
    }

    [Test]
    public void AtTheEnhancedLevel_EachRowAlsoAsksForTheAddress_AndTheCustomerForEachExaminedSource()
    {
        var record = Company(EnhancedDueDiligence.Create(
            [EnhancedCircumstance.NomineeArrangement], "A nominee.", [ExaminedSource.SourceOfWealth]));
        var (customer, lee, attorney, company, nominee) = Parties(record);

        record.AsksFor(customer).ShouldBe([Name, Address, Wealth, Structure]);
        record.AsksFor(lee).ShouldBe([Name, DateOfBirth, Address, Authority]);
        record.AsksFor(attorney).ShouldBe([Name, Address, Authority]);
        record.AsksFor(company).ShouldBeEmpty();
        record.AsksFor(nominee).ShouldBeEmpty();
    }

    [Test]
    public void APersonWhoIsABeneficialOwnerButDoesNotAct_IsAskedForTheNameAndTheDateOfBirth()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Company, 5, At);
        record.Prepare(
            HolderKind.Company,
            [Customer(), Person("Drew", [], [BeneficialOwnershipBasis.Ownership], acts: false)],
            Relationship, 6, At);

        record.AsksFor(record.PartiesIn(record.CurrentSubmission)[1]).ShouldBe([Name, DateOfBirth]);
    }

    [Test]
    public void AFormerParty_IsAskedForNothing()
    {
        var record = Company(enhanced: null);
        var (_, lee, _, _, _) = Parties(record);
        record.Prepare(HolderKind.Company, [Customer()], Relationship, 6, At, withEvidence: [lee.PublicId]);

        record.FormerParties.ShouldContain(lee);
        record.AsksFor(lee).ShouldBeEmpty();
    }

    private static (DueDiligenceParty Customer, DueDiligenceParty Lee, DueDiligenceParty Attorney, DueDiligenceParty Company,
        DueDiligenceParty Nominee) Parties(DueDiligenceRecord record)
    {
        var parties = record.PartiesIn(record.CurrentSubmission);
        return (parties[0], parties[1], parties[2], parties[3], parties[4]);
    }

    private static DueDiligenceRecord Company(EnhancedDueDiligence? enhanced)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Company, 5, At);
        record.Prepare(
            HolderKind.Company,
            [
                Customer(),
                Person("Lee", [PartyPosition.Director], [BeneficialOwnershipBasis.Control], acts: true),
                new DueDiligencePartyEntry(
                    null, PartyRole.Related, null,
                    EntityParticulars.Create("Example Attorneys Limited", null, null, null, null, null, null, null, null, Today),
                    PartyStanding.Create(HolderKind.Company, PartyKind.Entity, [], null, true, "Resolution.", false, null)),
                new DueDiligencePartyEntry(
                    null, PartyRole.Related, null,
                    EntityParticulars.Create("Example Holdings Limited", null, null, null, null, null, null, null, null, Today),
                    PartyStanding.Create(HolderKind.Company, PartyKind.Entity, [PartyPosition.Shareholder], null, false, null, false, null)),
                Person("Morgan", [PartyPosition.NomineeShareholder], null, acts: false)
            ],
            Relationship,
            6,
            At,
            enhanced);
        return record;
    }

    private static DueDiligencePartyEntry Customer() =>
        new(
            null,
            PartyRole.Customer,
            null,
            EntityParticulars.Create("Example Joinery Limited", null, null, null, null, null, null, null, null, Today));

    private static DueDiligencePartyEntry Person(
        string firstName, PartyPosition[] positions, BeneficialOwnershipBasis[]? owner, bool acts) =>
        new(
            null,
            PartyRole.Related,
            PersonParticulars.Create(firstName, null, "Carter", null, null, Today),
            null,
            PartyStanding.Create(HolderKind.Company, PartyKind.Person, positions, owner, acts, acts ? "Director." : null, false, null));
}
