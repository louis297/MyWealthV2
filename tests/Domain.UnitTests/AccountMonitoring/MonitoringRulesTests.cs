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

    [TestCase("120000.00", 200, false)]
    [TestCase("120000.01", 200, true)]
    [TestCase("119999.99", 200, false)]
    [TestCase("90000.01", 150, true)]
    [TestCase("90000.00", 150, false)]
    [TestCase("60000.01", 100, true)]
    [TestCase("60000.00", 100, false)]
    public void DepositsExceed_ASumAboveTheShareOfTheExpectation_RaisesTheRule(string received, int percent, bool raises)
    {
        MonitoringRules.DepositsExceed(decimal.Parse(received, System.Globalization.CultureInfo.InvariantCulture), 60000m, percent)
            .ShouldBe(raises);
    }

    [Test]
    public void DepositsExceed_AnExpectationOf0_IsPassedByTheFirstDeposit()
    {
        MonitoringRules.DepositsExceed(0.01m, 0m, 200).ShouldBeTrue();
        MonitoringRules.DepositsExceed(0m, 0m, 200).ShouldBeFalse();
    }

    [TestCase("0", "140000", false)]
    [TestCase("150000", "140000", true)]
    [TestCase("1000", "490", false)]
    [TestCase("1000", "500", true)]
    [TestCase("1000", "1000", true)]
    [TestCase("490", "1000", false)]
    [TestCase("500", "1000", true)]
    public void InAndOut_TheSmallerIsAShareOfTheLarger_InBothOrders(string paidIn, string paidOut, bool raises)
    {
        MonitoringRules.InAndOut(decimal.Parse(paidIn), decimal.Parse(paidOut), 50).ShouldBe(raises);
    }

    [Test]
    public void InAndOut_At100Percent_TheTwoAreEqual()
    {
        MonitoringRules.InAndOut(1000m, 1000m, 100).ShouldBeTrue();
        MonitoringRules.InAndOut(1000m, 999.99m, 100).ShouldBeFalse();
    }
}
