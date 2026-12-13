using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-records R4 to R8, R18: the record, its submission, its Customer party and what is missing.</summary>
public class DueDiligenceRecordTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);
    private static readonly DateTimeOffset At = new(2026, 12, 14, 2, 10, 0, TimeSpan.Zero);

    [Test]
    public void Open_MakesSubmission1_AndOneCustomerPartyOfTheKindPerson_WithNothingFilledIn()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        record.TenantId.ShouldBe(7);
        record.CustomerId.ShouldBe(42);
        record.HolderKind.ShouldBe(HolderKind.Individual);
        record.Submissions.Count.ShouldBe(1);
        record.CurrentSubmission.Number.ShouldBe(1);
        record.CurrentSubmission.TenantId.ShouldBe(7);
        record.CurrentSubmission.UpdatedByUserId.ShouldBe(5);
        record.CurrentSubmission.UpdatedAt.ShouldBe(At);
        var party = record.Parties.ShouldHaveSingleItem();
        party.ShouldBeSameAs(record.CustomerParty);
        party.Role.ShouldBe(PartyRole.Customer);
        party.Kind.ShouldBe(PartyKind.Person);
        party.TenantId.ShouldBe(7);
        party.PublicId.ShouldNotBe(Guid.Empty);
        record.CurrentSubmission.ParticularsOf(party).ShouldBe(PersonParticulars.Empty);
        record.CurrentSubmission.Relationship.ShouldBe(DueDiligenceRelationship.Empty);
    }

    [Test]
    public void Open_TakesTheGivenPartyPublicId()
    {
        var id = Guid.NewGuid();

        DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At, id).CustomerParty.PublicId.ShouldBe(id);
    }

    [Test]
    public void Open_RefusesAKindOfHolderThatIsNotDefined()
    {
        Should.Throw<DomainException>(() => DueDiligenceRecord.Open(7, 42, (HolderKind)1, 5, At));
    }

    [Test]
    public void Prepare_ReplacesTheContent_AndKeepsTheSubmissionTheParty_AndItsPublicId()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        var party = record.CustomerParty;
        var publicId = party.PublicId;
        var later = At.AddDays(1);
        var person = Jordan();
        var relationship = DueDiligenceRelationship.Create(
            "Savings.", "Salary.", Money.Create(60000m, "NZD"), "Monthly.");

        record.Prepare(HolderKind.Individual, person, relationship, 6, later);

        record.Submissions.ShouldHaveSingleItem().Number.ShouldBe(1);
        record.Parties.ShouldHaveSingleItem().ShouldBeSameAs(party);
        party.PublicId.ShouldBe(publicId);
        record.CurrentSubmission.ParticularsOf(party).ShouldBe(person);
        record.CurrentSubmission.Particulars.ShouldHaveSingleItem();
        record.CurrentSubmission.Relationship.ShouldBe(relationship);
        record.CurrentSubmission.ExpectedDepositsAmount.ShouldBe(60000m);
        record.CurrentSubmission.ExpectedDepositsCurrency.ShouldBe("NZD");
        record.CurrentSubmission.UpdatedByUserId.ShouldBe(6);
        record.CurrentSubmission.UpdatedAt.ShouldBe(later);
    }

    [Test]
    public void Prepare_WithLess_ClearsWhatIsNotGiven()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, Jordan(), DueDiligenceRelationship.Create("Savings.", "Salary.", null, null), 5, At);

        record.Prepare(HolderKind.Individual, PersonParticulars.Empty, DueDiligenceRelationship.Empty, 5, At);

        record.CurrentSubmission.ParticularsOf(record.CustomerParty).ShouldBe(PersonParticulars.Empty);
        record.CurrentSubmission.Relationship.ShouldBe(DueDiligenceRelationship.Empty);
        record.CurrentSubmission.Purpose.ShouldBeNull();
        record.CurrentSubmission.ExpectedDepositsAmount.ShouldBeNull();
    }

    [Test]
    public void ASecondCustomerParty_CannotBeAdded()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        Should.Throw<DomainException>(() => record.AddParty(PartyKind.Person, PartyRole.Customer));
        record.Parties.Count.ShouldBe(1);
    }

    [Test]
    public void Missing_WithNothingFilledIn_IsAllFour_InOrder()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        record.Missing().ShouldBe([
            DueDiligenceItem.FamilyName, DueDiligenceItem.DateOfBirth, DueDiligenceItem.Address, DueDiligenceItem.Purpose]);
        DueDiligenceRecord.MissingWithoutRecord.ShouldBe(record.Missing());
    }

    [TestCase(DueDiligenceItem.FamilyName)]
    [TestCase(DueDiligenceItem.DateOfBirth)]
    [TestCase(DueDiligenceItem.Address)]
    [TestCase(DueDiligenceItem.Purpose)]
    public void Missing_WithOneItemFilledIn_IsTheOtherThree(DueDiligenceItem filled)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        var person = PersonParticulars.Create(
            null,
            null,
            filled == DueDiligenceItem.FamilyName ? "Lee" : null,
            filled == DueDiligenceItem.DateOfBirth ? new DateOnly(1984, 3, 17) : null,
            filled == DueDiligenceItem.Address ? Address.Create(["12 Example Street"], "NZ") : null,
            Today);
        var relationship = DueDiligenceRelationship.Create(
            filled == DueDiligenceItem.Purpose ? "Savings." : null, null, null, null);

        record.Prepare(HolderKind.Individual, person, relationship, 5, At);

        record.Missing().ShouldBe(DueDiligenceRecord.MissingWithoutRecord.Where(item => item != filled).ToArray());
    }

    [Test]
    public void Missing_WithAllFourFilledIn_IsEmpty_AndTheOtherItemsNeverCount()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        var person = PersonParticulars.Create(
            null, null, "Lee", new DateOnly(1984, 3, 17), Address.Create(["12 Example Street"], "NZ"), Today);

        record.Prepare(HolderKind.Individual, person, DueDiligenceRelationship.Create("Savings.", null, null, null), 5, At);

        record.Missing().ShouldBeEmpty();
    }

    [Test]
    public void Missing_WithOnlyTheItemsThatNeverCount_IsAllFour()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        var person = PersonParticulars.Create("Jordan", "Mere", null, null, null, Today);
        var relationship = DueDiligenceRelationship.Create(null, "Salary.", Money.Create(1m, "NZD"), "Monthly.");

        record.Prepare(HolderKind.Individual, person, relationship, 5, At);

        record.Missing().ShouldBe(DueDiligenceRecord.MissingWithoutRecord);
    }

    private static PersonParticulars Jordan() => PersonParticulars.Create(
        "Jordan", "Mere", "Lee", new DateOnly(1984, 3, 17),
        Address.Create(["12 Example Street", "Kelburn", "Wellington 6012"], "NZ"), Today);
}
