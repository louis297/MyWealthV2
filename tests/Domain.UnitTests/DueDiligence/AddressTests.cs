using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-records R11: an address of 1 to 4 lines and a country.</summary>
public class AddressTests
{
    [Test]
    public void OneLine_AndACountry_AreStored_Trimmed_TheCountryUpperCase()
    {
        var address = Address.Create(["  12 Example Street  "], " nz ");

        address.Lines.ShouldBe(["12 Example Street"]);
        address.Country.ShouldBe("NZ");
    }

    [Test]
    public void FourLines_AreStored_InOrder()
    {
        var address = Address.Create(["1", "2", "3", "4"], "AU");

        address.Lines.ShouldBe(["1", "2", "3", "4"]);
    }

    [Test]
    public void ALineOf100Characters_IsStored()
    {
        Address.RefusalsOf([new string('a', 100)], "NZ").ShouldBeEmpty();
    }

    [Test]
    public void FiveLines_AreRefused_AtLines()
    {
        Fields(Address.RefusalsOf(["1", "2", "3", "4", "5"], "NZ")).ShouldBe(["Lines"]);
    }

    [Test]
    public void NoLine_AndNoListOfLines_AreRefused_AtLines()
    {
        Fields(Address.RefusalsOf([], "NZ")).ShouldBe(["Lines"]);
        Fields(Address.RefusalsOf(null, "NZ")).ShouldBe(["Lines"]);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void AnEmptyLine_IsRefused_AtLines(string? line)
    {
        Fields(Address.RefusalsOf(["12 Example Street", line], "NZ")).ShouldBe(["Lines"]);
    }

    [Test]
    public void ALineOf101Characters_IsRefused_AtLines()
    {
        var refusals = Address.RefusalsOf([new string('a', 101)], "NZ");

        Fields(refusals).ShouldBe(["Lines"]);
        refusals[0].Message.ShouldBe(Address.LinesMessage);
    }

    [TestCase("XX")]
    [TestCase("NZL")]
    [TestCase("")]
    [TestCase(null)]
    public void ACodeNotInCountries_IsRefused_AtCountry(string? country)
    {
        var refusals = Address.RefusalsOf(["12 Example Street"], country);

        Fields(refusals).ShouldBe(["Country"]);
        refusals[0].Message.ShouldBe("Country must be an ISO 3166-1 alpha-2 country code.");
    }

    [Test]
    public void ARefusal_NeverRepeatsTheValue()
    {
        var refusals = Address.RefusalsOf([new string('q', 101)], "QQ");

        refusals.ShouldAllBe(refusal => !refusal.Message.Contains("qq") && !refusal.Message.Contains("QQ"));
    }

    [Test]
    public void Create_Throws_OnARefusal()
    {
        Should.Throw<DomainException>(() => Address.Create(["1", "2", "3", "4", "5"], "NZ"));
        Should.Throw<DomainException>(() => Address.Create(["1"], "XX"));
    }

    [Test]
    public void TwoAddressesOfTheSameLinesAndCountry_AreEqual()
    {
        Address.Create(["1", "2"], "nz").ShouldBe(Address.Create([" 1", "2 "], "NZ"));
        Address.Create(["1", "2"], "NZ").ShouldNotBe(Address.Create(["2", "1"], "NZ"));
    }

    private static string[] Fields(IReadOnlyList<DueDiligenceRefusal> refusals) =>
        refusals.Select(refusal => refusal.Field).Distinct().ToArray();
}
