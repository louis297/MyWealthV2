using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Customer-statement R29 and R30: the firm details of a Tenant.</summary>
public class TenantFirmDetailsTests
{
    private static Currency Nzd() => Currency.Create("NZD", "New Zealand dollar", 2);

    [Test]
    public void ANewTenant_HasNoFirmDetails()
    {
        var tenant = Tenant.Create("Acme", "acme", Nzd());

        tenant.FirmDetails.ShouldBe(FirmDetails.None);
        tenant.FirmDetails.IsEmpty.ShouldBeTrue();
    }

    [Test]
    public void Create_TrimsEachText()
    {
        var details = FirmDetails.Create("  Demo Wealth Limited ", " 1 Example Street \r\n Wellington 6011 ", " Ask us ", " FSP123 ");

        details.ShouldBe(new FirmDetails("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Ask us", "FSP123"));
    }

    [Test]
    public void Create_TurnsAnEmptyTextIntoNone()
    {
        var details = FirmDetails.Create("", "   ", null, " \n ");

        details.ShouldBe(FirmDetails.None);
        details.IsEmpty.ShouldBeTrue();
    }

    [TestCase(FirmDetails.NameMaxLength, true)]
    [TestCase(FirmDetails.NameMaxLength + 1, false)]
    public void Create_TheName_IsAtMost200Characters(int length, bool accepted) =>
        Check(() => FirmDetails.Create(new string('n', length), null, null, null), accepted, "name must be at most 200 characters.");

    [TestCase(FirmDetails.ContactMaxLength, true)]
    [TestCase(FirmDetails.ContactMaxLength + 1, false)]
    public void Create_TheContactLine_IsAtMost200Characters(int length, bool accepted) =>
        Check(() => FirmDetails.Create(null, null, new string('c', length), null), accepted, "contact must be at most 200 characters.");

    [TestCase(FirmDetails.NoteMaxLength, true)]
    [TestCase(FirmDetails.NoteMaxLength + 1, false)]
    public void Create_TheNote_IsAtMost200Characters(int length, bool accepted) =>
        Check(() => FirmDetails.Create(null, null, null, new string('x', length)), accepted, "note must be at most 200 characters.");

    [TestCase(FirmDetails.AddressMaxLength, true)]
    [TestCase(FirmDetails.AddressMaxLength + 1, false)]
    public void Create_TheAddress_IsAtMost400Characters(int length, bool accepted) =>
        Check(() => FirmDetails.Create(null, new string('a', length), null, null), accepted, "address must be at most 400 characters.");

    [Test]
    public void Create_TheAddress_HasAtMost4Lines()
    {
        FirmDetails.Create(null, "1\n2\n3\n4", null, null).Address.ShouldBe("1\n2\n3\n4");

        var exception = Should.Throw<DomainException>(() => FirmDetails.Create(null, "1\n2\n3\n4\n5", null, null));
        exception.Message.ShouldBe("address must have at most 4 lines.");
    }

    [TestCase("name")]
    [TestCase("contact")]
    [TestCase("note")]
    public void Create_ALineBreakOutsideTheAddress_IsRefused(string member)
    {
        var text = "first\nsecond";
        var exception = Should.Throw<DomainException>(() => FirmDetails.Create(
            member == "name" ? text : null, null, member == "contact" ? text : null, member == "note" ? text : null));

        exception.Message.ShouldBe($"{member} must be one line.");
    }

    [Test]
    public void Refusal_IsNullForDetailsThatCanBeStored() =>
        FirmDetails.Refusal("Demo", "1\n2", "Ask", "Note").ShouldBeNull();

    [Test]
    public void SetFirmDetails_ReplacesAllFour()
    {
        var tenant = Tenant.Create("Acme", "acme", Nzd());
        tenant.SetFirmDetails(FirmDetails.Create("Demo Wealth Limited", "1 Example Street", "Ask us", "FSP123"));

        tenant.SetFirmDetails(FirmDetails.Create(null, null, "Questions: statements@demo.example", null));

        tenant.FirmDetails.ShouldBe(new FirmDetails(null, null, "Questions: statements@demo.example", null));
        (tenant.FirmName, tenant.FirmAddress, tenant.FirmContact, tenant.FirmNote)
            .ShouldBe((null, null, "Questions: statements@demo.example", null));
    }

    [Test]
    public void SetFirmDetails_RaisesNoEvent()
    {
        var tenant = Tenant.Create("Acme", "acme", Nzd());
        tenant.ClearDomainEvents();

        tenant.SetFirmDetails(FirmDetails.Create("Demo", null, null, null));

        tenant.DomainEvents.ShouldBeEmpty();
        tenant.FirmName.ShouldBe("Demo");
    }

    private static void Check(Func<FirmDetails> create, bool accepted, string message)
    {
        if (accepted)
        {
            Should.NotThrow(create);
            return;
        }

        Should.Throw<DomainException>(create).Message.ShouldBe(message);
    }
}
