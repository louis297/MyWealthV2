using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund income R11 to R15, R17, R18, R20 and R23 (docs/features/fund-income.md): each line from the row it reads, and the
/// record of a day from its lines, with the figures of §1.1.</summary>
public class FundIncomeLineTests
{
    private const int UsdAccount = 13;
    private const int NzdAccount = 12;
    private const int Acme = 81;
    private const int Globex = 82;
    private const int Koru = 83;
    private static readonly DateOnly Friday = new(2027, 10, 1);
    private static readonly DateOnly Thursday = Friday.AddDays(-1);

    private static StoredRate Rate(decimal rate, DateOnly day) => new(rate, day, "Frankfurter");

    private static FundIncomeRate UsdOn(DateOnly day, decimal? rate) => new("USD", rate is { } row ? Rate(row, day) : null, day);

    private static FundIncomeRate NzdOn(DateOnly day) => new("NZD", null, day);

    /// <summary>The stored valuation of the USD account with one holding, and its line of the fund valuation of the same day.</summary>
    private static (FundValuationLine Account, StoredValuation Valuation, StoredValuationLine Holding) Held(
        DateOnly day, decimal? value, StoredRate? rate, decimal cash = 0m, int tenantId = TenantId)
    {
        var line = value is { } worth
            ? new ValuationLine(Acme, 2_000m, 2_000m, ValuationLineStatus.Valued, new StoredPrice(worth / 2_000m, "USD", day, "Eodhd"), worth, null, worth)
            : new ValuationLine(Acme, 2_000m, 2_000m, ValuationLineStatus.NoPrice, null, null, null, null);
        var holdings = value ?? 0m;
        var valuation = StoredValuation.From(
            tenantId, UsdAccount,
            new AccountValuation(day, "USD", cash, [line], holdings, cash + holdings, value is not null, value is null ? 1 : 0), 21, Run);
        var account = FundValuationLine.ForAccount(valuation, FundValuationRules.Fold(cash + holdings, "USD", "NZD", 2, rate, day));
        return (account, valuation, valuation.Lines[0]);
    }

    private static FundIncomeLine? Holding(decimal? value, StoredRate? rate, FifTreatment treatment = FifTreatment.Attributing, decimal cash = 0m, DateOnly? day = null)
    {
        var (account, valuation, holding) = Held(day ?? Thursday, value, rate, cash);
        return FundIncomeLine.ForHolding(account, valuation, holding, treatment);
    }

    [Test]
    public void AHoldingUnderThePeriodicMethod_IsIncomeOnItsValueOfTheDayBefore_AtTheRateOfThatDay()
    {
        var line = Holding(150_000.00m, Rate(1.6500m, Thursday)).ShouldNotBeNull();

        (line.Kind, line.Status, line.Reason).ShouldBe((FundIncomeLineKind.Holding, FundIncomeLineStatus.Income, null));
        (line.TenantId, line.AccountId, line.InstrumentId, line.Treatment).ShouldBe((TenantId, UsdAccount, Acme, FifTreatment.Attributing));
        (line.Currency, line.SourceAmount, line.Quantity).ShouldBe(("USD", 150_000.00m, 2_000m));
        (line.FxRate, line.FxDate, line.FxSource).ShouldBe((1.6500m, Thursday, "Frankfurter"));
        (line.OpeningValue, line.FairDividendRate, line.Amount).ShouldBe((247_500.00m, 0.05m, 33.81147541m));
        line.StoredValuationLineId.ShouldNotBeNull();
        (line.CorporateActionEntitlementId, line.TransactionId, line.FundChargeAccrualId).ShouldBe((null, null, null));
        (line.ExDay, line.ImputationCredit, line.ForeignTax).ShouldBe((null, null, null));
    }

    /// <summary>R7: the divisor is of the tax year of the day of income, not of the day before: 31 March 2028 is in tax year 2028 with
    /// 366 days, and the income of 1 April is in 2029.</summary>
    [TestCase(30, 33.81147541)]
    [TestCase(31, 33.90410959)]
    public void TheDivisor_IsThatOfTheTaxYearOfTheDayOfIncome(int march, decimal amount)
    {
        var day = new DateOnly(2028, 3, march);
        Holding(150_000.00m, Rate(1.65m, day), day: day)!.Amount.ShouldBe(amount);
    }

    [TestCase(FifTreatment.NotForeign)]
    [TestCase(FifTreatment.ExemptAsxListed)]
    public void AHoldingThatIsNotUnderTheRules_HasNoLine(FifTreatment treatment) =>
        Holding(150_000m, Rate(1.65m, Thursday), treatment).ShouldBeNull();

    [TestCase(FifTreatment.ExemptOther)]
    [TestCase(FifTreatment.AttributingNoFdr)]
    public void AHoldingOfAKindWithNoRule_IsNotWorkedOut_AndShowsItsValue(FifTreatment treatment)
    {
        var line = Holding(150_000m, Rate(1.65m, Thursday), treatment).ShouldNotBeNull();

        (line.Status, line.Reason, line.Amount).ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment, null));
        (line.SourceAmount, line.OpeningValue, line.FairDividendRate, line.FxRate).ShouldBe((150_000m, 247_500m, null, 1.65m));
    }

    [Test]
    public void AHoldingWithNoStoredValue_IsNotValued()
    {
        var line = Holding(null, Rate(1.65m, Thursday), cash: 100m).ShouldNotBeNull();

        (line.Status, line.Reason).ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NotValued));
        (line.Quantity, line.SourceAmount, line.OpeningValue, line.Amount, line.FxRate).ShouldBe((2_000m, null, null, null, null));
        Holding(null, Rate(1.65m, Thursday), FifTreatment.ExemptOther, cash: 100m)!.Reason.ShouldBe(FundIncomeLineReason.Treatment);
    }

    [Test]
    public void AHoldingOfAnAccountThatWasNotCounted_HasNoRate()
    {
        foreach (var rate in new[] { null, Rate(1.65m, Thursday.AddDays(-5)) })
        {
            var line = Holding(150_000m, rate).ShouldNotBeNull();

            (line.Status, line.Reason, line.SourceAmount).ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NoRate, 150_000m));
            (line.OpeningValue, line.Amount, line.FxRate, line.FxDate, line.FxSource).ShouldBe((null, null, null, null, null));
        }
    }

    /// <summary>R11: the account is worth 0, so its line of the fund valuation is counted and names no rate row.</summary>
    [Test]
    public void AHoldingOfAnAccountWithATotalOfZero_HasNoRate_UnlessItIsWorthNothing()
    {
        Holding(150_000m, Rate(1.65m, Thursday), cash: -150_000m)!.Reason.ShouldBe(FundIncomeLineReason.NoRate);

        var worthless = Holding(0m, null)!;
        (worthless.Status, worthless.OpeningValue, worthless.Amount, worthless.FxRate).ShouldBe((FundIncomeLineStatus.Income, 0m, 0m, null));
    }

    [Test]
    public void AHoldingNobodyClassified_HasNoLineToStore()
    {
        Should.Throw<DomainException>(() => Holding(150_000m, Rate(1.65m, Thursday), FifTreatment.NotClassified));
        Should.Throw<DomainException>(() => Dividend(FifTreatment.NotClassified, NzdOn(Friday)));
        Should.Throw<DomainException>(() => FundIncomeLine.ForDisposal(Sale(), FifTreatment.NotClassified, UsdOn(Friday, 1.65m)));
    }

    [Test]
    public void AHoldingLine_ReadsTheValuationThatTheFundValuationNames()
    {
        var (account, _, _) = Held(Thursday, 150_000m, Rate(1.65m, Thursday));
        var (_, other, holding) = Held(Thursday, 150_000m, Rate(1.65m, Thursday), tenantId: 99);

        Should.Throw<DomainException>(() => FundIncomeLine.ForHolding(account, other, holding, FifTreatment.Attributing));
    }

    private static FundIncomeLine Dividend(
        FifTreatment treatment, FundIncomeRate rate, decimal gross = 3_000.00m, decimal credit = 1_050.00m, decimal foreignTax = 0m)
    {
        var action = CorporateAction.EnterDividend(
            TenantId, Koru, DividendTerms.Create(0.10m, DividendTaxSource.NewZealand, 0.035m, null, null), Friday, null, null, null);
        action.MakeEffective(new DateTimeOffset(2027, 10, 1, 12, 0, 0, TimeSpan.Zero));
        var entitlement = CorporateActionEntitlement.CreateDividend(
            TenantId, 5, NzdAccount, 30_000m, new DividendSourceAmounts(gross, credit, foreignTax), false, null, Run);
        return FundIncomeLine.ForDividend(entitlement, action, treatment, rate);
    }

    [TestCase(FifTreatment.NotForeign)]
    [TestCase(FifTreatment.ExemptAsxListed)]
    public void ADividendOfAShareOutsideTheRules_IsIncomeWithItsImputationCredit(FifTreatment treatment)
    {
        var line = Dividend(treatment, NzdOn(Friday));

        (line.Kind, line.Status, line.Reason, line.Treatment).ShouldBe((FundIncomeLineKind.Dividend, FundIncomeLineStatus.Income, null, treatment));
        (line.TenantId, line.AccountId, line.InstrumentId, line.ExDay).ShouldBe((TenantId, NzdAccount, Koru, Friday));
        (line.Currency, line.SourceAmount, line.FxRate, line.Amount).ShouldBe(("NZD", 4_050.00m, null, 4_050.00m));
        (line.ImputationCredit, line.ForeignTax).ShouldBe((1_050.00m, 0m));
        line.CorporateActionEntitlementId.ShouldNotBeNull();
        (line.StoredValuationLineId, line.TransactionId, line.FundChargeAccrualId, line.Quantity, line.OpeningValue).ShouldBe((null, null, null, null, null));
    }

    [Test]
    public void ADividendThatThePeriodicMethodCovers_IsNotIncome_AndItsForeignTaxIsFolded()
    {
        var line = Dividend(FifTreatment.Attributing, UsdOn(Friday, 1.6400m), gross: 1_440.00m, credit: 0m, foreignTax: 216.00m);

        (line.Status, line.Reason).ShouldBe((FundIncomeLineStatus.NotIncome, FundIncomeLineReason.FairDividendRateMethod));
        (line.Currency, line.SourceAmount, line.FxRate, line.FxDate, line.Amount).ShouldBe(("USD", 1_440.00m, 1.64m, Friday, 2_361.60m));
        (line.ImputationCredit, line.ForeignTax).ShouldBe((0m, 354.24m));
    }

    [Test]
    public void ADividendOfAKindWithNoRule_ShowsItsGross_AndADividendWithNoRateHasNoFoldedFigure()
    {
        var other = Dividend(FifTreatment.ExemptOther, UsdOn(Friday, 1.64m), gross: 1_440m, credit: 100m, foreignTax: 216m);
        (other.Status, other.Reason, other.SourceAmount, other.Amount, other.ForeignTax)
            .ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment, 1_440m, null, 354.24m));

        var stale = Dividend(FifTreatment.NotForeign, new FundIncomeRate("USD", Rate(1.64m, Friday.AddDays(-5)), Friday), gross: 1_440m, credit: 100m);
        (stale.Status, stale.Reason, stale.SourceAmount).ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NoRate, 1_540m));
        (stale.Amount, stale.ImputationCredit, stale.ForeignTax, stale.FxRate).ShouldBe((null, null, null, null));
    }

    private static Transaction Interest(string currency, decimal amount) => Transaction.PostBankInterest(
        TenantId, NzdAccount, currency, amount, new DateTimeOffset(2027, 10, 1, 2, 10, 0, TimeSpan.Zero),
        TransactionSource.BankFeed(Guid.NewGuid()), new BankReceipt(Friday, null, "Simulated Bank", null));

    [Test]
    public void InterestThatTheBankPaid_IsIncome()
    {
        var line = FundIncomeLine.ForInterest(Interest("NZD", 120.55m), NzdOn(Friday));

        (line.Kind, line.Status, line.Reason).ShouldBe((FundIncomeLineKind.Interest, FundIncomeLineStatus.Income, null));
        (line.TenantId, line.AccountId, line.InstrumentId, line.Treatment).ShouldBe((TenantId, NzdAccount, null, null));
        (line.Currency, line.SourceAmount, line.Amount).ShouldBe(("NZD", 120.55m, 120.55m));
        line.TransactionId.ShouldNotBeNull();

        var dollars = FundIncomeLine.ForInterest(Interest("USD", 10.05m), UsdOn(Friday, 1.6520m));
        (dollars.Currency, dollars.SourceAmount, dollars.FxRate, dollars.Amount).ShouldBe(("USD", 10.05m, 1.652m, 16.60m));
        var none = FundIncomeLine.ForInterest(Interest("USD", 10.05m), UsdOn(Friday, null));
        (none.Status, none.Reason, none.SourceAmount, none.Amount)
            .ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.NoRate, 10.05m, null));
    }

    /// <summary>The sale of 1,000 <c>GLOBEX.SIM</c> at 50.90 USD.</summary>
    private static Transaction Sale() => Transaction.PostSell(
        TenantId, UsdAccount, AccountType.Brokerage, "USD", Globex, 1_000m, Money.Create(50.90m, "USD"), 1m,
        new DateTimeOffset(2027, 10, 4, 15, 0, 0, TimeSpan.Zero), null, null, TransactionSource.Manual, 0m, 1_000m, 40_000m);

    [TestCase(FifTreatment.Attributing, FundIncomeLineReason.FairDividendRateMethod)]
    [TestCase(FifTreatment.NotForeign, FundIncomeLineReason.ExcludedShareProceeds)]
    [TestCase(FifTreatment.ExemptAsxListed, FundIncomeLineReason.ExcludedShareProceeds)]
    public void TheProceedsOfASale_AreNotIncome_ForTheReasonOfItsTreatment(FifTreatment treatment, FundIncomeLineReason reason)
    {
        var line = FundIncomeLine.ForDisposal(Sale(), treatment, UsdOn(Friday.AddDays(3), 1.6480m));

        (line.Kind, line.Status, line.Reason, line.Treatment).ShouldBe((FundIncomeLineKind.Disposal, FundIncomeLineStatus.NotIncome, reason, treatment));
        (line.TenantId, line.AccountId, line.InstrumentId).ShouldBe((TenantId, UsdAccount, Globex));
        (line.Currency, line.SourceAmount, line.Amount).ShouldBe(("USD", 50_900.00m, 83_883.20m));
        line.TransactionId.ShouldNotBeNull();
    }

    [Test]
    public void ASaleOfAKindWithNoRule_IsNotWorkedOut()
    {
        var line = FundIncomeLine.ForDisposal(Sale(), FifTreatment.AttributingNoFdr, UsdOn(Friday, 1.65m));

        (line.Status, line.Reason, line.SourceAmount, line.Amount)
            .ShouldBe((FundIncomeLineStatus.NotWorkedOut, FundIncomeLineReason.Treatment, 50_900m, null));
    }

    [Test]
    public void EachFundCharge_IsADeductionInFull_ToEightDecimals()
    {
        var valuation = FundChargeFixtures.Valuation(Friday, 1_098_572.00m);
        var fee = FundIncomeLine.ForCharge(FundChargeAccrual.ForManagementFee(valuation, FundChargeFixtures.Rate(), Run)!);
        var expense = FundIncomeLine.ForCharge(FundChargeAccrual.ForExpense(valuation, FundChargeFixtures.Expense(), Run));

        (fee.Kind, fee.Status, fee.Reason, fee.AccountId).ShouldBe((FundIncomeLineKind.ManagementFee, FundIncomeLineStatus.Deduction, null, null));
        (fee.TenantId, fee.Currency, fee.SourceAmount, fee.Amount).ShouldBe((TenantId, "NZD", 30.09786301m, 30.09786301m));
        fee.FundChargeAccrualId.ShouldNotBeNull();
        (expense.Kind, expense.Status, expense.Amount).ShouldBe((FundIncomeLineKind.Expense, FundIncomeLineStatus.Deduction, 20.00000000m));
    }

    private static List<FundIncomeLine> LinesOfFriday(FundValuation valuation) =>
    [
        Holding(150_000m, Rate(1.65m, Thursday))!, Holding(50_000m, Rate(1.65m, Thursday))!, Dividend(FifTreatment.NotForeign, NzdOn(Friday)),
        FundIncomeLine.ForInterest(Interest("NZD", 120.55m), NzdOn(Friday)),
        FundIncomeLine.ForCharge(FundChargeAccrual.ForManagementFee(valuation, FundChargeFixtures.Rate(), Run)!),
        FundIncomeLine.ForCharge(FundChargeAccrual.ForExpense(valuation, FundChargeFixtures.Expense(), Run))
    ];

    [Test]
    public void TheRecordOfADay_HasTheTotalsOfItsLines()
    {
        var valuation = FundChargeFixtures.Valuation(Friday, 1_098_572.00m);
        var lines = LinesOfFriday(valuation);

        var income = FundIncome.From(valuation, lines, 21, Run);

        (income.TenantId, income.ManagedFundId, income.Date, income.TaxYear, income.DaysInTaxYear).ShouldBe((TenantId, FundId, Friday, 2028, 366));
        (income.AssessableIncome, income.Deductions, income.NetAmount, income.TaxableAmount)
            .ShouldBe((4_215.63196721m, 50.09786301m, 4_165.53410420m, 4_165.53410420m));
        (income.NotIncomeAmount, income.ImputationCredits, income.ForeignTaxCredits).ShouldBe((0m, 1_050.00m, 0m));
        (income.Complete, income.IncompleteLines, income.ValuationRunId, income.WorkedOutAt).ShouldBe((true, 0, 21, Run));
        income.Lines.ShouldBe(lines);
    }

    [Test]
    public void ADayWithALineThatIsNotWorkedOut_IsNotComplete()
    {
        var valuation = FundChargeFixtures.Valuation(Friday, 1_098_572.00m);

        var income = FundIncome.From(valuation, [Holding(150_000m, null)!, .. LinesOfFriday(valuation)], 21, Run);

        (income.Complete, income.IncompleteLines, income.TaxableAmount).ShouldBe((false, 1, 4_165.53410420m));
    }

    [Test]
    public void ADayWithNoLine_IsARecordToo()
    {
        var income = FundIncome.From(FundChargeFixtures.Valuation(Friday, 0m), [], 21, Run);

        (income.Date, income.TaxableAmount, income.Complete, income.Lines.Count).ShouldBe((Friday, 0m, true, 0));
    }

    [Test]
    public void ALineOfAnotherTenant_IsRefused()
    {
        var (account, valuation, holding) = Held(Thursday, 150_000m, Rate(1.65m, Thursday), tenantId: 99);
        var foreign = FundIncomeLine.ForHolding(account, valuation, holding, FifTreatment.Attributing)!;

        Should.Throw<DomainException>(() => FundIncome.From(FundChargeFixtures.Valuation(Friday, 0m), [foreign], 21, Run));
    }
}
