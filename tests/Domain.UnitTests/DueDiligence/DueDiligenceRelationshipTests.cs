using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-records R14 to R17: the relationship of a submission.</summary>
public class DueDiligenceRelationshipTests
{
    [Test]
    public void TheTexts_AreTrimmed_AndAnEmptyOneIsNull()
    {
        var relationship = DueDiligenceRelationship.Create("  Savings. ", " ", null, " Monthly. ");

        relationship.Purpose.ShouldBe("Savings.");
        relationship.SourceOfFunds.ShouldBeNull();
        relationship.ExpectedActivity.ShouldBe("Monthly.");
    }

    [Test]
    public void ATextOf1000Characters_IsStored_AndOf1001_IsRefused_AtItsField()
    {
        DueDiligenceRelationship.TextRefusalOf("Purpose", new string('a', 1000)).ShouldBeNull();

        var refusal = DueDiligenceRelationship.TextRefusalOf("SourceOfFunds", new string('a', 1001));

        refusal.ShouldNotBeNull();
        refusal.Field.ShouldBe("SourceOfFunds");
        refusal.Message.ShouldBe("SourceOfFunds must be at most 1000 characters.");
    }

    [TestCase("0")]
    [TestCase("60000")]
    [TestCase("0.0001")]
    [TestCase("999999999999.9999")]
    [TestCase("60000.00000")]
    public void AnAmount_IsStored(string amount)
    {
        DueDiligenceRelationship.AmountRefusalOf(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture))
            .ShouldBeNull();
    }

    [TestCase("-0.0001")]
    [TestCase("0.00001")]
    [TestCase("1000000000000")]
    public void AnAmount_IsRefused_AtAmount(string amount)
    {
        var refusal = DueDiligenceRelationship.AmountRefusalOf(
            decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        refusal.ShouldNotBeNull();
        refusal.Field.ShouldBe("Amount");
    }

    [Test]
    public void Create_Throws_OnARefusal()
    {
        Should.Throw<DomainException>(() => DueDiligenceRelationship.Create(new string('a', 1001), null, null, null));
        Should.Throw<DomainException>(() => DueDiligenceRelationship.Create(null, null, Money.Create(-1m, "NZD"), null));
    }
}
