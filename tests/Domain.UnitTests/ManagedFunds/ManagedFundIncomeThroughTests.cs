using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund income R5, R6 and R9 (docs/features/fund-income.md): the day the income of a fund is worked out through, and a start
/// day that never passes the first day of income.</summary>
public class ManagedFundIncomeThroughTests
{
    private static readonly DateOnly Start = new(2027, 2, 1);
    private static readonly DateOnly First = new(2027, 2, 3);
    private static readonly DateOnly Today = new(2027, 1, 20);

    private static ManagedFund Fund(int valuedDays)
    {
        var fund = DealingFixtures.Fund(withUnit: false);
        for (var day = 0; day < valuedDays; day++)
        {
            fund.MarkValued(Start.AddDays(day));
        }

        return fund;
    }

    private static FundTaxSettings Settings(int fundId = DealingFixtures.FundId) =>
        FundTaxSettings.State(DealingFixtures.Fund(id: fundId), First, 41, Today, DealingFixtures.Entered);

    [Test]
    public void TheIncome_IsWorkedOutOneDayAtATime_FromTheDayOfTheSettings()
    {
        var fund = Fund(valuedDays: 5);
        fund.IncomeThrough.ShouldBeNull();
        fund.NextDayOfIncome(Settings()).ShouldBe(First);

        fund.MarkIncomeWorkedOut(Settings(), First);
        fund.IncomeThrough.ShouldBe(First);
        fund.NextDayOfIncome(Settings()).ShouldBe(First.AddDays(1));
        fund.MarkIncomeWorkedOut(Settings(), First.AddDays(1));

        fund.IncomeThrough.ShouldBe(First.AddDays(1));
    }

    [Test]
    public void AnotherDay_IsRefused()
    {
        var fund = Fund(valuedDays: 5);
        Should.Throw<DomainException>(() => fund.MarkIncomeWorkedOut(Settings(), Start));
        Should.Throw<DomainException>(() => fund.MarkIncomeWorkedOut(Settings(), First.AddDays(1)));
        fund.MarkIncomeWorkedOut(Settings(), First);

        Should.Throw<DomainException>(() => fund.MarkIncomeWorkedOut(Settings(), First));
        Should.Throw<DomainException>(() => fund.MarkIncomeWorkedOut(Settings(), First.AddDays(2)));

        fund.IncomeThrough.ShouldBe(First);
    }

    [Test]
    public void ADayThatIsNotValued_IsRefused()
    {
        Should.Throw<DomainException>(() => Fund(valuedDays: 0).MarkIncomeWorkedOut(Settings(), First));
        Should.Throw<DomainException>(() => Fund(valuedDays: 2).MarkIncomeWorkedOut(Settings(), First));

        var fund = Fund(valuedDays: 3);
        fund.MarkIncomeWorkedOut(Settings(), First);
        fund.IncomeThrough.ShouldBe(fund.ValuedThrough);
    }

    /// <summary>Fund-limits R25: the income stops on the last PIE day.</summary>
    [Test]
    public void ADayAfterTheLastPieDay_IsRefused()
    {
        var (fund, settings) = (Fund(valuedDays: 5), Settings());
        settings.StateLastDay(First, 41, "Alex Admin", Today, DealingFixtures.Entered);
        fund.MarkIncomeWorkedOut(settings, First);

        Should.Throw<DomainException>(() => fund.MarkIncomeWorkedOut(settings, First.AddDays(1)));

        fund.IncomeThrough.ShouldBe(First);
    }

    [Test]
    public void TheSettingsOfAnotherFund_AreRefused() =>
        Should.Throw<DomainException>(() => Fund(valuedDays: 5).MarkIncomeWorkedOut(Settings(fundId: 99), First));

    [Test]
    public void TheStartDay_MovesToTheFirstDayOfIncome_AndNeverPastIt()
    {
        var fund = DealingFixtures.Fund(withUnit: false);

        Should.Throw<ManagedFundStartDateException>(
                () => fund.Change("Other", First.AddDays(1), null, null, hasAccount: false, Today, First))
            .Message.ShouldBe("The start day cannot be after the day from which the fund is a multi-rate PIE.");
        (fund.Name, fund.StartDate).ShouldBe(("North Balanced Fund", Start));

        fund.Change("Other", First, null, null, hasAccount: false, Today, First);
        (fund.Name, fund.StartDate).ShouldBe(("Other", First));
    }

    [Test]
    public void AFundWithNoTaxSettings_MovesItsStartDayAsBefore()
    {
        var fund = DealingFixtures.Fund(withUnit: false);

        fund.Change("Other", First.AddDays(30), null, null, hasAccount: false, Today);

        fund.StartDate.ShouldBe(First.AddDays(30));
    }
}
