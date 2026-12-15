using MyWealthV2.Domain.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R12: whether the name of a nominated bank account holds the family name, both reduced
/// to their letters and digits, without regard to case and with diacritics removed.</summary>
public class AccountNameComparisonTests
{
    [TestCase("JORDAN LEEWORTHY", "Leeworthy")]
    [TestCase("jordan leeworthy", "LEEWORTHY")]
    public void TheSameNameInAnotherCase_Holds(string accountName, string familyName)
    {
        AccountNameComparison.Holds(accountName, familyName).ShouldBeTrue();
    }

    [TestCase("J OBRIEN", "O'Brien")]
    [TestCase("J O'Brien", "OBrien")]
    [TestCase("Mr J Lee Worthy", "Lee-Worthy")]
    [TestCase("Mr J Lee-Worthy", "Lee Worthy")]
    [TestCase("  J Leeworthy  ", " Leeworthy ")]
    public void AHyphenAnApostropheAndSpaces_OnEitherSide_AreLeftOut(string accountName, string familyName)
    {
        AccountNameComparison.Holds(accountName, familyName).ShouldBeTrue();
    }

    [TestCase("T NGATA", "Ngāta")]
    [TestCase("T Ngāta", "Ngata")]
    [TestCase("Z MULLER", "Müller")]
    public void ADiacriticOnOneSide_IsLeftOut(string accountName, string familyName)
    {
        AccountNameComparison.Holds(accountName, familyName).ShouldBeTrue();
    }

    [Test]
    public void AJointAccountThatHoldsTheName_Holds()
    {
        AccountNameComparison.Holds("J & M Leeworthy", "Leeworthy").ShouldBeTrue();
    }

    [TestCase("J Smith", "Leeworthy")]
    [TestCase("Leewort", "Leeworthy")]
    public void ANameThatDoesNot_DoesNotHold(string accountName, string familyName)
    {
        AccountNameComparison.Holds(accountName, familyName).ShouldBeFalse();
    }

    [TestCase("J Leeworthy", "--")]
    [TestCase("J Leeworthy", "")]
    [TestCase("&&", "Leeworthy")]
    [TestCase("J Leeworthy", null)]
    public void AnEmptyReduction_DoesNotHold(string accountName, string? familyName)
    {
        AccountNameComparison.Holds(accountName, familyName).ShouldBeFalse();
    }

    [Test]
    public void ANameThatHoldsTheFamilyNameAsAPart_Holds_AsTheRuleSays()
    {
        AccountNameComparison.Holds("Fleet Holdings", "Lee").ShouldBeTrue();
    }
}
