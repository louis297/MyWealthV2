using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-records R9, R10: the name and the date of birth of a person.</summary>
public class PersonParticularsTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    [Test]
    public void TheThreeNames_AreTrimmed_AndKeepTheirCase()
    {
        var person = PersonParticulars.Create("  Mary Anne ", " Mere  Ana ", " de la Cruz ", null, null, Today);

        person.FirstName.ShouldBe("Mary Anne");
        person.MiddleNames.ShouldBe("Mere  Ana");
        person.FamilyName.ShouldBe("de la Cruz");
    }

    [TestCase("")]
    [TestCase("   ")]
    public void AnEmptyString_IsStoredAsNull(string empty)
    {
        var person = PersonParticulars.Create(empty, empty, empty, null, null, Today);

        person.FirstName.ShouldBeNull();
        person.MiddleNames.ShouldBeNull();
        person.FamilyName.ShouldBeNull();
        person.ShouldBe(PersonParticulars.Empty);
    }

    [Test]
    public void OneNameOnly_IsTheFamilyName()
    {
        PersonParticulars.RefusalsOf(null, null, "Sukarno", null, Today).ShouldBeEmpty();
    }

    [Test]
    public void NamesOf100Characters_AreStored()
    {
        var name = new string('a', 100);

        PersonParticulars.RefusalsOf(name, name, name, null, Today).ShouldBeEmpty();
    }

    [TestCase(0, "FirstName")]
    [TestCase(1, "MiddleNames")]
    [TestCase(2, "FamilyName")]
    public void ANameOf101Characters_IsRefused_AtItsField(int index, string field)
    {
        var names = new string?[] { "First", "Middle", "Family" };
        names[index] = new string('a', 101);

        var refusals = PersonParticulars.RefusalsOf(names[0], names[1], names[2], null, Today);

        refusals.Select(refusal => refusal.Field).ShouldBe([field]);
        refusals[0].Message.ShouldNotContain("aaa");
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void MiddleNamesWithoutAFirstName_AreRefused_AtMiddleNames(string? firstName)
    {
        var refusals = PersonParticulars.RefusalsOf(firstName, "Mere", "Lee", null, Today);

        refusals.Select(refusal => refusal.Field).ShouldBe(["MiddleNames"]);
        refusals[0].Message.ShouldBe("MiddleNames needs FirstName.");
    }

    [Test]
    public void ADateOfBirthOnTheFirstDayAndOnToday_IsStored()
    {
        PersonParticulars.RefusalsOf(null, null, null, new DateOnly(1900, 1, 1), Today).ShouldBeEmpty();
        PersonParticulars.Create(null, null, null, Today, null, Today).DateOfBirth.ShouldBe(Today);
    }

    [Test]
    public void ADateOfBirthBefore1900_OrAfterToday_IsRefused_AtDateOfBirth()
    {
        foreach (var day in new[] { new DateOnly(1899, 12, 31), Today.AddDays(1) })
        {
            var refusals = PersonParticulars.RefusalsOf(null, null, null, day, Today);

            refusals.Select(refusal => refusal.Field).ShouldBe(["DateOfBirth"]);
            refusals[0].Message.ShouldBe("DateOfBirth must be a date from 1900-01-01 to today.");
        }
    }

    [Test]
    public void TheAddress_IsKept()
    {
        var address = Address.Create(["12 Example Street"], "NZ");

        PersonParticulars.Create(null, null, "Lee", null, address, Today).Address.ShouldBe(address);
    }

    [Test]
    public void Create_Throws_OnARefusal()
    {
        Should.Throw<DomainException>(() => PersonParticulars.Create(null, "Mere", "Lee", null, null, Today));
        Should.Throw<DomainException>(() => PersonParticulars.Create(null, null, "Lee", Today.AddDays(1), null, Today));
    }
}
