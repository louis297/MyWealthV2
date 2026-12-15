using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-entities R13, R14: the particulars of an entity.</summary>
public class EntityParticularsTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Test]
    public void Create_TrimsEachText_StoresTheCountryUpperCase_AndAnEmptyTextAsNull()
    {
        var entity = EntityParticulars.Create(
            "  Harper Family Trust ", " Discretionary family trust ", "nz", " ", new DateOnly(2015, 6, 2),
            Address.Create(["18 Example Road"], "NZ"), " Three trustees. ", "\t", " The children. ", Today);

        entity.LegalName.ShouldBe("Harper Family Trust");
        entity.LegalForm.ShouldBe("Discretionary family trust");
        entity.Country.ShouldBe("NZ");
        entity.RegistrationNumber.ShouldBeNull();
        entity.FormedOn.ShouldBe(new DateOnly(2015, 6, 2));
        entity.Address!.Lines.ShouldBe(["18 Example Road"]);
        entity.Structure.ShouldBe("Three trustees.");
        entity.BeneficiaryClasses.ShouldBeNull();
        entity.CharitableObjects.ShouldBe("The children.");
    }

    [Test]
    public void Empty_HoldsNothing()
    {
        var empty = EntityParticulars.Empty;

        new object?[]
            {
                empty.LegalName, empty.LegalForm, empty.Country, empty.RegistrationNumber, empty.FormedOn, empty.Address,
                empty.Structure, empty.BeneficiaryClasses, empty.CharitableObjects
            }
            .ShouldAllBe(value => value == null);
    }

    [TestCase("LegalName", 200)]
    [TestCase("LegalForm", 200)]
    [TestCase("RegistrationNumber", 50)]
    [TestCase("Structure", 2000)]
    [TestCase("BeneficiaryClasses", 2000)]
    [TestCase("CharitableObjects", 2000)]
    public void EachText_IsTakenAtItsLimit_AndRefusedOverIt_AtItsField(string field, int limit)
    {
        Refusals(field, new string('x', limit)).ShouldBeEmpty();
        Refusals(field, new string('x', limit + 1)).ShouldBe(
            [new DueDiligenceRefusal(field, $"{field} must be at most {limit} characters.")]);
    }

    [TestCase("NZ")]
    [TestCase("au")]
    [TestCase(null)]
    public void ACountryOfCountries_OrNone_IsTaken(string? country)
    {
        Refusals("Country", country).ShouldBeEmpty();
    }

    [TestCase("XX")]
    [TestCase("NZL")]
    [TestCase(" ")]
    public void ACountryThatIsNotACode_IsRefused_AtCountry(string country)
    {
        Refusals("Country", country).ShouldBe(
            [new DueDiligenceRefusal("Country", EntityParticulars.CountryMessage)]);
    }

    [TestCase("1600-01-01", true)]
    [TestCase("1599-12-31", false)]
    [TestCase("2026-12-16", true)]
    [TestCase("2026-12-17", false)]
    public void FormedOn_IsTakenFrom1600_ToTheDayAfterToday(string day, bool taken)
    {
        var refusals = EntityParticulars.RefusalsOf(
            null, null, null, null, DateOnly.Parse(day), null, null, null, Today);

        if (taken)
        {
            refusals.ShouldBeEmpty();
        }
        else
        {
            refusals.ShouldBe([new DueDiligenceRefusal("FormedOn", EntityParticulars.FormedOnMessage)]);
        }
    }

    [Test]
    public void Create_ThrowsTheFirstRefusal()
    {
        Should.Throw<DomainException>(() => EntityParticulars.Create(
                new string('x', 201), null, null, null, null, null, null, null, null, Today))
            .Message.ShouldBe("LegalName must be at most 200 characters.");
    }

    [Test]
    public void TwoEntitiesWithTheSameValues_AreEqual()
    {
        EntityParticulars.Create("Example Joinery Limited", null, "NZ", "1234567", null, null, null, null, null, Today)
            .ShouldBe(EntityParticulars.Create(
                "Example Joinery Limited", null, "nz", "1234567", null, null, null, null, null, Today));
    }

    private static IReadOnlyList<DueDiligenceRefusal> Refusals(string field, string? value) =>
        EntityParticulars.RefusalsOf(
            field == "LegalName" ? value : null,
            field == "LegalForm" ? value : null,
            field == "Country" ? value : null,
            field == "RegistrationNumber" ? value : null,
            null,
            field == "Structure" ? value : null,
            field == "BeneficiaryClasses" ? value : null,
            field == "CharitableObjects" ? value : null,
            Today);
}
