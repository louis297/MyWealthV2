using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund charges R7 to R11 (docs/features/fund-charges.md): the shape of a fund expense, its two people, its stop and
/// the days it accrues on.</summary>
public class FundExpenseTests
{
    private const int Alex = 41;
    private const int Blair = 42;

    private static readonly DateOnly Today = new(2027, 2, 22);
    private static readonly DateOnly First = new(2027, 3, 1);
    private static readonly DateOnly Last = new(2028, 2, 29);
    private static readonly DateTimeOffset Now = new(2027, 2, 22, 2, 10, 5, TimeSpan.Zero);

    private static readonly FundExpenseTerms Supervisor = new("Supervisor fee, year to February 2028", 7_320.00m, First, Last);

    private static FundExpense Enter(FundExpenseTerms? terms = null) =>
        FundExpense.Enter(DealingFixtures.Fund(), terms ?? Supervisor, 2, Alex, Today, Now);

    private static FundExpense Approved()
    {
        var expense = Enter();
        expense.Approve(Blair, Today, Now.AddHours(1));
        return expense;
    }

    [Test]
    public void AnExpense_IsProposed_WithItsDailyAmount_InTheBaseCurrency()
    {
        var expense = Enter(Supervisor with { Name = "  Supervisor fee  ", Memo = "  Letter of 12 February  " });

        (expense.TenantId, expense.ManagedFundId, expense.Currency).ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, "NZD"));
        (expense.Name, expense.Memo).ShouldBe(("Supervisor fee", "Letter of 12 February"));
        (expense.Amount, expense.From, expense.To, expense.LastDay).ShouldBe((7_320.00m, First, Last, Last));
        (expense.Days, expense.DailyAmount).ShouldBe((366, 20.00000000m));
        (expense.Status, expense.EnteredByUserId, expense.EnteredAt).ShouldBe((FundExpenseStatus.Proposed, Alex, Now));
        (expense.ApprovedByUserId, expense.StoppedByUserId).ShouldBe((null, null));
        expense.PublicId.ShouldNotBe(Guid.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ANameOfNothing_IsRefused(string name) =>
        Should.Throw<DomainException>(() => Enter(Supervisor with { Name = name }));

    [Test]
    public void ANameAndAMemo_HaveTheirLengths()
    {
        Enter(Supervisor with { Name = new string('n', 200), Memo = new string('m', 500) }).Name.Length.ShouldBe(200);
        Should.Throw<DomainException>(() => Enter(Supervisor with { Name = new string('n', 201) }));
        Should.Throw<DomainException>(() => Enter(Supervisor with { Memo = new string('m', 501) }));
        Enter(Supervisor with { Memo = "  " }).Memo.ShouldBeNull();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(10.005)]
    [TestCase(10_000_000_000.0)]
    public void AnAmountOutsideItsShape_IsRefused(decimal amount) =>
        Should.Throw<DomainException>(() => Enter(Supervisor with { Amount = amount }));

    [Test]
    public void ThePeriod_IsFromADayAfterToday_AndAtMost366Days()
    {
        Should.Throw<DomainException>(() => Enter(Supervisor with { From = Today })).Message.ShouldBe(FundExpense.FromMessage);
        Enter(Supervisor with { From = Today.AddDays(1), To = Today.AddDays(1) }).Days.ShouldBe(1);
        Should.Throw<DomainException>(() => Enter(Supervisor with { To = First.AddDays(-1) })).Message.ShouldBe(FundExpense.ToMessage);
        Should.Throw<DomainException>(() => Enter(Supervisor with { To = Last.AddDays(1) })).Message.ShouldBe(FundExpense.ToMessage);
    }

    [Test]
    public void AChange_ReplacesTheWhole_AndItsCallerIsThePersonWhoEnteredIt()
    {
        var expense = Enter(Supervisor with { Memo = "A memo" });

        expense.Change(new FundExpenseTerms("Audit", 365.00m, First, new DateOnly(2028, 2, 28)), 2, Blair, Today, Now.AddMinutes(5));

        (expense.Name, expense.Amount, expense.DailyAmount, expense.Memo).ShouldBe(("Audit", 365.00m, 1.00m, null));
        (expense.To, expense.LastDay).ShouldBe((new DateOnly(2028, 2, 28), new DateOnly(2028, 2, 28)));
        (expense.EnteredByUserId, expense.EnteredAt).ShouldBe((Blair, Now.AddMinutes(5)));
        Should.Throw<FundExpenseStatusException>(() => expense.Approve(Blair, Today, Now)).Message.ShouldBe(FundExpense.SecondPersonMessage);
        expense.Approve(Alex, Today, Now);
        expense.Status.ShouldBe(FundExpenseStatus.Approved);
    }

    [Test]
    public void ThePersonWhoEnteredIt_CannotApproveIt_AndASecondPersonCan()
    {
        var expense = Enter();

        Should.Throw<FundExpenseStatusException>(() => expense.Approve(Alex, Today, Now)).Message.ShouldBe(FundExpense.SecondPersonMessage);
        expense.Status.ShouldBe(FundExpenseStatus.Proposed);

        expense.Approve(Blair, Today, Now.AddHours(1));
        (expense.Status, expense.ApprovedByUserId, expense.ApprovedAt).ShouldBe((FundExpenseStatus.Approved, Blair, Now.AddHours(1)));
        Should.Throw<FundExpenseStatusException>(() => expense.Approve(Blair, Today, Now)).Message.ShouldBe(FundExpense.AlreadyApprovedMessage);
    }

    [Test]
    public void AnApproval_ComesBeforeTheFirstDay()
    {
        var expense = Enter();

        Should.Throw<FundExpenseDayException>(() => expense.Approve(Blair, First, Now)).Message.ShouldBe(FundExpense.FirstDayHasComeMessage);
        expense.Approve(Blair, First.AddDays(-1), Now);
        expense.Status.ShouldBe(FundExpenseStatus.Approved);
    }

    [Test]
    public void NothingChangesAnApprovedExpense_ButAStop()
    {
        var expense = Approved();

        Should.Throw<FundExpenseStatusException>(expense.EnsureProposed).Message.ShouldBe(FundExpense.ApprovedMessage);
        Should.Throw<FundExpenseStatusException>(() => expense.Change(Supervisor with { Amount = 1m }, 2, Blair, Today, Now));
        (expense.Amount, expense.EnteredByUserId).ShouldBe((7_320.00m, Alex));
        Enter().EnsureProposed();
    }

    [Test]
    public void AStop_KeepsTheDailyAmount_AndMayBeMadeAgainToAnEarlierDay()
    {
        var expense = Approved();
        var stop = new DateOnly(2027, 9, 30);

        expense.Stop(stop, "  The supervisor changes.  ", Alex, new DateOnly(2027, 6, 1), Now.AddMonths(4));

        (expense.LastDay, expense.To, expense.DailyAmount, expense.Amount).ShouldBe((stop, Last, 20m, 7_320.00m));
        (expense.StopReason, expense.StoppedByUserId, expense.StoppedAt).ShouldBe(("The supervisor changes.", Alex, Now.AddMonths(4)));

        expense.Stop(stop.AddDays(-10), "Sooner.", Blair, new DateOnly(2027, 6, 2), Now.AddMonths(4));
        (expense.LastDay, expense.StoppedByUserId).ShouldBe((stop.AddDays(-10), Blair));
        Should.Throw<FundExpenseDayException>(() => expense.Stop(stop, "Later.", Blair, new DateOnly(2027, 6, 2), Now));
    }

    [Test]
    public void AStop_IsOnOrAfterToday_AndBeforeTheLastDay()
    {
        var today = new DateOnly(2027, 6, 1);

        foreach (var day in new[] { today.AddDays(-1), Last, Last.AddDays(1) })
        {
            Should.Throw<FundExpenseDayException>(() => Approved().Stop(day, "Why", Alex, today, Now)).Message.ShouldBe(FundExpense.LastDayMessage);
        }

        var stopped = Approved();
        stopped.Stop(today, "Why", Alex, today, Now);
        stopped.LastDay.ShouldBe(today);
    }

    [Test]
    public void AStop_NeedsAReason_AndAnApprovedExpense()
    {
        Should.Throw<FundExpenseStatusException>(() => Enter().Stop(First, "Why", Alex, Today, Now)).Message.ShouldBe(FundExpense.NotApprovedMessage);
        Should.Throw<DomainException>(() => Approved().Stop(First, "  ", Alex, Today, Now));
        Should.Throw<DomainException>(() => Approved().Stop(First, new string('r', 501), Alex, Today, Now));
    }

    [Test]
    public void ItAccrues_FromItsFirstDayToItsLast_OnceItIsApproved()
    {
        Enter().AccruesOn(First).ShouldBeFalse();

        var expense = Approved();
        expense.AccruesOn(First.AddDays(-1)).ShouldBeFalse();
        expense.AccruesOn(First).ShouldBeTrue();
        expense.AccruesOn(Last).ShouldBeTrue();
        expense.AccruesOn(Last.AddDays(1)).ShouldBeFalse();

        expense.Stop(new DateOnly(2027, 9, 30), "Why", Alex, Today, Now);
        expense.AccruesOn(new DateOnly(2027, 9, 30)).ShouldBeTrue();
        expense.AccruesOn(new DateOnly(2027, 10, 1)).ShouldBeFalse();
    }

    [Test]
    public void AStopBeforeItsFirstDay_MeansThatItNeverAccrues()
    {
        var expense = Approved();

        expense.Stop(First.AddDays(-1), "Entered twice.", Alex, Today, Now);

        Enumerable.Range(-2, 5).Any(day => expense.AccruesOn(First.AddDays(day))).ShouldBeFalse();
    }
}
