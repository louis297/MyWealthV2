using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Fund charges R22 (docs/features/fund-charges.md): the firm's own bank account, with the shapes of a client money
/// account.</summary>
public class FirmBankAccountTests
{
    private static Currency Nzd(bool isActive = true) => Currency.Create("NZD", "New Zealand Dollar", 2, isActive: isActive);

    private static FirmBankAccount Create(string bank = "Bank", string name = "Demo Wealth Limited", string number = "02-0500-0769031-00") =>
        FirmBankAccount.Create(7, Nzd(), bank, name, number);

    [Test]
    public void ItIsActive_AndKeepsTrimmedDetails()
    {
        var account = Create("  Simulated Bank ", " Demo Wealth Limited ", " 02-0500-0769031-00 ");

        (account.TenantId, account.Currency, account.IsActive).ShouldBe((7, "NZD", true));
        (account.BankName, account.AccountName, account.AccountNumber).ShouldBe(("Simulated Bank", "Demo Wealth Limited", "02-0500-0769031-00"));
        account.PublicId.ShouldNotBe(Guid.Empty);
        account.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void TheDetails_HaveTheLengthsOfAClientMoneyAccount()
    {
        Create(new string('B', 100), new string('N', 140), new string('1', 34)).AccountName.Length.ShouldBe(140);
        Should.Throw<DomainException>(() => Create(bank: new string('B', 101)));
        Should.Throw<DomainException>(() => Create(name: new string('N', 141)));
        Should.Throw<DomainException>(() => Create(number: new string('1', 35)));
    }

    [TestCase("", "Name", "1")]
    [TestCase("Bank", "  ", "1")]
    [TestCase("Bank", "Name", "")]
    [TestCase("Bank", "Name", "02/0100")]
    [TestCase("Bank", "Name", "GB29  NWBK")]
    public void ADetailOutsideItsShape_IsRefused(string bank, string name, string number) =>
        Should.Throw<DomainException>(() => Create(bank, name, number));

    [Test]
    public void ADisabledCurrency_IsRefused() =>
        Should.Throw<DomainException>(() => FirmBankAccount.Create(7, Nzd(isActive: false), "Bank", "Name", "1"));

    [Test]
    public void DisableAndEnable_AreIdempotent()
    {
        var account = Create();

        account.Disable();
        account.Disable();
        account.IsActive.ShouldBeFalse();

        account.Enable();
        account.Enable();
        account.IsActive.ShouldBeTrue();
    }
}
