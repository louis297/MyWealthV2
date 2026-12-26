using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R1 and R5 to R10 (docs/features/fund-dealing.md): entering an application and a redemption, with each
/// check of the fund, the account, the cash and the units.</summary>
[Parallelizable]
public class DealingInstructionRouteTests : TestBase
{
    private const string Closing = "This account is being closed and accepts no new activity.";

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var (method, route, body) in DealingHttp.Routes(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()))
        {
            var response = await TransactionHttp.Send(method, route, accessToken: null, body, Guid.NewGuid());

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {route}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    /// <summary>R1, R2: an Adviser and a TenantAdmin enter; an officer and a Customer read; a SystemAdmin does neither.</summary>
    [Test]
    public async Task EachRole_DoesWhatItsPermissionsSay()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingHttp.EnterAsync(world.Adviser, world.Application(100m));
        await DealingHttp.EnterAsync(world.Admin, world.Application(100m));

        foreach (var (method, route, body) in DealingHttp.Routes(world.FundId, world.CashId, id))
        {
            (await TransactionHttp.Send(method, route, world.Fund.System, body, Guid.NewGuid()))
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {route}");
            foreach (var token in new[] { world.Fund.Officer, world.Customer })
            {
                (await TransactionHttp.Send(method, route, token, body, Guid.NewGuid()))
                    .StatusCode.ShouldBe(method == HttpMethod.Get ? HttpStatusCode.OK : HttpStatusCode.Forbidden, $"{method} {route}");
            }
        }

        (await DealingHttp.CountAsync()).ShouldBe(3);
    }

    /// <summary>R5, R6, R9: it waits for the price of its pricing day, posts nothing and reserves its amount.</summary>
    [Test]
    public async Task AnApplication_Waits_WithItsPricingDay_AndReservesItsCash()
    {
        var world = await DealingWorld.CreateAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var posted = await CustodialHttp.TransactionCountAsync(world.CashId);
        var body = world.Application(1_000.50m);
        body["memo"] = "  First investment ";

        var response = await DealingHttp.PostAsync(world.Adviser, body);

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/dealing-instructions/{id}");
        var stored = await DealingHttp.FindAsync(id);
        (stored.Kind.ToString(), stored.Status.ToString(), stored.Form, stored.RequestedAmount, stored.RequestedUnits, stored.Memo)
            .ShouldBe(("Application", "Waiting", null, 1_000.50m, null, "First investment"));
        stored.EnteredByUserId.ShouldBe(world.Fund.People.Adviser.Id);
        stored.EnteredAt.ShouldBeGreaterThan(before);
        (stored.PricingDay, stored.CutOffAt).ShouldBe(DealingHttp.NextPricingDay(stored.EnteredAt));
        stored.FirstPricingDay.ShouldBe(stored.PricingDay);

        (await CustodialHttp.TransactionCountAsync(world.CashId)).ShouldBe(posted);
        var account = await FundAccountHttp.ItemAsync(world.Admin, world.CashId);
        new[] { "cashBalance", "reservedCash", "availableCash", "withdrawableCash" }.Select(field => account.GetProperty(field).GetDecimal())
            .ShouldBe([5_000m, 1_000.50m, 3_999.50m, 3_999.50m]);
        (await FundAccountHttp.ListAsync(world.Admin, $"?customerId={world.Fund.People.Customer.PublicId}")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == world.CashId).GetProperty("reservedCash").GetDecimal().ShouldBe(1_000.50m);
    }

    /// <summary>R5: by the settings of the day it is entered for, not of today.</summary>
    [Test]
    public async Task ThePricingDay_FollowsTheSettingsOfEachDay()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var world = await DealingWorld.CreateAsync();
        var first = await FundUnitHttp.AddSettingsAsync(
            world.Admin, world.FundId, today.AddDays(1),
            new { pricingWeekdays = new[] { today.AddDays(3).DayOfWeek.ToString() }, cutOffTime = "05:30", minimumApplicationAmount = 0m });
        await FundUnitDb.SetEffectiveFromAsync(first, today);

        var stored = await DealingHttp.FindAsync(await DealingHttp.EnterAsync(world.Adviser, world.Application(1m)));

        (stored.PricingDay, stored.CutOffAt).ShouldBe(
            (today.AddDays(3), new DateTimeOffset(today.AddDays(3).ToDateTime(new TimeOnly(5, 30)), TimeSpan.Zero)));
    }

    /// <summary>R10: the units that a redemption asks for are reserved; one by amount or of all reserves every unit.</summary>
    [TestCase("Units", 250_000.1234, 250_000.1234)]
    [TestCase("Amount", 5_000.25, 1_000_000)]
    [TestCase("All", null, 1_000_000)]
    public async Task ARedemption_Waits_AndReservesItsUnits(string form, decimal? requested, decimal reserved)
    {
        var world = await DealingWorld.CreateAsync();

        var stored = await DealingHttp.FindAsync(await DealingHttp.EnterAsync(world.Adviser, world.Redemption(form, requested)));

        (stored.Kind.ToString(), stored.Status.ToString(), stored.Form.ToString()).ShouldBe(("Redemption", "Waiting", form));
        (stored.RequestedUnits, stored.RequestedAmount).ShouldBe((form == "Units" ? requested : null, form == "Amount" ? requested : null));
        (stored.PricingDay, stored.CutOffAt).ShouldBe(DealingHttp.NextPricingDay(stored.EnteredAt));
        var (cash, units) = await world.ReservedAsync(world.HolderId);
        cash.ShouldBe(0m);
        units.ShouldBe([("NBF", reserved)]);
        var listed = (await FundAccountHttp.ListAsync(world.Admin, "?pageSize=100")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == world.HolderId).GetProperty("reservedUnits").EnumerateArray().Single();
        (listed.GetProperty("managedFundId").GetGuid(), listed.GetProperty("units").GetDecimal()).ShouldBe((world.FundId, reserved));
        (await world.ReservedAsync(world.CashId)).Units.ShouldBeEmpty();
    }

    [Test]
    public async Task Enter_ReplayedWithTheSameKey_ReturnsTheSameId_AndAnotherBodyIs409_AndNoKeyIs400()
    {
        var world = await DealingWorld.CreateAsync();
        var key = Guid.NewGuid();
        var count = await DealingHttp.CountAsync();

        var first = await DealingHttp.EnterAsync(world.Adviser, world.Application(100m), key);
        var again = await DealingHttp.EnterAsync(world.Adviser, world.Application(100m), key);
        var other = await DealingHttp.PostAsync(world.Adviser, world.Application(200m), key);
        var missing = await AccountHttp.Send(HttpMethod.Post, DealingHttp.Path, world.Adviser, world.Application(100m));

        again.ShouldBe(first);
        other.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CustodialHttp.ErrorsAsync(missing)).Keys.ShouldBe(["IdempotencyKey"]);
        (await DealingHttp.CountAsync()).ShouldBe(count + 1);
    }

    /// <summary>R6, R9, R10: a field the route does not take, or that does not belong to the kind or the form.</summary>
    [TestCase("Application", "price", 1.08, "Price")]
    [TestCase("Application", "pricingDay", "2027-02-15", "PricingDay")]
    [TestCase("Application", "bookedAt", "2027-02-15T02:00:00Z", "BookedAt")]
    [TestCase("Application", "status", "Dealt", "Status")]
    [TestCase("Application", "tenantId", "0f8fad5b-d9cb-469f-a165-70867728950e", "TenantId")]
    [TestCase("Application", "id", "0f8fad5b-d9cb-469f-a165-70867728950e", "Id")]
    [TestCase("Application", "kind", "Switch", "Kind")]
    [TestCase("Application", "kind", "1", "Kind")]
    [TestCase("Application", "kind", null, "Kind")]
    [TestCase("Application", "managedFundId", null, "ManagedFundId")]
    [TestCase("Application", "accountId", null, "AccountId")]
    [TestCase("Application", "memo", " ", "Memo")]
    [TestCase("Application", "units", 10, "Units")]
    [TestCase("Application", "form", "Units", "Form")]
    [TestCase("Application", "amount", 0, "Amount")]
    [TestCase("Application", "amount", -1, "Amount")]
    [TestCase("Application", "amount", null, "Amount")]
    [TestCase("Units", "form", "Some", "Form")]
    [TestCase("Units", "form", null, "Form")]
    [TestCase("Units", "units", 0, "Units")]
    [TestCase("Units", "units", null, "Units")]
    [TestCase("Units", "amount", 10, "Amount")]
    [TestCase("Amount", "amount", 0, "Amount")]
    [TestCase("Amount", "amount", null, "Amount")]
    [TestCase("Amount", "units", 10, "Units")]
    [TestCase("All", "units", 10, "Units")]
    [TestCase("All", "amount", 10, "Amount")]
    public async Task ABodyOutOfShape_IsRefusedAtTheField(string kind, string field, object? value, string key)
    {
        var world = await FundWorld.CreateAsync();
        var body = kind == "Application"
            ? DealingHttp.Application(world.FundId, Guid.NewGuid(), 100m)
            : DealingHttp.Redemption(world.FundId, Guid.NewGuid(), kind, kind == "All" ? null : 100m);
        body[field] = value;

        (await CustodialHttp.ErrorsAsync(await DealingHttp.PostAsync(world.Adviser, body))).Keys.ShouldBe([key]);

        (await DealingHttp.CountAsync()).ShouldBe(0);
    }

    /// <summary>R7: each check of the fund, in order; the account is not looked at before the fund passes.</summary>
    [Test]
    public async Task AFundThatCannotBeDealtIn_IsRefused()
    {
        var world = await FundWorld.CreateAsync("NZD");
        await ClientMoneyHttp.EnsureActiveAsync(world.Tenant.Id, "NZD");
        var bank = await FundOutsideHttp.BankAccountAsync(world.Fund, "NZD");
        Task<HttpResponseMessage> EnterAsync() => DealingHttp.PostAsync(world.Adviser, DealingHttp.Application(world.FundId, Guid.NewGuid(), 100m));

        await FundHttp.ShouldRefuseAsync(await EnterAsync(), "ManagedFundId", "The fund has no unit.");
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        await FundHttp.ShouldRefuseAsync(await EnterAsync(), "ManagedFundId", "The fund has no open account in NZD.");
        var account = await world.OpenAsync("NZD");
        (await FundOutsideHttp.SetActiveAsync(world.System, world.Tenant.PublicId, world.FundId, FundOutsideHttp.Bank, bank.PublicId, active: false))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundHttp.ShouldRefuseAsync(await EnterAsync(), "ManagedFundId", "The fund has no active bank account in NZD.");
        (await FundOutsideHttp.SetActiveAsync(world.System, world.Tenant.PublicId, world.FundId, FundOutsideHttp.Bank, bank.PublicId, active: true))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await SetClientMoneyActiveAsync(world.Tenant.Id, active: false);
        await FundHttp.ShouldRefuseAsync(await EnterAsync(), "ManagedFundId", "The firm has no active client money account in NZD.");
        await SetClientMoneyActiveAsync(world.Tenant.Id, active: true);
        (await EnterAsync()).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await FundAccountHttp.SetOpenAsync(world.Admin, account, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundHttp.ShouldRefuseAsync(await EnterAsync(), "ManagedFundId", "The fund is closed.");
    }

    /// <summary>R8: units are held by an Open Custodial account of a Customer, in the base currency of the fund.</summary>
    [Test]
    public async Task AnAccountThatHoldsNoUnits_IsRefused()
    {
        var world = await DealingWorld.CreateAsync();
        var customer = world.Fund.People.Customer.PublicId;
        var external = await CustodialHttp.OpenExternalAsync(world.Admin, customer, currency: "NZD");
        var dollars = await CustodialHttp.OpenCustodialAsync(world.Admin, customer, "Dollars");
        var closed = await CustodialHttp.OpenCustodialAsync(world.Admin, customer, "Closed", "NZD");
        (await CustodialHttp.CloseAsync(world.Admin, closed)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var (account, field, message) in new[]
                 {
                     (world.Units.CashAccountId, "AccountId", "Units are held by a customer's account."),
                     (external, "AccountId", "Units are held on a Custodial account."),
                     (dollars, "AccountId", "North Balanced Fund is in NZD and this account is in USD."),
                     (closed, "", "Cannot post a transaction while the account is closed. Reopen the account first.")
                 })
        {
            await FundHttp.ShouldRefuseAsync(await DealingHttp.PostAsync(world.Admin, world.Application(1m, account)), field, message);
            await FundHttp.ShouldRefuseAsync(await DealingHttp.PostAsync(world.Admin, world.Redemption("All", accountId: account)), field, message);
        }
    }

    [Test]
    public async Task AClosingAccount_TakesNoInstruction()
    {
        var world = await DealingWorld.CreateAsync();
        var payee = await CustodialHttp.VerifiedPayeeAsync(world.CashId);
        (await TransactionHttp.Send(
                HttpMethod.Post, $"/accounts/{world.CashId}/closures", world.Adviser,
                new Dictionary<string, object?> { ["nominatedBankAccountId"] = payee, ["memo"] = "Customer is leaving" }, Guid.NewGuid()))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        await FundHttp.ShouldRefuseAsync(await DealingHttp.PostAsync(world.Adviser, world.Application(1m)), "", Closing);
    }

    /// <summary>R8: a restriction and a portfolio stop what comes in. The way out stays open.</summary>
    [Test]
    public async Task ARestrictedCustomer_AndAnAccountThatFollowsAPortfolio_EnterNoApplication_AndStillRedeem()
    {
        var world = await DealingWorld.CreateAsync();
        await FundAccountHttp.AddCashAsync(world.HolderId, 100m);
        await FollowPortfolioAsync(world);

        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Application(1m, world.HolderId)), "",
            "This account is assigned to a portfolio. Manual security trades are not allowed.");
        await RestrictionHttp.RestrictAsync(world.Admin, world.Fund.People.Customer.PublicId);
        await RestrictionHttp.ShouldBeRestrictedAsync(await DealingHttp.PostAsync(world.Adviser, world.Application(1m)), "enter an application");
        await DealingHttp.EnterAsync(world.Adviser, world.Redemption("Units", 10m));
    }

    [Test]
    public async Task ADisabledCustomer_EntersNothing()
    {
        var world = await DealingWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Fund.People.Customer.Id, disabled: true);

        foreach (var body in new[] { world.Application(1m), world.Redemption("All") })
        {
            var problem = await FundHttp.JsonAsync(await DealingHttp.PostAsync(world.Admin, body), HttpStatusCode.BadRequest);
            (FundHttp.Text(problem, "code"), FundHttp.Text(problem, "target")).ShouldBe(("disabled", "user"));
        }
    }

    /// <summary>R9: the least application is that of the pricing day; the most is the cash that can leave the account.</summary>
    [Test]
    public async Task AnApplication_IsAtLeastTheLeast_AndAtMostTheWithdrawableCash()
    {
        var world = await DealingWorld.CreateAsync(new { minimumApplicationAmount = 1_000m });

        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Application(999.99m)), "Amount",
            "The least application for North Balanced Fund is 1,000.00 NZD.");
        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Application(1_000.001m)), "Amount", "Amount can have at most 2 decimal places.");
        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Application(5_000.01m)), "Amount",
            "The account's withdrawable cash is 5,000.00 NZD.");
        await DealingHttp.EnterAsync(world.Adviser, world.Application(1_000m));
        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Application(4_000.01m)), "Amount",
            "The account's withdrawable cash is 4,000.00 NZD.");
        await DealingHttp.EnterAsync(world.Adviser, world.Application(4_000m));

        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(5_000m);
    }

    /// <summary>R9: the cash of a waiting application is held back from every other write, which says so.</summary>
    [Test]
    public async Task ReservedCash_CannotLeaveTheAccount()
    {
        var world = await DealingWorld.CreateAsync();
        var payee = await CustodialHttp.VerifiedPayeeAsync(world.CashId);
        var second = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Fund.People.Customer.PublicId, "Second", "NZD");
        await DealingHttp.EnterAsync(world.Adviser, world.Application(4_800m));

        var withdrawal = await WithdrawalHttp.PostAsync(world.Adviser, WithdrawalHttp.Body(world.CashId, payee, 200.01m));
        var transfer = await CustodialHttp.PostAsync(
            world.Admin,
            new Dictionary<string, object?> { ["fromAccountId"] = world.CashId, ["toAccountId"] = second, ["amount"] = 200.01m },
            "/transactions/transfer");

        await FundHttp.ShouldRefuseAsync(withdrawal, "Amount", "The account's available cash is 200.00 NZD.");
        await FundHttp.ShouldRefuseAsync(
            transfer, "", "Available cash cannot become negative: 4800.00 NZD is reserved for withdrawals, orders and applications.");
    }

    /// <summary>R10: at most the units that no other redemption has reserved.</summary>
    [Test]
    public async Task ARedemptionOfUnits_IsAtMostTheAvailableUnits()
    {
        var world = await DealingWorld.CreateAsync();

        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Redemption("Units", 0.00001m)), "Units", "Units can have at most 4 decimal places.");
        await DealingHttp.EnterAsync(world.Adviser, world.Redemption("Units", 972_345.6789m));
        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Redemption("Units", 27_654.3212m)), "Units",
            "The account has 27,654.3211 NBF available to redeem.");
        await DealingHttp.EnterAsync(world.Adviser, world.Redemption("Units", 27_654.3211m));

        (await world.ReservedAsync(world.HolderId)).Units.ShouldBe([("NBF", 1_000_000m)]);
        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Redemption("Units", 0.0001m)), "Units", "The account has 0 NBF available to redeem.");
    }

    [Test]
    public async Task ARedemptionByAmount_IsAnAmountOfMoney_OfAnAccountThatHoldsUnits()
    {
        var world = await DealingWorld.CreateAsync();

        await FundHttp.ShouldRefuseAsync(
            await DealingHttp.PostAsync(world.Adviser, world.Redemption("Amount", 10.001m)), "Amount", "Amount can have at most 2 decimal places.");
        foreach (var body in new[] { world.Redemption("All", accountId: world.CashId), world.Redemption("Amount", 10m, world.CashId) })
        {
            await FundHttp.ShouldRefuseAsync(await DealingHttp.PostAsync(world.Adviser, body), "", "The account has 0 NBF available to redeem.");
        }
    }

    /// <summary>R10: a redemption by amount and one of all wait alone, since the units they take are not known.</summary>
    [TestCase("Units", "Amount,All")]
    [TestCase("Amount", "Units,Amount,All")]
    [TestCase("All", "Units,Amount,All")]
    public async Task ARedemptionByAmount_AndOneOfAll_WaitAlone(string waiting, string refused)
    {
        var world = await DealingWorld.CreateAsync();
        Dictionary<string, object?> Body(string form) => world.Redemption(form, form == "All" ? null : 10m);
        await DealingHttp.EnterAsync(world.Adviser, Body(waiting));

        foreach (var form in refused.Split(','))
        {
            await FundHttp.ShouldRefuseAsync(
                await DealingHttp.PostAsync(world.Adviser, Body(form)), "",
                "A redemption of this account waits for its price. Enter this one after it is dealt, or cancel that one.");
        }
    }

    /// <summary>R1: a fund and an account of another Tenant, and an account of another Adviser's Customer, are not found.</summary>
    [Test]
    public async Task AFundOrAnAccountOutOfScope_Returns404()
    {
        var world = await DealingWorld.CreateAsync();
        var other = await DealingWorld.CreateAsync(name: "South Advisory", code: "south-advisory");
        var olga = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Fund.People.OtherCustomer.PublicId, "Olga", "NZD");
        var count = await DealingHttp.CountAsync();

        foreach (var body in new[]
                 {
                     DealingHttp.Application(other.FundId, world.CashId, 1m), DealingHttp.Application(world.FundId, other.CashId, 1m),
                     DealingHttp.Redemption(other.FundId, world.HolderId, "All"), DealingHttp.Redemption(world.FundId, other.HolderId, "All"),
                     DealingHttp.Application(Guid.NewGuid(), world.CashId, 1m), DealingHttp.Application(world.FundId, Guid.NewGuid(), 1m)
                 })
        {
            (await DealingHttp.PostAsync(world.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await DealingHttp.PostAsync(world.Adviser, world.Application(1m, olga))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DealingHttp.CountAsync()).ShouldBe(count);
    }

    private static async Task SetClientMoneyActiveAsync(int tenantId, bool active)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ClientMoneyAccounts] SET [IsActive] = {active} WHERE [TenantId] = {tenantId} AND [ManagedFundId] IS NULL AND [Currency] = 'NZD'");
    }

    private static async Task FollowPortfolioAsync(DealingWorld world)
    {
        var instrument = await CustodialHttp.CreateInstrumentAsync(world.Admin, "KIWI", "NZD");
        var portfolioId = await CustodialHttp.ReadIdAsync(await PortfolioHttp.Send(HttpMethod.Post, "/portfolios", world.Admin, new
        {
            name = "Growth",
            baseCurrency = "NZD",
            cashResidualPercent = 0m,
            minimumTrade = 1m,
            lines = new[] { new { instrumentId = instrument, targetWeight = 100m } }
        }));
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == world.HolderId);
        var portfolio = await db.Portfolios.IgnoreQueryFilters().SingleAsync(row => row.PublicId == portfolioId);
        var assignment = AccountPortfolioAssignment.Assign(null, account.TenantId, account.Id, portfolio.Id, "test", DateTimeOffset.UtcNow);
        assignment.Created = DateTimeOffset.UtcNow;
        assignment.CreatedBy = "test";
        db.AccountPortfolioAssignments.Add(assignment);
        await db.SaveChangesAsync();
    }
}
