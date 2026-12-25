using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Managed funds R4, R6, R7 (docs/features/managed-funds.md §4.2, §5), and the day a fund is valued through
/// (fund-valuation R6).</summary>
public class ManagedFundTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);
    private static readonly DateOnly StartDate = new(2027, 2, 1);

    [Test]
    public void Open_IsOpen_AndKeepsTrimmedFields()
    {
        var publicId = Guid.NewGuid();

        var fund = ManagedFund.Open(
            7, "  North Balanced Fund ", Nzd(), StartDate, " Harbour Supervisors Limited ", " Harbour Custody Nominees Limited ",
            Today, publicId);

        fund.TenantId.ShouldBe(7);
        fund.PublicId.ShouldBe(publicId);
        fund.Name.ShouldBe("North Balanced Fund");
        fund.BaseCurrency.ShouldBe("NZD");
        fund.StartDate.ShouldBe(StartDate);
        fund.SupervisorName.ShouldBe("Harbour Supervisors Limited");
        fund.CustodianName.ShouldBe("Harbour Custody Nominees Limited");
        fund.Status.ShouldBe(ManagedFundStatus.Open);
        fund.IsActive.ShouldBeTrue();
    }

    [Test]
    public void Open_DrawsAPublicId_AndRaisesNoDomainEvent()
    {
        var fund = Opened();

        fund.PublicId.ShouldNotBe(Guid.Empty);
        fund.DomainEvents.ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Open_StoresAnEmptyOptionalNameAsNull(string? text)
    {
        var fund = ManagedFund.Open(1, "Fund", Nzd(), StartDate, text, text, Today);

        fund.Name.ShouldBe("Fund");
        fund.SupervisorName.ShouldBeNull();
        fund.CustodianName.ShouldBeNull();
    }

    [Test]
    public void Open_AcceptsEachTextAtItsLimit()
    {
        var text = new string('N', 200);

        var fund = ManagedFund.Open(1, text, Nzd(), StartDate, text, text, Today);

        fund.Name.Length.ShouldBe(200);
        fund.SupervisorName!.Length.ShouldBe(200);
        fund.CustodianName!.Length.ShouldBe(200);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Open_RejectsABlankName(string? name) =>
        Should.Throw<DomainException>(() => ManagedFund.Open(1, name!, Nzd(), StartDate, null, null, Today));

    [Test]
    public void Open_RejectsATextOver200()
    {
        var text = new string('N', 201);

        Should.Throw<DomainException>(() => ManagedFund.Open(1, text, Nzd(), StartDate, null, null, Today));
        Should.Throw<DomainException>(() => ManagedFund.Open(1, "Fund", Nzd(), StartDate, text, null, Today));
        Should.Throw<DomainException>(() => ManagedFund.Open(1, "Fund", Nzd(), StartDate, null, text, Today));
    }

    [Test]
    public void Open_RejectsACurrencyThatIsNotEnabled()
    {
        var disabled = Currency.Create("NZD", "New Zealand dollar", 2, isActive: false);

        Should.Throw<DomainException>(() => ManagedFund.Open(1, "Fund", null!, StartDate, null, null, Today));
        Should.Throw<DomainException>(() => ManagedFund.Open(1, "Fund", disabled, StartDate, null, null, Today));
    }

    [Test]
    public void Open_TakesTodayAsTheStartDay() =>
        ManagedFund.Open(1, "Fund", Nzd(), Today, null, null, Today).StartDate.ShouldBe(Today);

    [Test]
    public void Open_RejectsAStartDayInThePast() =>
        Should.Throw<ManagedFundStartDateException>(
                () => ManagedFund.Open(1, "Fund", Nzd(), Today.AddDays(-1), null, null, Today))
            .Message.ShouldBe("StartDate cannot be in the past.");

    [Test]
    public void Change_ReplacesTheFourFields()
    {
        var fund = Opened();

        fund.Change(" South Fund ", StartDate.AddDays(3), null, " Other Custodian ", hasAccount: false, Today);

        fund.Name.ShouldBe("South Fund");
        fund.StartDate.ShouldBe(StartDate.AddDays(3));
        fund.SupervisorName.ShouldBeNull();
        fund.CustodianName.ShouldBe("Other Custodian");
        fund.BaseCurrency.ShouldBe("NZD");
    }

    [Test]
    public void Change_RejectsABadField_AndChangesNothing()
    {
        var fund = Opened();
        var text = new string('N', 201);

        Should.Throw<DomainException>(() => fund.Change(" ", StartDate, null, null, hasAccount: false, Today));
        Should.Throw<DomainException>(() => fund.Change("Other", StartDate, text, null, hasAccount: false, Today));
        Should.Throw<DomainException>(() => fund.Change("Other", StartDate, null, text, hasAccount: false, Today));

        fund.Name.ShouldBe("North Balanced Fund");
        fund.SupervisorName.ShouldBe("Harbour Supervisors Limited");
    }

    [Test]
    public void Change_RejectsANewStartDayInThePast() =>
        Should.Throw<ManagedFundStartDateException>(
                () => Opened().Change("Fund", Today.AddDays(-1), null, null, hasAccount: false, Today))
            .Message.ShouldBe("StartDate cannot be in the past.");

    [Test]
    public void Change_RejectsANewStartDay_OnceTheFundHasAnAccount()
    {
        var fund = Opened();

        Should.Throw<ManagedFundStartDateException>(
                () => fund.Change("Other", StartDate.AddDays(1), null, null, hasAccount: true, Today))
            .Message.ShouldBe("The start day cannot change once the fund has an account.");
        fund.Name.ShouldBe("North Balanced Fund");
    }

    /// <summary>A fund is valued from its start day also while it has no account (fund-valuation R5).</summary>
    [Test]
    public void Change_RejectsANewStartDay_OnceTheFundIsValued_AndTakesTheOtherFields()
    {
        var fund = Opened();
        fund.MarkValued(StartDate);

        Should.Throw<ManagedFundStartDateException>(
                () => fund.Change("Other", StartDate.AddDays(1), null, null, hasAccount: false, Today))
            .Message.ShouldBe("The start day cannot change once the fund has been valued.");
        (fund.Name, fund.StartDate).ShouldBe(("North Balanced Fund", StartDate));

        fund.Change("Other", StartDate, null, null, hasAccount: false, Today);
        (fund.Name, fund.ValuedThrough).ShouldBe(("Other", StartDate));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Change_KeepsAStartDayThatHasPassed(bool hasAccount)
    {
        var fund = Opened();

        fund.Change("Other", StartDate, null, null, hasAccount, StartDate.AddDays(30));

        fund.Name.ShouldBe("Other");
        fund.StartDate.ShouldBe(StartDate);
    }

    [Test]
    public void Change_IsRefused_OnAClosedFund()
    {
        var fund = Opened();
        fund.Close(hasOpenAccount: false);

        Should.Throw<ManagedFundStatusException>(() => fund.Change("Other", StartDate, null, null, hasAccount: false, Today))
            .Message.ShouldBe("The fund is closed.");
    }

    [Test]
    public void EnsureOpen_ThrowsOnAClosedFundOnly()
    {
        var fund = Opened();
        Should.NotThrow(fund.EnsureOpen);

        fund.Close(hasOpenAccount: false);

        Should.Throw<ManagedFundStatusException>(fund.EnsureOpen).Message.ShouldBe("The fund is closed.");
    }

    [Test]
    public void Close_IsRefused_WhileAnAccountIsOpen()
    {
        var fund = Opened();

        Should.Throw<ManagedFundStatusException>(() => fund.Close(hasOpenAccount: true))
            .Message.ShouldBe("Close the accounts of the fund first.");
        fund.Status.ShouldBe(ManagedFundStatus.Open);
    }

    [Test]
    public void CloseAndReopen_MoveTheStatus_AndRepeatWithoutAChange()
    {
        var fund = Opened();

        fund.Close(hasOpenAccount: false);
        fund.Close(hasOpenAccount: false);
        fund.Status.ShouldBe(ManagedFundStatus.Closed);
        fund.IsActive.ShouldBeFalse();

        fund.Reopen();
        fund.Reopen();
        fund.Status.ShouldBe(ManagedFundStatus.Open);
        fund.IsActive.ShouldBeTrue();
    }

    /// <summary>Fund-valuation R6: the start day first, then each day after the last one, without a gap.</summary>
    [Test]
    public void MarkValued_TakesTheStartDayFirst_ThenOnlyTheNextDay()
    {
        var fund = Opened();
        fund.ValuedThrough.ShouldBeNull();
        Should.Throw<DomainException>(() => fund.MarkValued(StartDate.AddDays(-1)));
        Should.Throw<DomainException>(() => fund.MarkValued(StartDate.AddDays(1)));
        fund.ValuedThrough.ShouldBeNull();

        fund.MarkValued(StartDate);
        fund.ValuedThrough.ShouldBe(StartDate);

        Should.Throw<DomainException>(() => fund.MarkValued(StartDate));
        Should.Throw<DomainException>(() => fund.MarkValued(StartDate.AddDays(2)));
        fund.MarkValued(StartDate.AddDays(1));
        fund.ValuedThrough.ShouldBe(StartDate.AddDays(1));
    }

    /// <summary>Fund-valuation R5: a Closed fund is still valued.</summary>
    [Test]
    public void MarkValued_WorksOnAClosedFund()
    {
        var fund = Opened();
        fund.Close(hasOpenAccount: false);

        fund.MarkValued(StartDate);

        fund.ValuedThrough.ShouldBe(StartDate);
    }

    private static ManagedFund Opened() =>
        ManagedFund.Open(
            7, "North Balanced Fund", Nzd(), StartDate, "Harbour Supervisors Limited", "Harbour Custody Nominees Limited", Today);

    private static Currency Nzd() => Currency.Create("NZD", "New Zealand dollar", 2);
}
