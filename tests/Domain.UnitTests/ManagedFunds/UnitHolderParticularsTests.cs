using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-tax-statements R12 (docs/features/fund-tax-statements.md): how a document and a file name a unit holder, and what a
/// certificate would lack.</summary>
public class UnitHolderParticularsTests
{
    private const string Email = "bo@example.test";

    private static readonly DateOnly Today = new(2028, 5, 10);
    private static readonly DateOnly Born = new(1987, 7, 22);
    private static readonly IrdNumber Number = IrdNumber.TryParse("49098576")!;
    private static readonly Address Home = Address.Create(["12 Sample Road", "Tauranga 3110"], "NZ");

    private static UnitHolderParticulars Person(
        string? first = "Bo", string? middle = null, string? family = "Example", DateOnly? born = null, Address? address = null, IrdNumber? number = null) =>
        UnitHolderParticulars.From("B", Email, PersonParticulars.Create(first, middle, family, born, address, Today), number);

    [Test]
    public void APerson_IsNamedByTheApprovedRecord()
    {
        var holder = Person(born: Born, address: Home, number: Number);

        (holder.Name, holder.DateOfBirth, holder.Country, holder.Email, holder.IrdNumber).ShouldBe(("Bo Example", Born, "NZ", Email, Number));
        holder.AddressLines.ShouldBe(["12 Sample Road", "Tauranga 3110"]);
        holder.Missing.ShouldBeEmpty();
    }

    [TestCase("Bo", "Lee Kim", "Example", "Bo Lee Kim Example")]
    [TestCase(null, null, "Example", "Example")]
    [TestCase("Bo", null, null, "Bo")]
    [TestCase(null, null, null, "B")]
    public void TheNames_ThatAreThere_AreJoined(string? first, string? middle, string? family, string name) =>
        Person(first, middle, family).Name.ShouldBe(name);

    [Test]
    public void AnEntity_HasItsLegalName_AndNoDateOfBirth()
    {
        var entity = EntityParticulars.Create("Delta Example Limited", null, null, null, new DateOnly(2001, 2, 3), Home, null, null, null, Today);

        var holder = UnitHolderParticulars.From("D", Email, new PartyParticulars(null, entity, null), null);

        (holder.Name, holder.DateOfBirth, holder.Country).ShouldBe(("Delta Example Limited", null, "NZ"));
        holder.Missing.ShouldBe([UnitHolderParticular.IrdNumber]);
    }

    /// <summary>R12: the order of what is missing is always the same.</summary>
    [Test]
    public void ACustomerWithNoApprovedRecord_IsNamedAsTheCustomer()
    {
        var holder = UnitHolderParticulars.From("Bo", Email, null, null);

        (holder.Name, holder.DateOfBirth, holder.Country).ShouldBe(("Bo", null, null));
        holder.AddressLines.ShouldBeEmpty();
        holder.Missing.ShouldBe([UnitHolderParticular.IrdNumber, UnitHolderParticular.Address, UnitHolderParticular.DateOfBirth]);
        Person(address: Home, number: Number).Missing.ShouldBe([UnitHolderParticular.DateOfBirth]);
        Person(born: Born, number: Number).Missing.ShouldBe([UnitHolderParticular.Address]);
    }
}
