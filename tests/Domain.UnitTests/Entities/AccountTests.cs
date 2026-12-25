using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

public class AccountTests
{
    [Test]
    public void Create_StoresTypeAndCurrencyAndOpens()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());

        account.TenantId.ShouldBe(1);
        account.CustomerId.ShouldBe(2);
        account.Name.ShouldBe("Everyday spending");
        account.Type.ShouldBe(AccountType.Bank);
        account.Currency.ShouldBe("NZD");
        account.Status.ShouldBe(AccountStatus.Open);
        account.IsActive.ShouldBeTrue();
    }

    [Test]
    public void Create_RaisesAccountOpened()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());

        account.DomainEvents.OfType<AccountOpened>().ShouldHaveSingleItem();
    }

    [Test]
    public void Create_TrimsNameAndPreservesCasing()
    {
        var account = Account.Create(1, 2, "  Everyday Spending  ", AccountType.Cash, CustodyMode.External, Nzd());

        account.Name.ShouldBe("Everyday Spending");
    }

    [Test]
    public void Create_AllowsReservedTypesOnTheEntity()
    {
        var property = Account.Create(1, 2, "House", AccountType.Property, CustodyMode.External, Nzd());
        var credit = Account.Create(1, 2, "Card", AccountType.Credit, CustodyMode.External, Nzd());

        property.Type.ShouldBe(AccountType.Property);
        credit.Type.ShouldBe(AccountType.Credit);
    }

    [Test]
    public void TypeAndCurrency_CannotChange()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());

        account.Rename("Renamed");

        account.Type.ShouldBe(AccountType.Bank);
        account.Currency.ShouldBe("NZD");
    }

    [TestCase(CustodyMode.External)]
    [TestCase(CustodyMode.Custodial)]
    public void Create_StoresTheGivenCustodyMode(CustodyMode custodyMode)
    {
        var account = Account.Create(
            1, 2, "Everyday spending", AccountType.Brokerage, custodyMode, Nzd(),
            custodyMode == CustodyMode.Custodial ? Reference() : null);

        account.CustodyMode.ShouldBe(custodyMode);
    }

    [Test]
    public void CustodyMode_SurvivesRenameCloseAndReopen()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Brokerage, CustodyMode.Custodial, Nzd(), Reference());

        account.Rename("Renamed");
        account.CustodyMode.ShouldBe(CustodyMode.Custodial);
        account.Close();
        account.CustodyMode.ShouldBe(CustodyMode.Custodial);
        account.Reopen();
        account.CustodyMode.ShouldBe(CustodyMode.Custodial);
    }

    [Test]
    public void Rename_DoesNotRaiseEvents()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());
        account.ClearDomainEvents();

        account.Rename("  Everyday  ");

        account.Name.ShouldBe("Everyday");
        account.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void Close_RaisesAccountClosed()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());
        account.ClearDomainEvents();

        account.Close();

        account.Status.ShouldBe(AccountStatus.Closed);
        account.IsActive.ShouldBeFalse();
        account.DomainEvents.OfType<AccountClosed>().ShouldHaveSingleItem();
    }

    [Test]
    public void Close_WhenAlreadyClosed_IsNoOp()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());
        account.Close();
        account.ClearDomainEvents();

        account.Close();

        account.Status.ShouldBe(AccountStatus.Closed);
        account.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void Reopen_FlipsAndRaisesAccountReopenedOnce()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());
        account.Close();
        account.ClearDomainEvents();

        account.Reopen();

        account.Status.ShouldBe(AccountStatus.Open);
        account.IsActive.ShouldBeTrue();
        account.DomainEvents.OfType<AccountReopened>().ShouldHaveSingleItem();
    }

    [Test]
    public void Reopen_WhenAlreadyOpen_IsNoOp()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());
        account.ClearDomainEvents();

        account.Reopen();

        account.Status.ShouldBe(AccountStatus.Open);
        account.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void Create_RejectsBlankName()
    {
        Should.Throw<DomainException>(() => Account.Create(1, 2, " ", AccountType.Bank, CustodyMode.External, Nzd()));
        Should.Throw<DomainException>(() => Account.Create(1, 2, "", AccountType.Bank, CustodyMode.External, Nzd()));
    }

    [Test]
    public void Rename_RejectsBlankName()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());

        Should.Throw<DomainException>(() => account.Rename(" "));
        Should.Throw<DomainException>(() => account.Rename(""));
    }

    [Test]
    public void Create_RejectsEmptyCurrency()
    {
        Should.Throw<DomainException>(() => Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, null!));
    }

    [Test]
    public void Create_CustodialBrokerage_IsCreated()
    {
        var account = Account.Create(1, 2, "Managed", AccountType.Brokerage, CustodyMode.Custodial, Nzd(), Reference());

        account.Type.ShouldBe(AccountType.Brokerage);
        account.CustodyMode.ShouldBe(CustodyMode.Custodial);
        account.DepositReference.ShouldBe(Reference());
    }

    [Test]
    public void Create_CustodialWithoutADepositReference_Throws() =>
        Should.Throw<DomainException>(() =>
            Account.Create(1, 2, "Managed", AccountType.Brokerage, CustodyMode.Custodial, Nzd()));

    [Test]
    public void Create_ExternalWithADepositReference_Throws() =>
        Should.Throw<DomainException>(() =>
            Account.Create(1, 2, "Held elsewhere", AccountType.Brokerage, CustodyMode.External, Nzd(), Reference()));

    [Test]
    public void Create_External_HasNoDepositReference() =>
        Account.Create(1, 2, "Held elsewhere", AccountType.Bank, CustodyMode.External, Nzd())
            .DepositReference.ShouldBeNull();

    [Test]
    public void DepositReference_IsKeptOnRenameCloseAndReopen()
    {
        var account = Account.Create(1, 2, "Managed", AccountType.Brokerage, CustodyMode.Custodial, Nzd(), Reference());

        account.Rename("Renamed");
        account.Close();
        account.Reopen();

        account.DepositReference!.Value.ShouldBe("K7M3Q9PXB");
    }

    [TestCase(AccountType.Bank)]
    [TestCase(AccountType.Cash)]
    [TestCase(AccountType.Other)]
    [TestCase(AccountType.Property)]
    [TestCase(AccountType.Credit)]
    public void Create_CustodialWithATypeOtherThanBrokerage_Throws(AccountType type)
    {
        Should.Throw<DomainException>(() => Account.Create(1, 2, "Managed", type, CustodyMode.Custodial, Nzd(), Reference()))
            .Message.ShouldBe("A Custodial account must be a Brokerage account.");
    }

    [TestCase(AccountType.Bank)]
    [TestCase(AccountType.Cash)]
    [TestCase(AccountType.Brokerage)]
    [TestCase(AccountType.Other)]
    public void Create_ExternalWithEachOpenableType_IsCreated(AccountType type)
    {
        var account = Account.Create(1, 2, "Held elsewhere", type, CustodyMode.External, Nzd());

        account.Type.ShouldBe(type);
        account.CustodyMode.ShouldBe(CustodyMode.External);
    }

    [Test]
    public void Create_BelongsToTheCustomer_AndToNoFund()
    {
        var account = Account.Create(1, 2, "Everyday spending", AccountType.Bank, CustodyMode.External, Nzd());

        account.ManagedFundId.ShouldBeNull();
        account.IsFundAccount.ShouldBeFalse();
    }

    /// <summary>Managed funds R10, R11.</summary>
    [Test]
    public void CreateForFund_IsACustodialBrokerageAccount_WithADepositReferenceAndNoCustomer()
    {
        var publicId = Guid.NewGuid();

        var account = Account.CreateForFund(1, 7, "  North Balanced Fund NZD ", Nzd(), Reference(), publicId);

        account.TenantId.ShouldBe(1);
        account.CustomerId.ShouldBeNull();
        account.ManagedFundId.ShouldBe(7);
        account.IsFundAccount.ShouldBeTrue();
        account.Name.ShouldBe("North Balanced Fund NZD");
        account.CustodyMode.ShouldBe(CustodyMode.Custodial);
        account.Type.ShouldBe(AccountType.Brokerage);
        account.Currency.ShouldBe("NZD");
        account.DepositReference.ShouldBe(Reference());
        account.PublicId.ShouldBe(publicId);
        account.Status.ShouldBe(AccountStatus.Open);
        account.DomainEvents.OfType<AccountOpened>().ShouldHaveSingleItem();
    }

    [Test]
    public void CreateForFund_WithoutADepositReference_Throws() =>
        Should.Throw<DomainException>(() => Account.CreateForFund(1, 7, "Fund NZD", Nzd(), null!));

    /// <summary>Managed funds R28 (a): dividends are never reinvested on a fund account.</summary>
    [Test]
    public void SetDividendReinvestment_OnAFundAccount_Throws()
    {
        var account = Account.CreateForFund(1, 7, "Fund NZD", Nzd(), Reference());

        Should.Throw<DomainException>(() => account.SetDividendReinvestment(true, 3, DateTimeOffset.UtcNow))
            .Message.ShouldBe("Dividends are not reinvested on a fund account.");
    }

    private static Currency Nzd() => Currency.Create("NZD", "New Zealand Dollar", 2);

    private static DepositReference Reference() =>
        DepositReference.TryParse("K7M3Q9PXB", out var reference) ? reference : throw new InvalidOperationException();
}
