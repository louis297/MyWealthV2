using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Tax.InvestorRateFixtures;

namespace MyWealthV2.Domain.UnitTests.Tax;

/// <summary>Fund tax R4, R5 (docs/features/fund-tax.md): what a Customer may notify, and what a notice keeps.</summary>
public class InvestorRateNoticeTests
{
    private const string AnyRate = "RatePercent must be 0, 10.5, 17.5 or 28.";
    private const string OfAPerson = "RatePercent must be 10.5, 17.5 or 28 for an individual.";
    private const string OfACompany = "RatePercent must be 0 for a company.";

    [Test]
    public void ANotice_KeepsTheRate_TheDayItWasTold_AndWhoRecordedIt()
    {
        var notice = Notice(10.5m, new DateOnly(2027, 12, 30));

        notice.PublicId.ShouldNotBe(Guid.Empty);
        notice.TenantId.ShouldBe(TenantId);
        notice.UserId.ShouldBe(Customer);
        notice.RatePercent.ShouldBe(10.5m);
        notice.NotifiedOn.ShouldBe(new DateOnly(2027, 12, 30));
        notice.RecordedByUserId.ShouldBe(Adviser);
        notice.RecordedAt.ShouldBe(Now);
    }

    [TestCase(null, "10.5,17.5,28")]
    [TestCase(HolderKind.Individual, "10.5,17.5,28")]
    [TestCase(HolderKind.Company, "0")]
    [TestCase(HolderKind.Trust, "0,10.5,17.5,28")]
    public void TheRates_OfAKindOfHolder(HolderKind? holderKind, string rates)
    {
        var expected = rates.Split(',').Select(rate => decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture)).ToList();

        PrescribedInvestorRates.For(holderKind).ShouldBe(expected);
        foreach (var rate in expected)
        {
            Notice(rate, Today, holderKind).RatePercent.ShouldBe(rate);
        }
    }

    [TestCase(null, 0, OfAPerson)]
    [TestCase(HolderKind.Individual, 0, OfAPerson)]
    [TestCase(HolderKind.Company, 28, OfACompany)]
    [TestCase(HolderKind.Company, 10.5, OfACompany)]
    [TestCase(HolderKind.Individual, 33, AnyRate)]
    [TestCase(HolderKind.Company, 15, AnyRate)]
    [TestCase(HolderKind.Trust, 39, AnyRate)]
    [TestCase(HolderKind.Trust, -28, AnyRate)]
    public void AnotherRate_IsRefused(HolderKind? holderKind, double ratePercent, string message) =>
        Refused(() => Notice((decimal)ratePercent, Today, holderKind), "RatePercent", message);

    [Test]
    public void AnOverseasCustomer_AndOneWithNoIrdNumber_NotifyNoRate()
    {
        Refused(
            () => Notice(28m, Today, profile: Profile(TaxResidency.Overseas)), "RatePercent", "An overseas customer is taxed at 28%.");
        Refused(
            () => Notice(28m, Today, profile: Profile(irdNumberHeld: false)),
            "RatePercent", "A rate can be notified only when the IRD number is held.");
        Refused(
            () => Notice(28m, Today, profile: CustomerTaxProfile.NotProvided),
            "RatePercent", "A rate can be notified only when the IRD number is held.");
    }

    [Test]
    public void TheDay_IsTodayOrBefore()
    {
        Notice(28m, Today).NotifiedOn.ShouldBe(Today);
        Notice(28m, new DateOnly(2019, 4, 1)).NotifiedOn.ShouldBe(new DateOnly(2019, 4, 1));

        Refused(() => Notice(28m, Today.AddDays(1)), "NotifiedOn", "NotifiedOn cannot be after today (UTC).");
    }

    private static void Refused(Action act, string field, string message)
    {
        var refusal = Should.Throw<InvestorRateNoticeException>(act);
        refusal.Field.ShouldBe(field);
        refusal.Message.ShouldBe(message);
    }
}
