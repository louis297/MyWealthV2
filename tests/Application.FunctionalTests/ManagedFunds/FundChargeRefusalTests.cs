using System.Net;
using MyWealthV2.Application.FunctionalTests.FirmBankAccounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundChargeWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund charges R35 (docs/features/fund-charges.md): what a charge stops on the account of the fund in its base
/// currency. The close asks for no cash first (managed-funds R14), so each case has none.</summary>
[Parallelizable]
public class FundChargeRefusalTests : TestBase
{
    private const string Accrues = "Cannot close an account while an expense of the fund still accrues.";
    private const string Owes = "Cannot close an account while the fund owes fund charges.";

    private static async Task ShouldStayOpenAsync(FundChargeWorld world, string message)
    {
        await FundHttp.ShouldRefuseAsync(
            await FundAccountHttp.SetOpenAsync(world.Admin, world.CashAccountId, open: false), string.Empty, message);
        (await FundAccountHttp.FindAsync(world.CashAccountId)).Status.ShouldBe(AccountStatus.Open);
    }

    private static async Task ShouldCloseAsync(FundChargeWorld world, Guid accountId)
    {
        var response = await FundAccountHttp.SetOpenAsync(world.Admin, accountId, open: false);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    /// <summary>An expense that has days to come: approved, and not one that nobody approved or that was stopped before today.</summary>
    [Test]
    public async Task AnExpenseThatStillAccrues_KeepsTheAccountOpen()
    {
        var world = await CreateAsync(unit: false);
        await world.SpendAsync(1_095_000m);
        var today = FundChargeHttp.Today;
        await FundChargeDb.AddExpenseAsync(world.FundId, today.AddDays(-10), days: 11, name: "Ends today");

        await ShouldStayOpenAsync(world, Accrues);

        // Another currency of the fund pays no charge.
        await ShouldCloseAsync(world, await world.Fund.OpenAsync("USD"));
    }

    [Test]
    public async Task AnExpenseThatIsOnlyProposed_OrHasEnded_StopsNothing()
    {
        var world = await CreateAsync(unit: false);
        await world.SpendAsync(1_095_000m);
        var today = FundChargeHttp.Today;
        await FundChargeDb.AddExpenseAsync(world.FundId, today.AddDays(-10), name: "Not approved", approved: false);
        await FundChargeDb.AddExpenseAsync(world.FundId, today.AddDays(-10), days: 10, name: "Ended yesterday");

        await ShouldCloseAsync(world, world.CashAccountId);
    }

    /// <summary>What is accrued and in no payment is owed, to the cent, and so is a payment until its line came.</summary>
    [Test]
    public async Task AChargeThatIsOwed_KeepsTheAccountOpen_UntilItIsPaid()
    {
        var world = await CreateAsync(unit: false);
        await FundChargeDb.AddRateAsync(world.FundId, March(1), 1m);
        await FundChargeDb.AddRateAsync(world.FundId, April(1), 0m);
        await world.RunAsync(March(30));
        await world.SpendAsync(1_095_000m);
        await ShouldStayOpenAsync(world, Owes);

        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.RunAsync(April(1));
        var payment = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        payment.Status.ShouldBe(FundChargePaymentStatus.AwaitingCash);
        await ShouldStayOpenAsync(world, Owes);

        await FundAccountHttp.AddCashAsync(world.CashAccountId, payment.Amount);
        var path = $"/managed-funds/{world.FundId}/fund-charge-payments/{payment.PublicId}";
        (await TenantHttp.Send(
                HttpMethod.Post, $"{path}/pay", world.Admin, new { rowVersion = await FundChargeHttp.RowVersionAsync(world.Admin, path) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundChargeDb.SetPaidAsync(payment);

        // 930.23698630 is accrued and 930.24 paid: less than a cent is left.
        await ShouldCloseAsync(world, world.CashAccountId);
    }
}
