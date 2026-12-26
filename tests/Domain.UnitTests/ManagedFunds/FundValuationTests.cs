using System.Reflection;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund valuation R8, R11, R13 and R14: the totals of a fund valuation from its lines, with the rows of the worked
/// example (§1.1), and the lines from the rows they read.</summary>
public class FundValuationTests
{
    private const int Tenant = 1;
    private const int NzdAccount = 11;
    private const int UsdAccount = 12;
    private const int Run = 21;
    private static readonly DateTimeOffset At = new(2027, 2, 5, 13, 0, 41, TimeSpan.Zero);

    private static readonly ManagedFund Fund = ManagedFund.Open(
        Tenant, "North Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2), new DateOnly(2027, 2, 1), null, null,
        new DateOnly(2026, 12, 25));

    private static DateOnly February(int day) => new(2027, 2, day);

    /// <summary>A stored valuation with all of its total in cash; an incomplete one has a holding with no price.</summary>
    private static StoredValuation Stored(DateOnly day, int accountId, string currency, decimal total, bool complete = true)
    {
        IReadOnlyList<ValuationLine> lines = complete
            ? []
            : [new ValuationLine(10, 100m, 100m, ValuationLineStatus.NoPrice, null, null, null, null)];
        return StoredValuation.From(
            Tenant, accountId, new AccountValuation(day, currency, total, lines, 0m, total, complete, lines.Count), Run, At);
    }

    private static CorporateActionEntitlement Entitlement(decimal gross = 1_440.00m, decimal foreignTax = 216.00m, decimal credit = 0m) =>
        CorporateActionEntitlement.CreateDividend(
            Tenant, 5, UsdAccount, 2_000m, new DividendSourceAmounts(gross, credit, foreignTax), false, null, At);

    private static FundLineFold Fold(decimal amount, string currency, StoredRate? rate, DateOnly day) =>
        FundValuationRules.Fold(amount, currency, "NZD", 2, rate, day);

    private static FundValuationLine Account(DateOnly day, int accountId, string currency, decimal total, StoredRate? rate, bool complete = true) =>
        FundValuationLine.ForAccount(Stored(day, accountId, currency, total, complete), Fold(total, currency, rate, day));

    private static FundValuationLine Dividend(DateOnly day, StoredRate? rate) =>
        FundValuationLine.ForDividend(Entitlement(), "USD", Fold(1_224.00m, "USD", rate, day));

    [TestCase(1, 1_000_000.00, 0.00, false, 0, 0, true, 1_000_000.00)]
    [TestCase(3, 606_000.00, 249_300.00, true, 1.6537, 3, true, 1_020_291.54)]
    [TestCase(6, 607_150.00, 250_120.00, true, 1.6490, 5, true, 1_021_616.26)]
    [TestCase(10, 606_480.00, 252_004.00, false, 1.6612, 10, true, 1_025_109.04)]
    [TestCase(11, 606_480.00, 240_950.00, false, 1.6612, 10, false, 1_006_746.14)]
    public void TheWorkedExample_AddsUpToTheCent(
        int dayOfMonth, decimal nzd, decimal usd, bool dividend, decimal rate, int rateDay, bool complete, decimal assets)
    {
        var day = February(dayOfMonth);
        var row = rate == 0m ? null : new StoredRate(rate, February(rateDay), "Frankfurter");
        List<FundValuationLine> lines =
            [Account(day, NzdAccount, "NZD", nzd, null), Account(day, UsdAccount, "USD", usd, row, complete)];
        if (dividend)
        {
            lines.Add(Dividend(day, row));
        }

        var valuation = FundValuation.From(Fund, day, lines, Run, At);

        (valuation.Assets, valuation.Liabilities, valuation.NetAssetValue).ShouldBe((assets, 0m, assets));
        (valuation.Complete, valuation.IncompleteLines).ShouldBe((complete, complete ? 0 : 1));
        (valuation.TenantId, valuation.Date, valuation.BaseCurrency, valuation.ValuationRunId, valuation.ValuedAt)
            .ShouldBe((Tenant, day, "NZD", Run, At));
        valuation.Lines.ShouldBe(lines);
        valuation.Lines.Where(line => line.Status == FundValuationLineStatus.Counted).Sum(line => line.Value).ShouldBe(assets);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ALineWithNoRate_OrAStaleOne_IsLeftOutOfTheTotals_AndMakesTheDayIncomplete(bool stale)
    {
        var day = February(3);
        var row = stale ? new StoredRate(1.6537m, day.AddDays(-5), "Frankfurter") : null;

        var valuation = FundValuation.From(
            Fund, day, [Account(day, NzdAccount, "NZD", 606_000.00m, null), Account(day, UsdAccount, "USD", 249_300.00m, row), Dividend(day, row)], Run, At);

        (valuation.Assets, valuation.NetAssetValue, valuation.Complete, valuation.IncompleteLines).ShouldBe((606_000.00m, 606_000.00m, false, 2));
        var line = valuation.Lines[1];
        (line.Status, line.Value, line.FxRate, line.FxDate, line.FxSource).ShouldBe(stale
            ? (FundValuationLineStatus.StaleRate, null, 1.6537m, day.AddDays(-5), "Frankfurter")
            : (FundValuationLineStatus.NoRate, null, null, null, null));
    }

    /// <summary>R14: a line that fails both is one line.</summary>
    [Test]
    public void AnIncompleteStoredValuationWithNoRate_IsOneIncompleteLine() =>
        FundValuation.From(Fund, February(3), [Account(February(3), UsdAccount, "USD", 10m, null, complete: false)], Run, At)
            .IncompleteLines.ShouldBe(1);

    [Test]
    public void ADayWithNoLine_IsZero_AndComplete()
    {
        var valuation = FundValuation.From(Fund, February(1), [], Run, At);

        (valuation.Assets, valuation.Liabilities, valuation.NetAssetValue, valuation.Complete, valuation.IncompleteLines, valuation.Lines.Count)
            .ShouldBe((0m, 0m, 0m, true, 0, 0));
    }

    [Test]
    public void AnAccountLine_IsTheTotalOfItsStoredValuation_AsStored()
    {
        var day = February(3);
        var stored = Stored(day, UsdAccount, "USD", 249_300.00m);
        typeof(StoredValuation).GetProperty(nameof(StoredValuation.Id), BindingFlags.Public | BindingFlags.Instance)!.SetValue(stored, 77L);

        var line = FundValuationLine.ForAccount(stored, Fold(249_300.00m, "USD", new StoredRate(1.6537m, day, "Frankfurter"), day));

        (line.Kind, line.Side, line.AccountId, line.StoredValuationId, line.CorporateActionEntitlementId, line.Currency, line.Amount)
            .ShouldBe((FundValuationLineKind.Account, FundValuationLineSide.Asset, UsdAccount, 77L, null, "USD", 249_300.00m));
        (line.Status, line.FxRate, line.FxDate, line.FxSource, line.Value)
            .ShouldBe((FundValuationLineStatus.Counted, 1.6537m, day, "Frankfurter", 412_267.41m));
    }

    /// <summary>R11: the gross less the foreign tax; the imputation credit is not money to come.</summary>
    [Test]
    public void ADividendLine_IsTheGrossLessTheForeignTax_WithNoImputationCredit()
    {
        var day = February(3);
        var entitlement = Entitlement(credit: 560.00m);
        typeof(CorporateActionEntitlement).GetProperty(nameof(CorporateActionEntitlement.Id))!.SetValue(entitlement, 88L);

        FundValuationRules.DividendAmount(entitlement).ShouldBe(1_224.00m);
        var line = FundValuationLine.ForDividend(entitlement, "USD", Fold(1_224.00m, "USD", new StoredRate(1.6537m, day, "Frankfurter"), day));

        (line.Kind, line.Side, line.AccountId, line.StoredValuationId, line.CorporateActionEntitlementId, line.Currency, line.Amount, line.Value)
            .ShouldBe((FundValuationLineKind.DividendReceivable, FundValuationLineSide.Asset, UsdAccount, null, 88L, "USD", 1_224.00m, 2_024.13m));
    }

    [Test]
    public void AnEntitlementThatIsNoDividend_HasNoAmount() =>
        Should.Throw<DomainException>(() => FundValuationRules.DividendAmount(CorporateActionEntitlement.Create(Tenant, 5, UsdAccount)));

    /// <summary>Fund-charges R13: what the charges of the day are worked out on, before their own lines exist.</summary>
    [Test]
    public void TheAssetsOfLines_AreTheCountedAssets_WithNoLiabilityTakenOff()
    {
        var day = February(3);
        List<FundValuationLine> lines =
        [
            Account(day, NzdAccount, "NZD", 606_000.00m, null),
            Account(day, UsdAccount, "USD", 249_300.00m, null),
            FundValuationLine.ForManagementFee(Fund, 59.97m)!
        ];

        FundValuation.AssetsOf(lines).ShouldBe(606_000.00m);
        FundValuation.AssetsOf(lines).ShouldBe(FundValuation.From(Fund, day, lines, Run, At).Assets);
        FundValuation.AssetsOf([]).ShouldBe(0m);
    }

    /// <summary>Fund-charges R18, R19 and the row of 04-02 of its §1.1: two liabilities in the base currency, on no
    /// account.</summary>
    [Test]
    public void TheChargesPayable_AreLiabilities_OnNoAccount_AndLowerTheNetAssetValue()
    {
        var day = new DateOnly(2027, 4, 2);
        var expense = FundChargeFixtures.Expense(fund: Fund);
        var fee = FundValuationLine.ForManagementFee(Fund, 59.97m)!;
        var cost = FundValuationLine.ForExpense(expense, 660.00m)!;

        var valuation = FundValuation.From(Fund, day, [Account(day, NzdAccount, "NZD", 1_094_069.76m, null), fee, cost], Run, At);

        (valuation.Assets, valuation.Liabilities, valuation.NetAssetValue, valuation.Complete).ShouldBe((1_094_069.76m, 719.97m, 1_093_349.79m, true));
        (fee.Kind, fee.Side, fee.AccountId, fee.FundExpenseId).ShouldBe((FundValuationLineKind.ManagementFeePayable, FundValuationLineSide.Liability, null, null));
        (cost.Kind, cost.Side, cost.AccountId, cost.FundExpenseId)
            .ShouldBe((FundValuationLineKind.ExpensePayable, FundValuationLineSide.Liability, null, expense.Id));
        new[] { fee, cost }.Select(line => (line.TenantId, line.Currency, line.Amount, line.Value, line.Status, line.FxRate)).ShouldBe(
        [
            (Tenant, "NZD", 59.97m, 59.97m, FundValuationLineStatus.Counted, null),
            (Tenant, "NZD", 660.00m, 660.00m, FundValuationLineStatus.Counted, null)
        ]);
    }

    [Test]
    public void AChargeWithNothingPayable_HasNoLine_AndOneBelowZeroIsRefused()
    {
        FundValuationLine.ForManagementFee(Fund, 0m).ShouldBeNull();
        FundValuationLine.ForExpense(FundChargeFixtures.Expense(fund: Fund), 0m).ShouldBeNull();
        Should.Throw<DomainException>(() => FundValuationLine.ForManagementFee(Fund, -0.01m));
        Should.Throw<DomainException>(() => FundValuationLine.ForExpense(FundChargeFixtures.Expense(fund: Fund), -0.01m));
    }

    [Test]
    public void ALineBelowZero_OrOfAnotherTenant_IsRefused()
    {
        var day = February(3);
        Should.Throw<DomainException>(() => Account(day, NzdAccount, "NZD", -1m, null));

        var theirs = ManagedFund.Open(
            2, "South Fund", Currency.Create("NZD", "New Zealand Dollar", 2), day, null, null, new DateOnly(2026, 12, 25));
        Should.Throw<DomainException>(() => FundValuation.From(theirs, day, [Account(day, NzdAccount, "NZD", 1m, null)], Run, At));
    }

    /// <summary>R20: no member changes a fund valuation or a line.</summary>
    [TestCase(typeof(FundValuation))]
    [TestCase(typeof(FundValuationLine))]
    public void NothingChangesOne(Type type)
    {
        type.GetProperties().ShouldAllBe(property => property.SetMethod == null || !property.SetMethod.IsPublic);
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(method => !method.IsSpecialName).ShouldBeEmpty();
    }
}
