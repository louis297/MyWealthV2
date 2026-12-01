using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R13–R16: an accrual row copies the stored valuation it read and works the fee out on
/// its total.</summary>
public class AdvisoryFeeAccrualTests
{
    private static readonly Currency Nzd = Currency.Create("NZD", "New Zealand Dollar", 2);
    private static readonly DateOnly Day = new(2027, 2, 10);
    private static readonly DateTimeOffset At = new(2027, 2, 12, 13, 30, 1, TimeSpan.Zero);

    internal static Account Custodial(int tenantId = 1, Currency? currency = null) =>
        Account.Create(tenantId, 2, "Managed", AccountType.Brokerage, CustodyMode.Custodial, currency ?? Nzd, Reference());

    internal static DepositReference Reference() =>
        DepositReference.TryParse("K7M3Q9PXB", out var reference) ? reference : throw new InvalidOperationException();

    private static AdvisoryFeeSchedule S2(int tenantId = 1, DateOnly? from = null) =>
        AdvisoryFeeSchedule.Create(tenantId, Nzd, from ?? new DateOnly(2027, 2, 8), AdvisoryFeeScheduleTests.S2, new DateOnly(2027, 2, 1));

    /// <summary>A complete day of cash alone.</summary>
    private static StoredValuation Cash(decimal cash, DateOnly? day = null, int tenantId = 1, string currency = "NZD") =>
        StoredValuation.From(tenantId, 0, new AccountValuation(day ?? Day, currency, cash, [], 0m, cash, true, 0), 9, At);

    /// <summary>An incomplete day: the cash, and a stale holding left out of the total.</summary>
    private static StoredValuation Incomplete(decimal cash) =>
        StoredValuation.From(1, 0,
            new AccountValuation(Day, "NZD", cash,
                [new ValuationLine(5, 1_000m, 1_000m, ValuationLineStatus.StalePrice, null, null, null, null)], 0m, cash, false, 1),
            9, At);

    [Test]
    public void From_ACompleteDay_CopiesTheValuation_TheScheduleAndTheRun()
    {
        var account = Custodial();
        var valuation = Cash(1_068_800m);

        var accrual = AdvisoryFeeAccrual.From(account, valuation, S2(), 7, At)!;

        accrual.ShouldSatisfyAllConditions(
            row => row.TenantId.ShouldBe(1),
            row => row.AccountId.ShouldBe(account.Id),
            row => row.Date.ShouldBe(Day),
            row => row.StoredValuationId.ShouldBe(valuation.Id),
            row => row.Value.ShouldBe(1_068_800m),
            row => row.Complete.ShouldBeTrue(),
            row => row.EffectiveRatePercent.ShouldBe(0.7807m),
            row => row.Amount.ShouldBe(22.86027397m),
            row => row.AdvisoryFeeRunId.ShouldBe(7),
            row => row.AccruedAt.ShouldBe(At));
    }

    /// <summary>R15: an incomplete day is accrued on its stored total, and marked.</summary>
    [Test]
    public void From_AnIncompleteDay_AccruesTheStoredTotal_AndKeepsTheMark()
    {
        var accrual = AdvisoryFeeAccrual.From(Custodial(), Incomplete(648_800m), S2(), 7, At)!;

        accrual.Value.ShouldBe(648_800m);
        accrual.Complete.ShouldBeFalse();
        accrual.Amount.ShouldBe(15.18246575m);
        accrual.EffectiveRatePercent.ShouldBe(0.8541m);
    }

    /// <summary>R14: an accrual of 0 stores no row.</summary>
    [Test]
    public void From_AZeroTotal_OrAZeroRate_IsNone()
    {
        AdvisoryFeeAccrual.From(Custodial(), Cash(0m), S2(), 7, At).ShouldBeNull();

        var zero = AdvisoryFeeSchedule.Create(1, Nzd, new DateOnly(2027, 2, 8), [new(0m, 0m)], new DateOnly(2027, 2, 1));
        AdvisoryFeeAccrual.From(Custodial(), Cash(600_000m), zero, 7, At).ShouldBeNull();
    }

    [Test]
    public void From_AnExternalAccount_IsRefused()
    {
        var external = Account.Create(1, 2, "Bank", AccountType.Bank, CustodyMode.External, Nzd, null);

        Should.Throw<DomainException>(() => AdvisoryFeeAccrual.From(external, Cash(600_000m), S2(), 7, At));
    }

    [Test]
    public void From_AScheduleOfAnotherTenant_Currency_OrALaterFirstDay_IsRefused()
    {
        var account = Custodial();
        var usd = AdvisoryFeeSchedule.Create(1, Currency.Create("USD", "US Dollar", 2), new DateOnly(2027, 2, 8),
            AdvisoryFeeScheduleTests.S2, new DateOnly(2027, 2, 1));

        Should.Throw<DomainException>(() => AdvisoryFeeAccrual.From(account, Cash(600_000m), S2(tenantId: 2), 7, At));
        Should.Throw<DomainException>(() => AdvisoryFeeAccrual.From(account, Cash(600_000m), usd, 7, At));
        Should.Throw<DomainException>(
            () => AdvisoryFeeAccrual.From(account, Cash(600_000m), S2(from: Day.AddDays(1)), 7, At));
    }

    [Test]
    public void From_AValuationOfAnotherTenantOrCurrency_IsRefused()
    {
        var account = Custodial();

        Should.Throw<DomainException>(() => AdvisoryFeeAccrual.From(account, Cash(600_000m, tenantId: 2), S2(), 7, At));
        Should.Throw<DomainException>(() => AdvisoryFeeAccrual.From(account, Cash(600_000m, currency: "USD"), S2(), 7, At));
    }
}
