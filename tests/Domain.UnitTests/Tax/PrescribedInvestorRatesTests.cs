using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Tax.InvestorRateFixtures;

namespace MyWealthV2.Domain.UnitTests.Tax;

/// <summary>Fund tax R6 (docs/features/fund-tax.md): the rate of a Customer for a quarter, with why.</summary>
public class PrescribedInvestorRatesTests
{
    private static readonly DateOnly To = new(2027, 12, 31);

    [Test]
    public void TheLatestNotice_OnTheLastDay_HoldsForTheQuarter()
    {
        var november = Notice(28m, new DateOnly(2027, 11, 10));
        var lastDay = Notice(17.5m, To);
        var dayAfter = Notice(10.5m, To.AddDays(1));

        PrescribedInvestorRates.OfQuarter(Profile(), [dayAfter, november, lastDay], To)
            .ShouldBe(new InvestorRate(17.5m, InvestorRateBasis.Notified, lastDay));
        PrescribedInvestorRates.OfQuarter(Profile(), [dayAfter, november], To)
            .ShouldBe(new InvestorRate(28m, InvestorRateBasis.Notified, november));
    }

    [Test]
    public void OfTwoNoticesOfOneDay_TheOneRecordedLastHolds()
    {
        var day = new DateOnly(2027, 12, 30);
        var first = Notice(10.5m, day, recordedAt: Now);
        var second = Notice(17.5m, day, recordedAt: Now.AddMinutes(1));

        PrescribedInvestorRates.LatestOn([second, first], To).ShouldBe(second);
        PrescribedInvestorRates.LatestOn([first, second], To).ShouldBe(second);
    }

    [Test]
    public void ANoticeOfAnEarlierDay_ThatIsRecordedLater_IsNotTheLatest()
    {
        var december = Notice(17.5m, new DateOnly(2027, 12, 1), recordedAt: Now);
        var october = Notice(28m, new DateOnly(2027, 10, 1), recordedAt: Now.AddDays(1));

        PrescribedInvestorRates.LatestOn([december, october], To).ShouldBe(december);
    }

    [Test]
    public void WithNoNoticeByTheLastDay_TheRateIsTheDefault()
    {
        PrescribedInvestorRates.OfQuarter(Profile(), [], To).ShouldBe(new InvestorRate(28m, InvestorRateBasis.NotNotified, null));
        PrescribedInvestorRates.OfQuarter(Profile(), [Notice(10.5m, To.AddDays(1))], To)
            .ShouldBe(new InvestorRate(28m, InvestorRateBasis.NotNotified, null));
        PrescribedInvestorRates.LatestOn([], To).ShouldBeNull();
    }

    [Test]
    public void TheProfile_ComesBeforeANotice()
    {
        // The notice was recorded when the profile still allowed one.
        InvestorRateNotice[] notices = [Notice(10.5m, new DateOnly(2027, 11, 10))];

        PrescribedInvestorRates.OfQuarter(Profile(TaxResidency.Overseas), notices, To)
            .ShouldBe(new InvestorRate(28m, InvestorRateBasis.NonResident, null));
        PrescribedInvestorRates.OfQuarter(Profile(irdNumberHeld: false), notices, To)
            .ShouldBe(new InvestorRate(28m, InvestorRateBasis.NoIrdNumber, null));
        PrescribedInvestorRates.OfQuarter(Profile(TaxResidency.Overseas, irdNumberHeld: false), notices, To).Basis
            .ShouldBe(InvestorRateBasis.NonResident);
        PrescribedInvestorRates.OfQuarter(CustomerTaxProfile.NotProvided, notices, To)
            .ShouldBe(new InvestorRate(28m, InvestorRateBasis.NoIrdNumber, null));
    }
}
