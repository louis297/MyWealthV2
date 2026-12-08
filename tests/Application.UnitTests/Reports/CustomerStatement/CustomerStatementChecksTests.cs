using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustomerStatement.StatementFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>Customer-statement R11: the three checks the generator makes before it writes a file.</summary>
public class CustomerStatementChecksTests
{
    [Test]
    public void TheWorkedExample_AddsUp() =>
        Build().CheckFailure.ShouldBeNull();

    [Test]
    public void SixLinesThatDoNotAddUp_FailTheCheck()
    {
        var read = PerformanceReportFixture.Example;
        var wrong = read with
        {
            Return = read.Return! with { Amounts = read.Return.Amounts with { GainBeforeAdvisoryFees = 1_526.70m } }
        };

        Build(wrong).CheckFailure.ShouldBe("The figures of this statement do not add up: the value of the period.");
    }

    [Test]
    public void CashEntriesThatDoNotReachTheClosingBalance_FailTheCheck()
    {
        var closing = EverydayClosing with { Cash = 17_952.26m };

        Build(sources: Sources(accounts: [Everyday(closing), UsShares()])).CheckFailure
            .ShouldBe("The figures of this statement do not add up: the cash of Everyday.");
    }

    [Test]
    public void SecurityEntriesThatDoNotReachTheClosingQuantity_FailTheCheck()
    {
        var closing = UsSharesClosing with { Lines = [UsSharesClosing.Lines[0] with { LedgerQuantity = 49m }] };

        Build(sources: Sources(accounts: [Everyday(), UsShares(closing)])).CheckFailure
            .ShouldBe("The figures of this statement do not add up: the quantity of BBB on US shares.");
    }

    [Test]
    public void ASaleOfEveryShare_EndsAtNoLine_AndAddsUp()
    {
        var sale = Transaction(Guid.NewGuid(), Jul(3), "Sell", [Cash(U1, "US shares", "Principal", 7_800.00m, "USD")],
            [Security(U1, "US shares", Bbb, "BBB", "Beta Inc", -50m)]);
        var closing = UsSharesClosing with { Cash = 12_145.76m, HoldingsValue = 0m, Lines = [] };

        Build(sources: Sources(accounts: [Everyday(), UsShares(closing)], transactions: [.. Ledger, sale])).CheckFailure.ShouldBeNull();
    }

    [Test]
    public void TwoChecksThatFail_AreBothNamed()
    {
        var everyday = EverydayClosing with { Cash = 1.00m };
        var usShares = UsSharesClosing with { Cash = 2.00m };

        Build(sources: Sources(accounts: [Everyday(everyday), UsShares(usShares)])).CheckFailure
            .ShouldBe("The figures of this statement do not add up: the cash of Everyday; the cash of US shares.");
    }

    [Test]
    public void AStoredValuationThatIsMissing_LeavesItsAccountOutOfTheChecks()
    {
        var missingClosing = Everyday() with { Closing = null };
        var missingOpening = UsShares(UsSharesClosing with { Cash = 1.00m }) with { OpeningDay = Jun(16), Opening = null };

        Build(sources: Sources(accounts: [missingClosing, missingOpening])).CheckFailure.ShouldBeNull();
    }
}
