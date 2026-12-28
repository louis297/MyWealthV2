using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund units R13 to R16 and R18 (docs/features/fund-units.md): a line of the unit register, the units on issue and
/// the Accounts whose units differ from what they hold.</summary>
public class UnitRegisterTests
{
    private static readonly DateOnly Start = new(2027, 2, 1);
    private static readonly DateTimeOffset At = new(2027, 2, 3, 13, 0, 0, TimeSpan.Zero);
    private static readonly Currency Nzd = Currency.Create("NZD", "New Zealand Dollar", 2);

    private static readonly UnitRegisterSource Applied = new(UnitRegisterLineReason.Application, 401, 501);
    private static readonly UnitRegisterSource Redeemed = new(UnitRegisterLineReason.Redemption, 402, 502);

    private readonly List<UnitRegisterLine> _lines = [];
    private readonly ManagedFund _fund = Fund();

    private static ManagedFund Fund()
    {
        var fund = ManagedFund.Open(7, "North Balanced Fund", Nzd, Start, null, null, new DateOnly(2027, 1, 20));
        fund.Id = 3;
        fund.SetUpUnit(1m, 4);
        return fund;
    }

    private static Account AccountOf(int id, CustodyMode custody = CustodyMode.Custodial, int tenantId = 7)
    {
        var account = Account.Create(
            tenantId, 90 + id, $"Account {id}", AccountType.Brokerage, custody, Nzd,
            custody == CustodyMode.Custodial ? Reference() : null);
        account.Id = id;
        return account;
    }

    private static DepositReference Reference() => DepositReference.Generate(new FirstSymbol());

    private UnitRegisterLine Issue(int account, DateOnly date, decimal units, DateOnly? priced = null) =>
        Add(UnitRegisterLine.Issue(_fund, AccountOf(account), date, units, Settings(), priced, LinesOf(account), Applied, At));

    private UnitRegisterLine Cancel(int account, DateOnly date, decimal units, DateOnly? priced = null) =>
        Add(UnitRegisterLine.Cancel(_fund, AccountOf(account), date, units, Settings(), priced, LinesOf(account), Redeemed, At));

    private UnitPricingSettings Settings(int unitDecimals = 4) =>
        UnitPricingSettings.First(_fund, UnitPricingTerms.Starting with { UnitDecimals = unitDecimals });

    private List<UnitRegisterLine> LinesOf(int account) => _lines.Where(line => line.AccountId == account).ToList();

    private UnitRegisterLine Add(UnitRegisterLine line)
    {
        _lines.Add(line);
        return line;
    }

    [SetUp]
    public void Clear() => _lines.Clear();

    /// <summary>Fund-tax R8: six weeks run from the day an Account last came from 0 units to some.</summary>
    [Test]
    public void AnAccount_IsAUnitHolderSinceItsUnitsLastCameFrom0()
    {
        UnitRegister.BecameHolderOn([]).ShouldBeNull();
        Issue(1, Start, 100m);
        Issue(1, Start.AddDays(3), 50m);
        Cancel(1, Start.AddDays(4), 60m);
        UnitRegister.BecameHolderOn(_lines).ShouldBe(Start);

        Cancel(1, Start.AddDays(5), 90m);
        UnitRegister.BecameHolderOn(_lines).ShouldBeNull();
        Issue(1, Start.AddDays(9), 10m);
        Issue(1, Start.AddDays(12), 10m);
        UnitRegister.BecameHolderOn(_lines.AsEnumerable().Reverse()).ShouldBe(Start.AddDays(9));
    }

    [Test]
    public void ALine_NamesTheFundTheAccountTheDayAndTheUnits()
    {
        var issue = Issue(1, Start, 40_000.0000m);

        (issue.TenantId, issue.ManagedFundId, issue.AccountId, issue.Date, issue.Kind, issue.Units, issue.SignedUnits, issue.RecordedAt)
            .ShouldBe((7, 3, 1, Start, UnitRegisterLineKind.Issue, 40_000m, 40_000m, At));
        issue.PublicId.ShouldNotBe(Guid.Empty);

        var cancellation = Cancel(1, Start.AddDays(1), 250.5m);
        (cancellation.Kind, cancellation.Units, cancellation.SignedUnits).ShouldBe((UnitRegisterLineKind.Cancellation, 250.5m, -250.5m));
    }

    /// <summary>Fund-dealing R19: the reason, the instruction and the Transaction that moved the units.</summary>
    [Test]
    public void ALine_NamesWhatMovedItsUnits()
    {
        var issue = Issue(1, Start, 10m);
        var cancellation = Cancel(1, Start, 4m);

        (issue.Reason, issue.DealingInstructionId, issue.TransactionId).ShouldBe((UnitRegisterLineReason.Application, 401, 501));
        (cancellation.Reason, cancellation.DealingInstructionId, cancellation.TransactionId)
            .ShouldBe((UnitRegisterLineReason.Redemption, 402, 502));
    }

    /// <summary>Fund-dealing R19: an application issues and a redemption cancels, and each names its instruction.</summary>
    [Test]
    public void ALine_WhoseSourceDoesNotFit_IsRefused()
    {
        Issue(1, Start, 10m);

        foreach (var source in new[] { Redeemed, Applied with { DealingInstructionId = null }, Applied with { TransactionId = 0 } })
        {
            Should.Throw<DomainException>(
                () => UnitRegisterLine.Issue(_fund, AccountOf(1), Start, 1m, Settings(), null, LinesOf(1), source, At), source.ToString());
        }

        foreach (var source in new[] { Applied, Redeemed with { DealingInstructionId = null } })
        {
            Should.Throw<DomainException>(
                () => UnitRegisterLine.Cancel(_fund, AccountOf(1), Start, 1m, Settings(), null, LinesOf(1), source, At), source.ToString());
        }
    }

    /// <summary>R14: the figure at the end of a day, of each Account and of the fund.</summary>
    [Test]
    public void TheUnits_AreThoseOfTheLinesUpToTheDay()
    {
        Issue(1, Start, 100m);
        Issue(2, Start.AddDays(1), 50.1234m);
        Cancel(1, Start.AddDays(2), 30m);

        UnitRegister.OnIssue(_lines, Start.AddDays(-1)).ShouldBe(0m);
        UnitRegister.UnitsOn(_lines, Start.AddDays(-1)).ShouldBeEmpty();
        UnitRegister.OnIssue(_lines, Start).ShouldBe(100m);
        UnitRegister.UnitsOn(_lines, Start.AddDays(1)).ShouldBe(new Dictionary<int, decimal> { [1] = 100m, [2] = 50.1234m }, ignoreOrder: true);
        UnitRegister.OnIssue(_lines, Start.AddDays(1)).ShouldBe(150.1234m);
        UnitRegister.OnIssue(_lines, Start.AddDays(2)).ShouldBe(120.1234m);
        UnitRegister.OnIssue(_lines).ShouldBe(120.1234m);
    }

    /// <summary>§1.1: 25 lines of 40,000 units dated 1 February are on issue from the end of that day.</summary>
    [Test]
    public void TheRegisterOfTheExample()
    {
        for (var account = 1; account <= 25; account++)
        {
            Issue(account, Start, 40_000.0000m);
        }

        UnitRegister.OnIssue(_lines, Start.AddDays(-1)).ShouldBe(0m);
        UnitRegister.OnIssue(_lines, Start).ShouldBe(1_000_000m);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(1.00001)]
    public void Units_AreAboveZero_WithTheDecimalsOfTheDay(decimal units)
    {
        Issue(1, Start, 10m);

        Should.Throw<DomainException>(() => Issue(1, Start, units));
        Should.Throw<DomainException>(() => Cancel(1, Start, units));
        Should.Throw<DomainException>(() => UnitRegisterLine.Issue(_fund, AccountOf(1), Start, 1.5m, Settings(unitDecimals: 0), null, [], Applied, At));
    }

    /// <summary>R15: not only the units at the end, but those at the end of any day.</summary>
    [Test]
    public void ACancellation_NeverTakesAnAccountBelowZero_OnAnyDay()
    {
        Issue(1, Start, 100m);
        Issue(2, Start, 500m);
        Should.Throw<DomainException>(() => Cancel(1, Start, 100.0001m));

        Cancel(1, Start.AddDays(5), 80m);
        Should.Throw<DomainException>(() => Cancel(1, Start.AddDays(2), 21m));
        Should.Throw<DomainException>(() => Cancel(1, Start.AddDays(-1), 1m));

        Cancel(1, Start.AddDays(2), 20m);
        UnitRegister.UnitsOn(_lines)[1].ShouldBe(0m);

        // An issue that comes later does not cover a cancellation before it.
        Issue(1, Start.AddDays(9), 70m);
        Should.Throw<DomainException>(() => Cancel(1, Start.AddDays(8), 1m));
        Should.NotThrow(() => Cancel(1, Start.AddDays(9), 70m));
    }

    /// <summary>R15: the units that a stored price was divided by never change afterwards.</summary>
    [Test]
    public void ALine_IsNotDatedBeforeTheLatestPricedDay_OrTheFirstDayToPrice()
    {
        Should.Throw<DomainException>(() => Issue(1, Start.AddDays(-1), 10m));
        Should.NotThrow(() => Issue(1, Start, 10m));

        var priced = Start.AddDays(4);
        Should.Throw<DomainException>(() => Issue(1, priced.AddDays(-1), 10m, priced));
        Should.Throw<DomainException>(() => Cancel(1, priced.AddDays(-1), 10m, priced));
        Should.NotThrow(() => Issue(1, priced, 10m, priced));
        Should.NotThrow(() => Cancel(1, priced, 10m, priced));
    }

    /// <summary>R16: a Custodial account of a Customer of the fund's Tenant, and nothing else.</summary>
    [Test]
    public void ALine_NamesACustodialAccountOfACustomer_OfTheSameTenant()
    {
        var ofTheFund = Account.CreateForFund(7, 3, "North Balanced Fund NZD", Nzd, Reference());

        foreach (var account in new[] { AccountOf(1, CustodyMode.External), AccountOf(1, tenantId: 8), ofTheFund })
        {
            Should.Throw<DomainException>(() => UnitRegisterLine.Issue(_fund, account, Start, 10m, Settings(), null, [], Applied, At));
        }
    }

    [Test]
    public void ALine_NeedsAFundWithAUnit()
    {
        var fund = ManagedFund.Open(7, "South Fund", Nzd, Start, null, null, new DateOnly(2027, 1, 20));

        Should.Throw<DomainException>(() => UnitRegisterLine.Issue(fund, AccountOf(1), Start, 10m, Settings(), null, [], Applied, At));
    }

    /// <summary>R18: both sides are compared, so an Account on one side only is a difference too.</summary>
    [Test]
    public void ADifference_IsAnAccountWhoseUnitsAreNotWhatItHolds()
    {
        var register = new Dictionary<int, decimal> { [1] = 100m, [2] = 50m, [3] = 10m, [6] = 0m };
        var holdings = new Dictionary<int, decimal> { [1] = 100.0000m, [2] = 49.5m, [4] = 7m, [5] = 0m };

        var differences = UnitRegister.Differences(register, holdings);

        differences.ShouldBe([new(2, 50m, 49.5m), new(3, 10m, 0m), new(4, 0m, 7m)]);
        differences.Select(row => row.Difference).ShouldBe([-0.5m, -10m, 7m]);
        UnitRegister.Differences(new Dictionary<int, decimal>(), new Dictionary<int, decimal>()).ShouldBeEmpty();
    }

    private sealed class FirstSymbol : IRandomSymbols
    {
        public int Next(int maxExclusive) => 0;
    }
}
