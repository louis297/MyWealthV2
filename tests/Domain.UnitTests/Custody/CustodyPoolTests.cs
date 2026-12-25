using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Custody;

/// <summary>Managed funds R16 (docs/features/managed-funds.md §4.4): what is in one custody pool.</summary>
public class CustodyPoolTests
{
    [Test]
    public void TwoAccountsOfOneFund_AreInOnePool()
    {
        var pool = CustodyPool.Of(FundAccount(1, 7, "NZD"));

        pool.ShouldBe(new CustodyPool(1, 7));
        CustodyPool.Of(FundAccount(1, 7, "USD")).ShouldBe(pool);
    }

    [Test]
    public void TwoFunds_AFundAndACustomer_AndTwoTenants_AreInTwoPools()
    {
        var pool = CustodyPool.Of(FundAccount(1, 7, "NZD"));

        CustodyPool.Of(FundAccount(1, 8, "NZD")).ShouldNotBe(pool);
        CustodyPool.Of(CustomerAccount(1, 7, CustodyMode.Custodial)).ShouldNotBe(pool);
        CustodyPool.Of(CustomerAccount(2, 7, CustodyMode.Custodial)).ShouldNotBe(CustodyPool.Of(CustomerAccount(1, 7, CustodyMode.Custodial)));
    }

    [Test]
    public void TheCustodialAccountsOfTwoCustomers_AreInTheCustomersPool()
    {
        CustodyPool.Of(CustomerAccount(1, 2, CustodyMode.Custodial)).ShouldBe(CustodyPool.OfCustomers(1));
        CustodyPool.Of(CustomerAccount(1, 3, CustodyMode.Custodial)).ShouldBe(CustodyPool.OfCustomers(1));
    }

    [Test]
    public void AnExternalAccount_IsInNoPool() =>
        CustodyPool.Of(CustomerAccount(1, 2, CustodyMode.External)).ShouldBeNull();

    [TestCase(null)]
    [TestCase(7)]
    public void ABankAccountAndASafekeepingAccount_AreInThePoolOfTheirFund_OrInTheCustomers(int? managedFundId)
    {
        var bank = ClientMoneyAccount.Create(1, Of("NZD"), "Bank", "Name", "123", "simulator", managedFundId: managedFundId);
        var safekeeping = SafekeepingAccount.Create(1, Of("NZD"), "Custodian", "Name", "123", "simulator", managedFundId: managedFundId);

        bank.ManagedFundId.ShouldBe(managedFundId);
        safekeeping.ManagedFundId.ShouldBe(managedFundId);
        CustodyPool.Of(bank).ShouldBe(new CustodyPool(1, managedFundId));
        CustodyPool.Of(safekeeping).ShouldBe(new CustodyPool(1, managedFundId));
    }

    private static Account FundAccount(int tenantId, int fundId, string currency) =>
        Account.CreateForFund(tenantId, fundId, "Fund " + currency, Of(currency), Reference());

    private static Account CustomerAccount(int tenantId, int customerId, CustodyMode custodyMode) =>
        Account.Create(
            tenantId, customerId, "Account", AccountType.Brokerage, custodyMode, Of("NZD"),
            custodyMode == CustodyMode.Custodial ? Reference() : null);

    private static Currency Of(string code) => Currency.Create(code, code, 2);

    private static DepositReference Reference() =>
        DepositReference.TryParse("K7M3Q9PXB", out var reference) ? reference : throw new InvalidOperationException();
}
