using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.UnitTests.AdvisoryFees;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Advisory-fee-collection R10–R12, R14: <c>Transaction.PostAdvisoryFee</c>, the type <c>Fee</c> with one
/// <c>Fee</c> cash leg whose fee detail of kind <c>Advisory</c> names the charge, and the source <c>AdvisoryFeeRun</c>.</summary>
public class PostAdvisoryFeeTests
{
    private static readonly Currency Nzd = Currency.Create("NZD", "New Zealand Dollar", 2);
    private static readonly DateTimeOffset At = new(2027, 5, 2, 13, 30, 1, TimeSpan.Zero);
    private static readonly Guid RunId = Guid.Parse("5a1f0000-0000-0000-0000-0000000000f1");

    /// <summary>A1 of §1.1: 595.89 for April.</summary>
    private static (Account Account, AdvisoryFeeCharge Charge) A1()
    {
        var account = AdvisoryFeeAccrualTests.Custodial(3, Nzd);
        var schedule = AdvisoryFeeSchedule.Create(3, Nzd, new DateOnly(2027, 4, 1), AdvisoryFeeScheduleTests.S1, new DateOnly(2027, 3, 1));
        var rows = Enumerable.Range(0, 30).Select(offset =>
        {
            var day = new DateOnly(2027, 4, 1).AddDays(offset);
            var valuation = StoredValuation.From(3, account.Id, new AccountValuation(day, "NZD", 800_000m, [], 0m, 800_000m, true, 0), 9, At);
            return AdvisoryFeeAccrual.From(account, valuation, schedule, 7, At)!;
        }).ToList();
        return (account, AdvisoryFeeCharge.Bill(account, rows, 7, 2, At)!);
    }

    private static Transaction Post(decimal amount = 400m, TransactionSource? source = null)
    {
        var (account, charge) = A1();
        return Transaction.PostAdvisoryFee(account, 2, charge, amount, At, source ?? TransactionSource.AdvisoryFeeRun(RunId));
    }

    [Test]
    public void AdvisoryFeeRunSource_NeedsTheRunsId_AndKeepsIt()
    {
        Should.Throw<DomainException>(() => TransactionSource.AdvisoryFeeRun(Guid.Empty));
        var source = TransactionSource.AdvisoryFeeRun(RunId);
        source.Kind.ShouldBe(TransactionSourceKind.AdvisoryFeeRun);
        source.PublicId.ShouldBe(RunId);
        ((int)TransactionSourceKind.AdvisoryFeeRun).ShouldBe(12);
        ((int)TransactionType.Fee).ShouldBe(18);
        ((int)FeeKind.Advisory).ShouldBe(1);
    }

    [Test]
    public void PostAdvisoryFee_IsOneFeeLegWithAnAdvisoryDetail_TheRunSourceAndMemo()
    {
        var (account, charge) = A1();

        var posting = Transaction.PostAdvisoryFee(account, 2, charge, 400m, At, TransactionSource.AdvisoryFeeRun(RunId));

        posting.ShouldSatisfyAllConditions(
            item => item.Type.ShouldBe(TransactionType.Fee),
            item => item.TenantId.ShouldBe(3),
            item => item.BookedAt.ShouldBe(At),
            item => item.Memo.ShouldBe("Advisory fee"),
            item => item.Reference.ShouldBeNull(),
            item => item.Source.ShouldBe(TransactionSource.AdvisoryFeeRun(RunId)),
            item => item.SecurityLegs.ShouldBeEmpty(),
            item => item.CashLegs.Count.ShouldBe(1),
            item => item.DomainEvents.ShouldHaveSingleItem());
        var leg = posting.CashLegs.Single();
        leg.Role.ShouldBe(CashLegRole.Fee);
        leg.AccountId.ShouldBe(account.Id);
        leg.Amount.ShouldBe(-400m);
        leg.Currency.ShouldBe("NZD");
        var detail = leg.FeeDetail!;
        detail.Kind.ShouldBe(FeeKind.Advisory);
        detail.TradeFeeScheduleId.ShouldBeNull();
        detail.AdvisoryFeeChargeId.ShouldBe(charge.Id);
        detail.BasisAmount.ShouldBe(800_000m);
        detail.FeeAmount.ShouldBe(400m);
        detail.Currency.ShouldBe("NZD");
        posting.FeeDetails.ShouldBe([detail]);
    }

    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("595.90")]
    [TestCase("400.001")]
    public void PostAdvisoryFee_NothingMoreThanUnpaidOrTooManyDecimals_IsRefused(string amount)
    {
        Should.Throw<DomainException>(() => Post(decimal.Parse(amount)));
    }

    [Test]
    public void PostAdvisoryFee_AfterPartOfTheChargeIsCollected_TakesNoMoreThanTheRest()
    {
        var (account, charge) = A1();
        charge.Collect(400m);

        Should.Throw<DomainException>(() =>
            Transaction.PostAdvisoryFee(account, 2, charge, 195.90m, At, TransactionSource.AdvisoryFeeRun(RunId)));
        Transaction.PostAdvisoryFee(account, 2, charge, 195.89m, At, TransactionSource.AdvisoryFeeRun(RunId))
            .CashLegs.Single().Amount.ShouldBe(-195.89m);
    }

    [Test]
    public void PostAdvisoryFee_FromAnotherSource_OrForAChargeOfAnotherAccount_IsRefused()
    {
        var (account, charge) = A1();

        Should.Throw<DomainException>(() => Post(source: TransactionSource.Manual));
        var other = AdvisoryFeeAccrualTests.Custodial(3, Nzd);
        other.Id = account.Id + 1;
        Should.Throw<DomainException>(() =>
            Transaction.PostAdvisoryFee(other, 2, charge, 400m, At, TransactionSource.AdvisoryFeeRun(RunId)));
        Should.Throw<DomainException>(() => Transaction.PostAdvisoryFee(
            AdvisoryFeeAccrualTests.Custodial(4, Nzd), 2, charge, 400m, At, TransactionSource.AdvisoryFeeRun(RunId)));
    }

    /// <summary>R11: a <c>Fee</c> has only its one <c>Fee</c> leg; the general factory refuses the type.</summary>
    [Test]
    public void Post_OfTypeFee_IsRefused()
    {
        Should.Throw<DomainException>(() => Transaction.Post(
            3, 11, TransactionType.Fee, -10m, "NZD", At, null, null, TransactionSource.Manual, 100m, 1));
    }

    /// <summary>R12: <c>Reverse</c> copies the <c>Fee</c> leg with its fee detail, charge included.</summary>
    [Test]
    public void Reverse_CopiesTheFeeLegAndItsDetail()
    {
        var (account, charge) = A1();
        var posting = Transaction.PostAdvisoryFee(account, 2, charge, 400m, At, TransactionSource.AdvisoryFeeRun(RunId));

        var reversal = posting.Reverse(TransactionSource.Manual, At.AddDays(1), new Dictionary<int, decimal> { [account.Id] = 0m });

        var leg = reversal.CashLegs.Single();
        leg.Role.ShouldBe(CashLegRole.Fee);
        leg.Amount.ShouldBe(400m);
        leg.FeeDetail!.Kind.ShouldBe(FeeKind.Advisory);
        leg.FeeDetail.AdvisoryFeeChargeId.ShouldBe(charge.Id);
        leg.FeeDetail.BasisAmount.ShouldBe(800_000m);
    }

    /// <summary>R12: the advisory fee run is not a hand-reversible source.</summary>
    [Test]
    public void AdvisoryFeeRun_IsNotHandReversible_OnACustodialAccount()
    {
        CustodyRules.AllowsHandReverse(CustodyMode.Custodial, TransactionSourceKind.AdvisoryFeeRun).ShouldBeFalse();
    }

    /// <summary>R14: a hand <c>Fee</c> is refused on both custody modes with one message.</summary>
    [TestCase(CustodyMode.Custodial)]
    [TestCase(CustodyMode.External)]
    public void RefusalMessage_OfAFee_IsTheSentenceOfR14(CustodyMode custodyMode)
    {
        CustodyRules.RefusalMessage(custodyMode, TransactionType.Fee).ShouldBe("A fee is posted by the platform.");
    }
}
