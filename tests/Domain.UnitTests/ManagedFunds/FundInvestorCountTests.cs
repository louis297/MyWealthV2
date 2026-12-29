using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-limits R11 and R12 (docs/features/fund-limits.md): the investors of a fund at the end of a day, on §1.1.</summary>
public class FundInvestorCountTests
{
    /// <summary>The Accounts 1 to 6 are those of the Customers A to F.</summary>
    private static readonly Dictionary<int, int> Customers = Enumerable.Range(1, 6).ToDictionary(account => account, account => 100 + account);

    private static FundInvestorCount Count(params decimal[] units) =>
        FundInvestorCount.Of(units.Select((value, index) => (Account: index + 1, value)).ToDictionary(row => row.Account, row => row.value), Customers);

    /// <summary>§1.1: five unit holders on 2027-12-29, and four the day after, when E has redeemed everything.</summary>
    [Test]
    public void TheDaysOfTheExample()
    {
        var (first, second) = (Count(400_000m, 200_000m, 120_000m, 80_000m, 200_000m), Count(400_000m, 200_000m, 120_000m, 80_000m, 0m));

        (first.UnitsOnIssue, first.Count, first.LargestPercent, first.LargestIsAboveMaximum, first.Large.Count).ShouldBe((1_000_000m, 5, 40m, true, 5));
        (second.UnitsOnIssue, second.Count, second.LargestPercent, second.LargestIsAboveMaximum, second.Large.Count).ShouldBe((800_000m, 4, 50m, true, 4));
        second.Investors.Select(row => row.CustomerId).ShouldBe([101, 102, 103, 104]);
    }

    /// <summary>§1.1: the share of A on 2028-09-30, and after the redemption of 2028-11-06.</summary>
    [TestCase(396_000, 1_850_000, 21.4054, true)]
    [TestCase(350_000, 1_804_000, 19.4013, false)]
    public void TheShareOfTheLargest(decimal largest, decimal onIssue, decimal percent, bool above)
    {
        var rest = (onIssue - largest) / 5m;
        var count = Count(largest, rest, rest, rest, rest, rest);

        (count.LargestPercent, count.LargestIsAboveMaximum).ShouldBe((percent, above));
        count.PercentOf(count.Investors[0]).ShouldBe(percent);
    }

    [Test]
    public void ACustomerWithTwoAccounts_IsOneInvestor()
    {
        var count = FundInvestorCount.Of(
            new Dictionary<int, decimal> { [1] = 30m, [2] = 60m, [3] = 40m }, new Dictionary<int, int> { [1] = 101, [2] = 102, [3] = 101 });

        count.Investors.ShouldBe([new FundInvestor(101, 70m), new FundInvestor(102, 60m)]);
        (count.UnitsOnIssue, count.Count, count.LargestPercent).ShouldBe((130m, 2, 53.8462m));
    }

    /// <summary>R11: compared without rounding, so 20.00004% is above and reads 20.0000.</summary>
    [Test]
    public void AShareOfExactlyTwentyPercent_IsNotAboveIt()
    {
        Count(20m, 20m, 20m, 20m, 20m).LargestIsAboveMaximum.ShouldBeFalse();

        var above = Count(200_000.4m, 199_999.9m, 199_999.9m, 199_999.9m, 199_999.9m);
        (above.UnitsOnIssue, above.LargestPercent, above.LargestIsAboveMaximum).ShouldBe((1_000_000m, 20.0000m, true));
    }

    /// <summary>R12: from exactly 5% on.</summary>
    [Test]
    public void TheLargeInvestors_HoldFivePercentOrMore()
    {
        var count = Count(90m, 5m, 4.9999m, 0.0001m);

        count.UnitsOnIssue.ShouldBe(100m);
        count.Large.Select(row => row.CustomerId).ShouldBe([101, 102]);
    }

    [Test]
    public void AFundWithNoUnitOnIssue_HasNoInvestor()
    {
        foreach (var count in new[] { Count(), Count(0m, 0m) })
        {
            (count.UnitsOnIssue, count.Count, count.LargestPercent, count.LargestIsAboveMaximum, count.Large.Count).ShouldBe((0m, 0, null, false, 0));
        }
    }
}
