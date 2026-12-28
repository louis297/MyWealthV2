using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R9 (docs/features/fund-tax.md): the day the income of a fund is attributed through.</summary>
public class ManagedFundAttributedThroughTests
{
    private static readonly DateOnly Start = new(2027, 2, 1);
    private static readonly DateOnly First = new(2027, 2, 3);
    private static readonly DateOnly Today = new(2027, 1, 20);

    /// <summary>A fund whose income is worked out for <paramref name="incomeDays"/> days from <see cref="First"/>.</summary>
    private static ManagedFund Fund(int incomeDays)
    {
        var fund = DealingFixtures.Fund(withUnit: false);
        for (var day = Start; day < First.AddDays(incomeDays); day = day.AddDays(1))
        {
            fund.MarkValued(day);
        }

        for (var day = 0; day < incomeDays; day++)
        {
            fund.MarkIncomeWorkedOut(Settings(), First.AddDays(day));
        }

        return fund;
    }

    private static FundTaxSettings Settings(int fundId = DealingFixtures.FundId) =>
        FundTaxSettings.State(DealingFixtures.Fund(id: fundId), First, 41, Today, DealingFixtures.Entered);

    [Test]
    public void TheIncome_IsAttributedOneDayAtATime_FromTheDayOfTheSettings()
    {
        var fund = Fund(incomeDays: 3);
        fund.AttributedThrough.ShouldBeNull();
        fund.NextDayToAttribute(Settings()).ShouldBe(First);

        fund.MarkAttributed(Settings(), First);
        fund.AttributedThrough.ShouldBe(First);
        fund.NextDayToAttribute(Settings()).ShouldBe(First.AddDays(1));
        fund.MarkAttributed(Settings(), First.AddDays(1));

        fund.AttributedThrough.ShouldBe(First.AddDays(1));
    }

    [Test]
    public void AnotherDay_IsRefused()
    {
        var fund = Fund(incomeDays: 4);
        Should.Throw<DomainException>(() => fund.MarkAttributed(Settings(), Start));
        Should.Throw<DomainException>(() => fund.MarkAttributed(Settings(), First.AddDays(1)));
        fund.MarkAttributed(Settings(), First);

        Should.Throw<DomainException>(() => fund.MarkAttributed(Settings(), First));
        Should.Throw<DomainException>(() => fund.MarkAttributed(Settings(), First.AddDays(2)));

        fund.AttributedThrough.ShouldBe(First);
    }

    [Test]
    public void ADayWhoseIncomeIsNotWorkedOut_IsRefused()
    {
        Should.Throw<DomainException>(() => Fund(incomeDays: 0).MarkAttributed(Settings(), First));

        var fund = Fund(incomeDays: 1);
        fund.MarkAttributed(Settings(), First);

        Should.Throw<DomainException>(() => fund.MarkAttributed(Settings(), First.AddDays(1)));
        fund.AttributedThrough.ShouldBe(fund.IncomeThrough);
    }

    [Test]
    public void TheSettingsOfAnotherFund_AreRefused() =>
        Should.Throw<DomainException>(() => Fund(incomeDays: 1).MarkAttributed(Settings(fundId: 99), First));
}
