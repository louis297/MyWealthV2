using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed funds R10 to R15 (docs/features/managed-funds.md §4.3): the account of a fund, who has it in scope, and
/// its owner on the items.</summary>
[Parallelizable]
public class FundAccountTests : TestBase
{
    private const string Closed = "The fund is closed.";

    private static string Valuation => $"/valuation?date={DateTime.UtcNow.AddDays(-1):yyyy-MM-dd}";

    // R12, R15: open.

    [Test]
    public async Task Open_Returns201WithLocation_AndTheItemNamesTheFund()
    {
        var world = await FundWorld.CreateAsync("USD");

        var response = await FundAccountHttp.PostAsync(world.Admin, world.FundId, new { currency = "USD" });

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/accounts/{id}");
        var item = await FundAccountHttp.ItemAsync(world.Admin, id);
        item.GetProperty("customerId").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("customerName").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
        item.GetProperty("managedFundName").GetString().ShouldBe("North Balanced Fund");
        item.GetProperty("name").GetString().ShouldBe("North Balanced Fund USD");
        item.GetProperty("type").GetString().ShouldBe("Brokerage");
        item.GetProperty("custodyMode").GetString().ShouldBe("Custodial");
        item.GetProperty("currency").GetString().ShouldBe("USD");
        item.GetProperty("status").GetString().ShouldBe("Open");
        item.GetProperty("depositReference").GetString().ShouldNotBeNullOrEmpty();
        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("accounts").EnumerateArray()
            .Select(row => row.GetProperty("id").GetGuid()).ShouldBe([id]);
    }

    [Test]
    public async Task Item_HasTheComputedFieldsOfACustodialAccount_AndNoneOfACustomer()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();
        await FundAccountHttp.AddCashAsync(id, 1250.50m);

        var item = await FundAccountHttp.ItemAsync(world.Admin, id);

        foreach (var field in new[] { "cashBalance", "availableCash", "withdrawableCash" })
        {
            item.GetProperty(field).GetDecimal().ShouldBe(1250.50m, field);
        }

        foreach (var field in new[] { "reservedCash", "unsettledCash", "accruedInterest", "accruedAdvisoryFee", "unpaidAdvisoryFee", "pendingDividends" })
        {
            item.GetProperty(field).GetDecimal().ShouldBe(0m, field);
        }

        foreach (var field in new[] { "closure", "interestAccruedThrough", "advisoryFeeAccruedThrough" })
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        item.GetProperty("reinvestDividends").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task TheItemOfAnAccountOfACustomer_HasTwoNullFundFields()
    {
        var world = await FundWorld.CreateAsync();
        var id = await CustodialHttp.OpenCustodialAsync(world.Admin, world.People.Customer.PublicId);

        var item = await FundAccountHttp.ItemAsync(world.Admin, id);

        item.GetProperty("customerId").GetGuid().ShouldBe(world.People.Customer.PublicId);
        item.GetProperty("managedFundId").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("managedFundName").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Open_TrimsTheName_AndCutsTheDefaultNameTo200()
    {
        var world = await FundWorld.CreateAsync();
        var longName = new string('n', 198);
        var fund = await FundOutsideHttp.InsertFundAsync(world.Tenant.Id, longName, "NZD", "USD");

        var given = await FundAccountHttp.OpenAsync(world.Admin, fund.PublicId, "NZD", "  Cash of the fund  ");
        var standard = await FundAccountHttp.OpenAsync(world.Admin, fund.PublicId, "USD");

        (await FundAccountHttp.FindAsync(given)).Name.ShouldBe("Cash of the fund");
        (await FundAccountHttp.FindAsync(standard)).Name.ShouldBe($"{longName} U");
    }

    [Test]
    public async Task Open_IsRefusedInTheOrderOfTheChecks()
    {
        var world = await FundWorld.CreateAsync("USD");
        await world.OpenAsync();

        // The Tenant takes External accounts only, and the fund has no bank account in NZD: each check comes before the next.
        await SetAllowedCustodyModesAsync(world.Tenant.Id, "External");
        await ShouldRefuseAsync("ZZZ", "Currency", "Currency must be an enabled catalog code.");
        await ShouldRefuseAsync("USD", "Currency", "The fund already has an account in USD.");
        await ShouldRefuseAsync("NZD", "CustodyMode", "The tenant does not allow Custodial accounts.");
        await SetAllowedCustodyModesAsync(world.Tenant.Id, "Custodial,External");
        await ShouldRefuseAsync("NZD", "Currency", "The fund has no active bank account in NZD, so a fund account cannot be opened in NZD.");
        await SetFundStatusAsync(world.FundId, ManagedFundStatus.Closed);
        await ShouldRefuseAsync("ZZZ", string.Empty, Closed);

        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("accounts").GetArrayLength().ShouldBe(1);
        return;

        async Task ShouldRefuseAsync(string currency, string field, string message) =>
            await FundHttp.ShouldRefuseAsync(await FundAccountHttp.PostAsync(world.Admin, world.FundId, new { currency }), field, message);
    }

    [Test]
    public async Task Open_ASecondAccountInACurrency_IsRefused_ClosedOrNot_AndAnotherFundHasItsOwn()
    {
        var world = await FundWorld.CreateAsync("USD");
        var other = await FundOutsideHttp.InsertFundAsync(world.Tenant.Id, "North Growth Fund", "USD");
        var id = await world.OpenAsync();
        (await FundAccountHttp.SetOpenAsync(world.Admin, id, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(
            await FundAccountHttp.PostAsync(world.Admin, world.FundId, new { currency = "USD" }), "Currency", "The fund already has an account in USD.");

        (await world.OpenAsync(fundId: other.PublicId)).ShouldNotBe(id);
    }

    [Test]
    public async Task Open_NeedsABankAccountOfThisFund_NotOfTheTenantAndNotOfAnotherFund()
    {
        var world = await FundWorld.CreateAsync();
        await FundOutsideHttp.InsertFundAsync(world.Tenant.Id, "North Growth Fund", "USD");
        await CustodialHttp.OpenCustodialAsync(world.Admin, world.People.Customer.PublicId);

        await FundHttp.ShouldRefuseAsync(
            await FundAccountHttp.PostAsync(world.Admin, world.FundId, new { currency = "USD" }), "Currency",
            "The fund has no active bank account in USD, so a fund account cannot be opened in USD.");
    }

    [Test]
    public async Task Open_OnAFundOfAnotherTenant_OrAnUnknownFund_Returns404()
    {
        var world = await FundWorld.CreateAsync("USD");
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");

        foreach (var fundId in new[] { world.FundId, Guid.NewGuid() })
        {
            (await FundAccountHttp.PostAsync(other.Admin, fundId, new { currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    // R10.

    [Test]
    public async Task PostAccounts_WithManagedFundId_IsRefused()
    {
        var world = await FundWorld.CreateAsync("USD");

        var response = await AccountHttp.Send(HttpMethod.Post, "/accounts", world.Admin, new
        {
            customerId = world.People.Customer.PublicId, managedFundId = world.FundId, name = "Held elsewhere", type = "Bank",
            custodyMode = "External", currency = "USD"
        });

        await FundHttp.ShouldRefuseAsync(response, "ManagedFundId", "A fund account is opened on its fund.");
    }

    // R13, R14: the reads under an account.

    [Test]
    public async Task TheReadsOfAFundAccount_AnswerAHolderOfManagedFundsRead()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();
        await FundAccountHttp.AddCashAsync(id, 1250.50m, DateTimeOffset.UtcNow.AddDays(-3));

        foreach (var token in new[] { world.Admin, world.Officer, world.System })
        {
            foreach (var read in new[] { "", "/cash-balance", "/holdings", "/deposit-instructions", Valuation, "/valuations", "/performance" })
            {
                var response = await AccountHttp.Send(HttpMethod.Get, $"/accounts/{id}{read}", token);
                response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{read} {await response.Content.ReadAsStringAsync()}");
            }
        }

        (await GetAsync(world, $"/accounts/{id}/cash-balance")).GetProperty("cashBalance").GetDecimal().ShouldBe(1250.50m);
        (await GetAsync(world, $"/accounts/{id}{Valuation}")).GetProperty("cash").GetDecimal().ShouldBe(1250.50m);
        var instructions = await GetAsync(world, $"/accounts/{id}/deposit-instructions");
        instructions.GetProperty("accountNumber").GetString().ShouldBe((await FundOutsideHttp.BankAccountAsync(world.Fund)).AccountNumber);
        instructions.GetProperty("reference").GetString().ShouldBe((await FundAccountHttp.FindAsync(id)).DepositReference!.Value);
    }

    [Test]
    public async Task AFundAccount_HasNoInterestAccrualsAndNoAdvisoryFee()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "USD", new DateOnly(2026, 1, 1), AdvisoryFeeDb.S1);
        await AdvisoryFeeDb.InsertScheduleAsync(
            world.Tenant.Id, "USD", DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(2), AdvisoryFeeDb.S2);

        foreach (var list in new[] { "interest-accruals", "advisory-fee-accruals", "advisory-fee-charges" })
        {
            (await GetAsync(world, $"/accounts/{id}/{list}")).GetProperty("totalCount").GetInt32().ShouldBe(0, list);
        }

        var schedule = await GetAsync(world, $"/accounts/{id}/advisory-fee-schedule");
        schedule.GetProperty("current").ValueKind.ShouldBe(JsonValueKind.Null);
        schedule.GetProperty("upcoming").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task AFundAccount_IsAnAccountThatIsNotTheirs_ForEveryOtherCaller()
    {
        var world = await FundWorld.CreateAsync("USD", "NZD");
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var id = await world.OpenAsync();
        var second = await world.OpenAsync("NZD");
        await FundAccountHttp.AddCashAsync(id, 1000m);
        var instrumentId = await OrderHttp.CreateInstrumentAsync(world.Admin);

        var wrong = new List<string>();
        foreach (var (caller, token) in new[] { ("Adviser", world.Adviser), ("Customer", world.Customer), ("Other TenantAdmin", other.Admin) })
        {
            var routes = RoutesOf(id, second, instrumentId).Zip(RoutesOf(Guid.NewGuid(), Guid.NewGuid(), instrumentId));
            foreach (var ((method, route, body), unknown) in routes)
            {
                // The answer of an id that no account has: 404, or the 403 of a caller who may not call the route at all.
                var answer = await SendAsync(method, route, token, body);
                var expected = (await SendAsync(method, unknown.Route, token, unknown.Body)).StatusCode;
                if (answer.StatusCode != expected
                    || !(answer.StatusCode == HttpStatusCode.NotFound
                         || (method != HttpMethod.Get && answer.StatusCode == HttpStatusCode.Forbidden)))
                {
                    wrong.Add($"{caller} {method} {route}: {answer.StatusCode}, {expected} {await answer.Content.ReadAsStringAsync()}");
                }
            }
        }

        wrong.ShouldBeEmpty();
    }

    [Test]
    public async Task AWriteOnAFundAccount_NeedsManagedFundsManageBesideThePermissionOfItsRoute()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();
        var rowVersion = await FundAccountHttp.RowVersionAsync(world.Admin, id);

        foreach (var (method, route, body) in new (HttpMethod, string, object)[]
                 {
                     (HttpMethod.Put, $"/accounts/{id}", new { name = "Renamed", rowVersion }),
                     (HttpMethod.Post, $"/accounts/{id}/close", new { rowVersion }),
                     (HttpMethod.Post, $"/accounts/{id}/reopen", new { rowVersion })
                 })
        {
            // A SystemAdmin holds accounts.manage and not managed-funds.manage; a ComplianceOfficer holds neither.
            (await AccountHttp.Send(method, route, world.System, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, route);
            (await AccountHttp.Send(method, route, world.Officer, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, route);
        }

        (await FundAccountHttp.RowVersionAsync(world.Admin, id)).ShouldBe(rowVersion);
    }

    // R14: the list.

    [Test]
    public async Task List_HasAFundAccountOnlyWithManagedFundId_SortedByCurrency()
    {
        var world = await FundWorld.CreateAsync("USD", "NZD", "AUD");
        var other = await FundOutsideHttp.InsertFundAsync(world.Tenant.Id, "North Growth Fund", "USD");
        var usd = await world.OpenAsync("USD", "A first by name");
        var nzd = await world.OpenAsync("NZD", "B second by name");
        var aud = await world.OpenAsync("AUD", "C third by name");
        await world.OpenAsync(fundId: other.PublicId);
        var customers = await CustodialHttp.OpenCustodialAsync(world.Admin, world.People.Customer.PublicId);

        foreach (var (token, tenant) in new[] { (world.Admin, ""), (world.Officer, ""), (world.System, $"&tenantId={world.Tenant.PublicId}") })
        {
            Ids(await FundAccountHttp.ListAsync(token, $"?managedFundId={world.FundId}{tenant}")).ShouldBe([aud, nzd, usd]);
            Ids(await FundAccountHttp.ListAsync(token, $"?pageSize=100{tenant}")).ShouldBe([customers]);
        }

        Ids(await FundAccountHttp.ListAsync(world.Admin, "?search=second")).ShouldBeEmpty();
        Ids(await FundAccountHttp.ListAsync(world.Admin, $"?managedFundId={world.FundId}&search=second")).ShouldBe([nzd]);
        Ids(await FundAccountHttp.ListAsync(world.Admin, $"?managedFundId={world.FundId}&page=2&pageSize=2")).ShouldBe([usd]);
        var reference = (await FundAccountHttp.FindAsync(usd)).DepositReference!.Value;
        Ids(await FundAccountHttp.ListAsync(world.Admin, $"?depositReference={reference}")).ShouldBeEmpty();
        Ids(await FundAccountHttp.ListAsync(world.Admin, $"?managedFundId={world.FundId}&depositReference={reference}")).ShouldBe([usd]);
        var item = (await FundAccountHttp.ListAsync(world.Admin, $"?managedFundId={world.FundId}")).GetProperty("items")[0];
        item.GetProperty("managedFundName").GetString().ShouldBe("North Balanced Fund");
        item.GetProperty("customerId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task List_OfAFundTheCallerCannotSee_IsEmpty()
    {
        var world = await FundWorld.CreateAsync("USD");
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await world.OpenAsync();

        foreach (var token in new[] { world.Adviser, world.Customer, other.Admin })
        {
            (await FundAccountHttp.ListAsync(token, $"?managedFundId={world.FundId}")).GetProperty("totalCount").GetInt32().ShouldBe(0);
        }

        (await FundAccountHttp.ListAsync(world.Admin, $"?managedFundId={Guid.NewGuid()}")).GetProperty("totalCount").GetInt32().ShouldBe(0);
        await FundHttp.ShouldRefuseAsync(
            await AccountHttp.Send(
                HttpMethod.Get, $"/accounts?managedFundId={world.FundId}&customerId={world.People.Customer.PublicId}", world.Admin),
            "ManagedFundId", "ManagedFundId cannot be combined with CustomerId.");
    }

    // R15, leg-accounts R7: the Transactions of a fund account.

    [Test]
    public async Task ATransactionOfAFundAccount_NamesTheFund_AndIsHiddenFromEveryOtherCaller()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();
        await FundAccountHttp.AddCashAsync(id, 5000m);
        var instrumentId = await OrderHttp.CreateInstrumentAsync(world.Admin);
        var buy = await OrderHttp.InsertHoldingAsync(id, instrumentId, 10m);

        foreach (var token in new[] { world.Admin, world.Officer })
        {
            var item = await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, $"/transactions/{buy}", token), HttpStatusCode.OK);
            foreach (var leg in new[] { item.GetProperty("cash")[0], item.GetProperty("security")[0] })
            {
                leg.GetProperty("accountId").GetGuid().ShouldBe(id);
                leg.GetProperty("customerId").ValueKind.ShouldBe(JsonValueKind.Null);
                leg.GetProperty("customerName").ValueKind.ShouldBe(JsonValueKind.Null);
                leg.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
                leg.GetProperty("managedFundName").GetString().ShouldBe("North Balanced Fund");
            }

            (await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, $"/transactions?accountId={id}", token), HttpStatusCode.OK))
                .GetProperty("totalCount").GetInt32().ShouldBe(2);
        }

        (await AccountHttp.Send(HttpMethod.Get, $"/transactions/{buy}", world.Adviser)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, $"/transactions?accountId={id}", world.Adviser), HttpStatusCode.OK))
            .GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    // R14: rename, close, reopen.

    [Test]
    public async Task Rename_ChangesTheName()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();

        var response = await AccountHttp.Send(HttpMethod.Put, $"/accounts/{id}", world.Admin,
            new { name = "US cash and shares", rowVersion = await FundAccountHttp.RowVersionAsync(world.Admin, id) });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await FundAccountHttp.FindAsync(id)).Name.ShouldBe("US cash and shares");
    }

    [Test]
    public async Task Close_IsAPlainClose_AndReopenNeedsAnOpenFund()
    {
        var world = await FundWorld.CreateAsync("USD");
        var id = await world.OpenAsync();

        var close = await FundAccountHttp.SetOpenAsync(world.Admin, id, open: false);
        close.StatusCode.ShouldBe(HttpStatusCode.NoContent, await close.Content.ReadAsStringAsync());
        (await FundAccountHttp.FindAsync(id)).Status.ShouldBe(AccountStatus.Closed);

        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundHttp.ShouldRefuseAsync(await FundAccountHttp.SetOpenAsync(world.Admin, id, open: true), string.Empty, Closed);
        (await FundAccountHttp.FindAsync(id)).Status.ShouldBe(AccountStatus.Closed);

        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var reopen = await FundAccountHttp.SetOpenAsync(world.Admin, id, open: true);
        reopen.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reopen.Content.ReadAsStringAsync());
        (await FundAccountHttp.FindAsync(id)).Status.ShouldBe(AccountStatus.Open);
    }

    [Test]
    public async Task Close_IsRefused_WithCash_AHolding_ALiveOrderOrAPendingEntitlement()
    {
        var world = await FundWorld.CreateAsync("USD", "NZD", "AUD");
        var instrumentId = await OrderHttp.CreateInstrumentAsync(world.Admin);
        var withCash = await world.OpenAsync();
        await FundAccountHttp.AddCashAsync(withCash, 100m);
        await ShouldRefuseAsync(withCash, "Cannot close an account while the cash balance is not zero.");

        // All the cash is in the holding now.
        await OrderHttp.InsertHoldingAsync(withCash, instrumentId, 1m, 100m);
        await ShouldRefuseAsync(withCash, "Cannot close an account while a holding remains.");

        var withOrder = await world.OpenAsync("NZD");
        await FundAccountHttp.AddOrderAsync(withOrder, instrumentId);
        await ShouldRefuseAsync(withOrder, "Cannot close an account while it has an open order.");

        var withDividend = await world.OpenAsync("AUD");
        var dividendId = await CorporateActionHttp.CreateAsync(world.Admin, CorporateActionHttp.DividendBody(instrumentId));
        await FundAccountHttp.AddEntitlementAsync(withDividend, dividendId);
        await ShouldRefuseAsync(withDividend, "Cannot close an account while a dividend waits to be posted.");
        return;

        async Task ShouldRefuseAsync(Guid accountId, string message)
        {
            await FundHttp.ShouldRefuseAsync(await FundAccountHttp.SetOpenAsync(world.Admin, accountId, open: false), string.Empty, message);
            (await FundAccountHttp.FindAsync(accountId)).Status.ShouldBe(AccountStatus.Open);
        }
    }

    [Test]
    public async Task CloseAFund_WaitsForAnAccountThatIsBeingOpened()
    {
        var world = await FundWorld.CreateAsync("USD");
        var rowVersion = await FundHttp.RowVersionAsync(world.Admin, world.FundId);

        // Two requests that each pass their check alone: one of them must see the other's row.
        var open = FundAccountHttp.PostAsync(world.Admin, world.FundId, new { currency = "USD" });
        var close = AccountHttp.Send(HttpMethod.Post, $"{FundHttp.Path}/{world.FundId}/close", world.SecondAdmin, new { rowVersion });
        var answers = await Task.WhenAll(open, close);

        answers.Count(row => row.IsSuccessStatusCode).ShouldBe(1);
        var fund = await FundHttp.GetAsync(world.Admin, world.FundId);
        (fund.GetProperty("status").GetString(), fund.GetProperty("accounts").GetArrayLength())
            .ShouldBeOneOf(("Open", 1), ("Closed", 0));
    }

    /// <summary>The routes that name an Account, with a body that the validator of the route lets through.</summary>
    private static IEnumerable<(HttpMethod Method, string Route, object? Body)> RoutesOf(Guid id, Guid second, Guid instrumentId)
    {
        const string rowVersion = "AAAAAAAAB9E=";
        foreach (var read in new[]
                 {
                     "", "/cash-balance", "/holdings", "/deposit-instructions", Valuation, "/valuations", "/performance", "/interest-accruals",
                     "/advisory-fee-accruals", "/advisory-fee-schedule", "/advisory-fee-charges", "/closures", "/portfolio"
                 })
        {
            yield return (HttpMethod.Get, $"/accounts/{id}{read}", null);
        }

        yield return (HttpMethod.Put, $"/accounts/{id}", new { name = "Renamed", rowVersion });
        yield return (HttpMethod.Post, $"/accounts/{id}/close", new { rowVersion });
        yield return (HttpMethod.Post, $"/accounts/{id}/reopen", new { rowVersion });
        yield return (HttpMethod.Put, $"/accounts/{id}/dividend-reinvestment", new { reinvest = true, rowVersion });
        yield return (HttpMethod.Post, $"/accounts/{id}/closures", new { nominatedBankAccountId = Guid.NewGuid(), memo = "Leaving" });
        yield return (HttpMethod.Post, $"/accounts/{id}/rebalance", null);
        yield return (HttpMethod.Post, "/orders", OrderHttp.Body(id, instrumentId, "Buy", 1m));
        yield return (HttpMethod.Post, "/orders/preview", OrderHttp.Body(id, instrumentId, "Buy", 1m));
        yield return (HttpMethod.Post, "/withdrawals", new { accountId = id, nominatedBankAccountId = Guid.NewGuid(), amount = 10m });
        yield return (HttpMethod.Post, "/transactions/transfer", new { fromAccountId = id, toAccountId = second, amount = 10m });
        yield return (HttpMethod.Post, "/transactions/fx", new { fromAccountId = id, toAccountId = second, sellAmount = 10m });
        yield return (HttpMethod.Post, "/transactions/fx/quote", new { fromAccountId = id, toAccountId = second, sellAmount = 10m });
        yield return (HttpMethod.Post, "/transactions/transfer-in", new { accountId = id, amount = 10m });
        yield return (HttpMethod.Post, "/transactions/dividend", new { accountId = id, instrumentId, quantity = 1m, grossAmount = 10m, taxSource = "Foreign" });
        yield return (HttpMethod.Post, "/adjustment-requests", new { accountId = id, reason = "EntryError", memo = "Wrong", amount = 1m });
    }

    private static Task<HttpResponseMessage> SendAsync(HttpMethod method, string route, string token, object? body) =>
        TransactionHttp.Send(method, route, token, body, Guid.NewGuid());

    private static async Task<JsonElement> GetAsync(FundWorld world, string route) =>
        await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, route, world.Admin), HttpStatusCode.OK);

    private static IEnumerable<Guid> Ids(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("id").GetGuid());

    private static async Task SetFundStatusAsync(Guid fundId, ManagedFundStatus status)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ManagedFunds] SET [Status] = {(int)status} WHERE [PublicId] = {fundId}");
    }

    private static async Task SetAllowedCustodyModesAsync(int tenantId, string modes)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(row => row.Id == tenantId);
        tenant.SetAllowedCustodyModes(modes.Split(',').Select(Enum.Parse<CustodyMode>).ToArray());
        await db.SaveChangesAsync();
    }
}
