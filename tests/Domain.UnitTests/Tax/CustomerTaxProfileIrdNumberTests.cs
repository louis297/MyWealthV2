using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Tax.InvestorRateFixtures;

namespace MyWealthV2.Domain.UnitTests.Tax;

/// <summary>Fund-tax-statements R4, R5: the IRD number on a tax profile, stored only while the firm states that it holds it.</summary>
public class CustomerTaxProfileIrdNumberTests
{
    private const int Another = 32;

    private static readonly IrdNumber Number = IrdNumber.TryParse("35901981")!;
    private static readonly DateTimeOffset Later = Now.AddDays(3);

    [TestCase(TaxResidency.NewZealand)]
    [TestCase(TaxResidency.Overseas)]
    public void ANumberThatIsHeld_IsStored_WithWhoAndWhen(TaxResidency residency)
    {
        var profile = Profile(residency);

        profile.StoreIrdNumber(Number, Another, Later).ShouldBeTrue();

        (profile.IrdNumber, profile.IrdNumberStoredByUserId, profile.IrdNumberStoredAt).ShouldBe((Number, Another, Later));
        (profile.TaxResidency, profile.IrdNumberHeld, profile.UpdatedByUserId, profile.UpdatedAt).ShouldBe((residency, true, Adviser, Now));
    }

    [Test]
    public void ANumberThatIsNotHeld_IsRefused()
    {
        var profile = Profile(irdNumberHeld: false);

        Should.Throw<DomainException>(() => profile.StoreIrdNumber(Number, Adviser, Now))
            .Message.ShouldBe("Record on the tax profile that the IRD number is held first.");

        profile.IrdNumber.ShouldBeNull();
        profile.RefusalOfIrdNumber().ShouldBe("Record on the tax profile that the IRD number is held first.");
        CustomerTaxProfile.NotProvided.RefusalOfIrdNumber().ShouldNotBeNull();
        Profile().RefusalOfIrdNumber().ShouldBeNull();
    }

    /// <summary>R5: a repeat writes nothing, so who stored it and when stay; another number replaces it.</summary>
    [Test]
    public void ARepeat_ChangesNothing_AndAnotherNumberReplacesIt()
    {
        var profile = Profile();
        profile.StoreIrdNumber(Number, Adviser, Now).ShouldBeTrue();

        profile.StoreIrdNumber(IrdNumber.TryParse("035-901-981")!, Another, Later).ShouldBeFalse();
        (profile.IrdNumberStoredByUserId, profile.IrdNumberStoredAt).ShouldBe((Adviser, Now));

        var other = IrdNumber.TryParse("49098576")!;
        profile.StoreIrdNumber(other, Another, Later).ShouldBeTrue();
        (profile.IrdNumber, profile.IrdNumberStoredByUserId, profile.IrdNumberStoredAt).ShouldBe((other, Another, Later));
    }

    [Test]
    public void ARemove_TakesTheNumberAndWhoStoredIt()
    {
        var profile = Profile();
        profile.StoreIrdNumber(Number, Adviser, Now);

        profile.RemoveIrdNumber().ShouldBeTrue();
        profile.RemoveIrdNumber().ShouldBeFalse();

        (profile.IrdNumber, profile.IrdNumberStoredByUserId, profile.IrdNumberStoredAt).ShouldBe((null, null, null));
        profile.IrdNumberHeld.ShouldBeTrue();
    }

    /// <summary>R5: the firm cannot state that it does not hold a number that the platform stores.</summary>
    [Test]
    public void AWriteOfTheProfile_KeepsTheNumber_AndCannotSayThatItIsNotHeld()
    {
        var profile = Profile();
        profile.StoreIrdNumber(Number, Adviser, Now);

        profile.Set(TaxResidency.Overseas, true, null, Another, Later);
        profile.IrdNumber.ShouldBe(Number);

        Should.Throw<DomainException>(() => profile.Set(TaxResidency.NewZealand, false, null, Another, Later))
            .Message.ShouldBe("Remove the stored IRD number first.");
        profile.RefusalOfHeld(false).ShouldBe("Remove the stored IRD number first.");
        profile.RefusalOfHeld(true).ShouldBeNull();
        (profile.TaxResidency, profile.IrdNumberHeld).ShouldBe((TaxResidency.Overseas, true));

        profile.RemoveIrdNumber();
        profile.RefusalOfHeld(false).ShouldBeNull();
        profile.Set(TaxResidency.NewZealand, false, null, Another, Later);
        profile.IrdNumberHeld.ShouldBeFalse();
    }
}
