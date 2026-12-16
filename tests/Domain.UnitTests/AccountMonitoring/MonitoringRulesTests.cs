using MyWealthV2.Domain.AccountMonitoring;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R10 to R13: the arithmetic of the monitoring rules.</summary>
public class MonitoringRulesTests
{
    private static readonly DateOnly RequestedOn = new(2027, 3, 4);

    [TestCase(0, true)]
    [TestCase(1, true)]
    [TestCase(6, true)]
    [TestCase(7, false)]
    [TestCase(30, false)]
    public void NewPayee_ABankAccountVerifiedFewerDaysBeforeThanTheLine_RaisesTheRule(int daysBefore, bool raises)
    {
        MonitoringRules.NewPayee(RequestedOn, RequestedOn.AddDays(-daysBefore), 7).ShouldBe(raises);
    }

    [Test]
    public void NewPayee_ADayIsAUtcDay_SoTheDayBeforeIsOneDayWhateverTheHour()
    {
        MonitoringRules.NewPayee(new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 3), 1).ShouldBeFalse();
        MonitoringRules.NewPayee(new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 3), 2).ShouldBeTrue();
    }

    [TestCase("NGATA C", "Ngata", false)]
    [TestCase("ngata casey", "Ngata", false)]
    [TestCase("C NGATA-RIVERS", "Ngata", false)]
    [TestCase("NGÄTA C", "Ngata", false)]
    [TestCase("C NGATA", "Ngāta", false)]
    [TestCase("RIVERS S", "Ngata", true)]
    [TestCase("CASEY N", "Ngata", true)]
    public void PayerDiffers_ComparesThePayerWithTheName(string payer, string name, bool differs)
    {
        MonitoringRules.PayerDiffers(payer, [name]).ShouldBe(differs);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("- / .")]
    public void PayerDiffers_APayerThatIsMissingOrHasNoLetterAndNoDigit_Differs(string? payer)
    {
        MonitoringRules.PayerDiffers(payer, ["Ngata"]).ShouldBeTrue();
    }

    [Test]
    public void PayerDiffers_TheLegalNameOfAnEntityOrATrusteesFamilyName_WillDo()
    {
        string[] names = ["Harbour Family Trust", "Rivers"];

        MonitoringRules.PayerDiffers("HARBOUR FAMILY TRUST", names).ShouldBeFalse();
        MonitoringRules.PayerDiffers("S RIVERS", names).ShouldBeFalse();
        MonitoringRules.PayerDiffers("HARBOUR TRUST", names).ShouldBeTrue();
    }

    [Test]
    public void SamePayer_ComparesTheReducedNamesAndTheMaskedAccounts()
    {
        MonitoringRules.SamePayer("RIVERS S", "****4410", "Rivers, S.", "****4410").ShouldBeTrue();
        MonitoringRules.SamePayer("RIVERS S", "****4410", "RIVERS S", "****4411").ShouldBeFalse();
        MonitoringRules.SamePayer(null, null, null, null).ShouldBeTrue();
    }
}
