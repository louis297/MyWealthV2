using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R4, R5, R9, R22: a charge is the rounded sum of its accrual rows, written once;
/// what was collected and waived only rises, and never past the amount.</summary>
public class AdvisoryFeeChargeTests
{
    private static readonly Currency Nzd = Currency.Create("NZD", "New Zealand Dollar", 2);
    private static readonly DateTimeOffset At = new(2027, 5, 2, 13, 30, 1, TimeSpan.Zero);

    private static AdvisoryFeeSchedule S1(int tenantId = 1) =>
        AdvisoryFeeSchedule.Create(tenantId, Nzd, new DateOnly(2027, 4, 1), AdvisoryFeeScheduleTests.S1, new DateOnly(2027, 3, 1));

    /// <summary>One accrual row of <paramref name="account"/> for each day from <paramref name="first"/>, the
    /// <paramref name="count"/> days stored with <paramref name="total"/>.</summary>
    private static IEnumerable<AdvisoryFeeAccrual> Rows(Account account, DateOnly first, int count, decimal total)
    {
        var schedule = S1(account.TenantId);
        for (var day = first; day < first.AddDays(count); day = day.AddDays(1))
        {
            var valuation = StoredValuation.From(account.TenantId, account.Id,
                new AccountValuation(day, "NZD", total, [], 0m, total, true, 0), 9, At);
            yield return AdvisoryFeeAccrual.From(account, valuation, schedule, 7, At)!;
        }
    }

    private static Account Custodial(int tenantId = 1) => AdvisoryFeeAccrualTests.Custodial(tenantId, Nzd);

    private static AdvisoryFeeCharge A1(Account account) =>
        AdvisoryFeeCharge.Bill(account, Rows(account, new DateOnly(2027, 4, 1), 30, 800_000m).ToList(), 3, 2, At)!;

    [Test]
    public void Bill_A1_IsTheRoundedSumOfApril()
    {
        var account = Custodial();

        var charge = A1(account);

        charge.ShouldSatisfyAllConditions(
            item => item.PublicId.ShouldNotBe(Guid.Empty),
            item => item.TenantId.ShouldBe(1),
            item => item.AccountId.ShouldBe(account.Id),
            item => item.AdvisoryFeeRunId.ShouldBe(3),
            item => item.Currency.ShouldBe("NZD"),
            item => item.PeriodFrom.ShouldBe(new DateOnly(2027, 4, 1)),
            item => item.PeriodTo.ShouldBe(new DateOnly(2027, 4, 30)),
            item => item.Days.ShouldBe(30),
            item => item.AverageValue.ShouldBe(800_000.0000m),
            item => item.AccruedAmount.ShouldBe(595.89041100m),
            item => item.Amount.ShouldBe(595.89m),
            item => item.CollectedAmount.ShouldBe(0m),
            item => item.WaivedAmount.ShouldBe(0m),
            item => item.Unpaid.ShouldBe(595.89m),
            item => item.ChargedAt.ShouldBe(At));
    }

    /// <summary>§1.1 A2: May with four stored totals; rounding takes more than was accrued, and nothing is carried.</summary>
    [Test]
    public void Bill_A2_HasTheAverageValueOfMay()
    {
        var account = Custodial();
        var rows = Rows(account, new DateOnly(2027, 5, 1), 1, 800_000m)
            .Concat(Rows(account, new DateOnly(2027, 5, 2), 3, 799_600m))
            .Concat(Rows(account, new DateOnly(2027, 5, 5), 1, 800_600m))
            .Concat(Rows(account, new DateOnly(2027, 5, 6), 26, 800_404.11m))
            .ToList();

        var charge = AdvisoryFeeCharge.Bill(account, rows, 3, 2, At)!;

        charge.Days.ShouldBe(31);
        charge.AccruedAmount.ShouldBe(615.95699031m);
        charge.Amount.ShouldBe(615.96m);
        charge.AverageValue.ShouldBe(800_319.5761m);
        charge.PeriodFrom.ShouldBe(new DateOnly(2027, 5, 1));
        charge.PeriodTo.ShouldBe(new DateOnly(2027, 5, 31));
    }

    /// <summary>§1.1 C1: two months in one charge.</summary>
    [Test]
    public void Bill_C1_TakesTwoMonthsTogether()
    {
        var account = Custodial();

        var charge = AdvisoryFeeCharge.Bill(account, Rows(account, new DateOnly(2027, 4, 1), 61, 100_000m).ToList(), 3, 2, At)!;

        (charge.PeriodFrom, charge.PeriodTo, charge.Days).ShouldBe((new DateOnly(2027, 4, 1), new DateOnly(2027, 5, 31), 61));
        charge.AccruedAmount.ShouldBe(167.12328783m);
        charge.Amount.ShouldBe(167.12m);
        charge.AverageValue.ShouldBe(100_000m);
    }

    /// <summary>§1.1 D: an amount that rounds to nothing writes no charge (R4).</summary>
    [Test]
    public void Bill_D_RoundsToNothing_AndIsNone()
    {
        var account = Custodial();

        AdvisoryFeeCharge.Bill(account, Rows(account, new DateOnly(2027, 4, 1), 30, 1m).ToList(), 3, 2, At).ShouldBeNull();
        AdvisoryFeeCharge.Bill(account, Rows(account, new DateOnly(2027, 4, 1), 61, 1m).ToList(), 3, 2, At).ShouldBeNull();
    }

    [Test]
    public void Bill_NoRow_IsNone()
    {
        AdvisoryFeeCharge.Bill(Custodial(), [], 3, 2, At).ShouldBeNull();
    }

    [Test]
    public void Bill_ARowOfAnotherAccount_ABilledRow_OrAnExternalAccount_IsRefused()
    {
        var account = Custodial();
        var other = Custodial(tenantId: 2);
        var rows = Rows(account, new DateOnly(2027, 4, 1), 2, 800_000m).ToList();

        Should.Throw<DomainException>(() => AdvisoryFeeCharge.Bill(other, rows, 3, 2, At));

        var external = Account.Create(1, 2, "Bank", AccountType.Bank, CustodyMode.External, Nzd, null);
        Should.Throw<DomainException>(() => AdvisoryFeeCharge.Bill(external, rows, 3, 2, At));

        var charge = AdvisoryFeeCharge.Bill(account, rows, 3, 2, At)!;
        rows[0].MarkBilled(charge);
        Should.Throw<DomainException>(() => AdvisoryFeeCharge.Bill(account, rows, 3, 2, At));
    }

    [Test]
    public void MarkBilled_StampsTheRowOnce()
    {
        var account = Custodial();
        var rows = Rows(account, new DateOnly(2027, 4, 1), 30, 800_000m).ToList();
        var charge = AdvisoryFeeCharge.Bill(account, rows, 3, 2, At)!;

        rows[0].MarkBilled(charge);

        rows[0].AdvisoryFeeChargeId.ShouldBe(charge.Id);
        Should.Throw<DomainException>(() => rows[0].MarkBilled(charge));
    }

    [Test]
    public void MarkBilled_AChargeOfAnotherAccountOrPeriod_IsRefused()
    {
        var account = Custodial();
        var april = Rows(account, new DateOnly(2027, 4, 1), 30, 800_000m).ToList();
        var may = Rows(account, new DateOnly(2027, 5, 1), 1, 800_000m).Single();
        var charge = AdvisoryFeeCharge.Bill(account, april, 3, 2, At)!;

        Should.Throw<DomainException>(() => may.MarkBilled(charge));

        var other = Custodial(tenantId: 2);
        var otherRow = Rows(other, new DateOnly(2027, 4, 1), 1, 800_000m).Single();
        Should.Throw<DomainException>(() => otherRow.MarkBilled(charge));
    }

    /// <summary>R9: §1.1 A, 400.00 now and 195.89 after the deposit.</summary>
    [Test]
    public void Collect_RaisesTheCollectedAmount_UpToTheAmount()
    {
        var charge = A1(Custodial());

        charge.Collect(400m);
        charge.Unpaid.ShouldBe(195.89m);
        charge.Collect(195.89m);

        charge.CollectedAmount.ShouldBe(595.89m);
        charge.Unpaid.ShouldBe(0m);
    }

    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("595.90")]
    public void Collect_NothingOrMoreThanIsUnpaid_IsRefused(string amount)
    {
        var charge = A1(Custodial());

        Should.Throw<DomainException>(() => charge.Collect(decimal.Parse(amount)));
        charge.CollectedAmount.ShouldBe(0m);
    }

    /// <summary>R22: §1.1 B, the unpaid part of B1 waived with a note.</summary>
    [Test]
    public void Waive_TakesAllThatIsUnpaid_Once()
    {
        var charge = A1(Custodial());
        charge.Collect(400m);
        var at = At.AddDays(2);

        charge.Waive(42, "  Hardship, agreed with the client ", at);

        charge.ShouldSatisfyAllConditions(
            item => item.WaivedAmount.ShouldBe(195.89m),
            item => item.Unpaid.ShouldBe(0m),
            item => item.WaivedByUserId.ShouldBe(42),
            item => item.WaivedAt.ShouldBe(at),
            item => item.WaiveNote.ShouldBe("Hardship, agreed with the client"));
        Should.Throw<DomainException>(() => charge.Waive(42, "Again", at));
    }

    [Test]
    public void Waive_NothingUnpaid_IsRefused()
    {
        var charge = A1(Custodial());
        charge.Collect(595.89m);

        Should.Throw<DomainException>(() => charge.Waive(42, "Hardship", At))
            .Message.ShouldBe("This charge has nothing unpaid.");
        charge.WaivedAmount.ShouldBe(0m);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Waive_WithoutANote_IsRefused(string note)
    {
        Should.Throw<DomainException>(() => A1(Custodial()).Waive(42, note, At));
    }

    [Test]
    public void Collect_AfterAWaiver_IsRefused()
    {
        var charge = A1(Custodial());
        charge.Waive(42, "Hardship", At);

        Should.Throw<DomainException>(() => charge.Collect(0.01m));
    }
}
