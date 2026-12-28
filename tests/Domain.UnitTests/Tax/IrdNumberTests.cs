using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Tax;

/// <summary>Fund-tax-statements R4 to R6, R8: the check that Inland Revenue publishes for an IRD number, with its six examples,
/// how a number is typed and stored, and how it is read.</summary>
public class IrdNumberTests
{
    /// <summary>R8: Inland Revenue's examples. The third needs the second set of weights.</summary>
    [TestCase("49091850", true)]
    [TestCase("35901981", true)]
    [TestCase("49098576", true)]
    [TestCase("136410132", true)]
    [TestCase("136410133", false)]
    [TestCase("9125568", false)]
    public void TheExamplesOfInlandRevenue_AnswerAsPublished(string digits, bool valid) =>
        IrdNumber.IsValid(digits).ShouldBe(valid);

    /// <summary>R8: from 10,000,000 to 200,000,000. The check digit of each number here is right.</summary>
    [TestCase("009999996", false)]
    [TestCase("010000009", true)]
    [TestCase("199999990", true)]
    [TestCase("200000005", false)]
    public void ANumberOutsideTheRange_IsNotValid(string digits, bool valid) => IrdNumber.IsValid(digits).ShouldBe(valid);

    /// <summary>R8: both sets of weights give 10, so no last digit is right.</summary>
    [Test]
    public void ABaseWithNoCheckDigit_IsNotValid([Range(0, 9)] int last) => IrdNumber.IsValid($"4900043{last}").ShouldBe(false);

    [TestCase("00000000")]
    [TestCase("000000000")]
    [TestCase("")]
    [TestCase(null)]
    [TestCase("4909185O")]
    [TestCase("４９０９１８５０")]
    public void WhatIsNoNumber_IsNotValid(string? digits) => IrdNumber.IsValid(digits).ShouldBe(false);

    /// <summary>R4, R5: spaces and hyphens are taken out, and a number of eight digits gets a leading zero.</summary>
    [TestCase("35901981", "035901981")]
    [TestCase("035901981", "035901981")]
    [TestCase("35-901-981", "035901981")]
    [TestCase(" 136 410 132 ", "136410132")]
    [TestCase("136-410-132", "136410132")]
    public void ATypedNumber_IsStoredAsNineDigits(string text, string digits)
    {
        var number = IrdNumber.TryParse(text);

        number.ShouldNotBeNull();
        number.Digits.ShouldBe(digits);
        number.ToString().ShouldBe(digits);
    }

    [TestCase("9125568")]
    [TestCase("1364101320")]
    [TestCase("0035901981")]
    [TestCase("136410133")]
    [TestCase("35.901.981")]
    [TestCase("IRD 35901981")]
    [TestCase("--")]
    [TestCase("")]
    [TestCase(null)]
    public void AnythingElse_IsNoNumber(string? text) =>
        IrdNumber.TryParse(text).ShouldBeNull();

    /// <summary>R6: the last four digits behind four stars.</summary>
    [Test]
    public void ARead_GivesTheLastFourDigits() =>
        IrdNumber.TryParse("35901981").ShouldNotBeNull().Masked().ShouldBe("****1981");

    [Test]
    public void TwoOfTheSameDigits_AreTheSame() =>
        IrdNumber.TryParse("35901981").ShouldBe(IrdNumber.TryParse("035-901-981").ShouldNotBeNull());
}
