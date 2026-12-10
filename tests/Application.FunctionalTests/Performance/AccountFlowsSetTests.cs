using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.TaxYears;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>
/// Funds-under-management-report R6, R20 (account-performance §7): the legs of a set of accounts read at once are the
/// legs each account answers on its own, each with its account, in a number of queries that does not grow with the
/// accounts.
/// </summary>
[Parallelizable]
public class AccountFlowsSetTests : TestBase
{
    private static DateOnly Apr(int day) => new(2026, 4, day);

    [Test]
    public async Task ASetOfAccounts_GivesTheLegsOfEachSlice_WithItsAccount_AsEachAccountReadsThemOnItsOwn()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD");
        var n2 = await OpenAsync(token, customer.PublicId, "NZD", "Savings");
        var u1 = await OpenAsync(token, customer.PublicId, "USD", "Dollars");
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);
        await PostAsync(token, Cash(n1, "Opening", 5_000.00m, Iso(Apr(1), 9)));
        var deposit = await PostAsync(token, Cash(n1, "TransferIn", 1_000.00m, Iso(Apr(2), 9)));
        await PostAsync(token, Cash(n2, "TransferIn", 70.00m, Iso(new DateOnly(2026, 3, 30), 9)));
        await TransferAsync(token, n1, n2, 300.00m, At(Apr(3), 9));
        await ConvertAsync(token, n1, u1, 1_700.00m, 1_000.00m, At(Apr(4), 9));
        await ReverseAsync(token, deposit, At(Apr(5), 9));
        await PostAdvisoryFeeAsync(n1, 12.30m, At(Apr(5), 3));
        await PostAsync(token, TaxYearHttp.Security(u1, "StockIn", bbb, 10m, Iso(Apr(6), 9), 900.00m));
        await PostAsync(token, Cash(u1, "TransferOut", -100.00m, Iso(Apr(11), 9)));
        await StoreAsync(u1, [new Day(Apr(6), 2_500.00m, true, new Line(bbb, 10m, 1_500.00m))]);

        var accounts = await AccountsAsync(n1, n2, u1);
        IReadOnlyList<AccountFlowSlice> slices =
        [
            new(accounts[n1], Apr(1), Apr(10), false),
            new(accounts[n2], Apr(1), Apr(10), true),
            new(accounts[u1], Apr(3), Apr(10), false)
        ];

        var expected = new List<ReturnFlow>();
        foreach (var slice in slices)
        {
            var own = await FlowsAsync(slice.Account.PublicId, slice.From, slice.To, slice.FromFirstDay);
            expected.AddRange(own.Select(flow => flow with
            {
                AccountId = slice.Account.PublicId,
                Currency = slice.Account.Currency,
                AccountAmount = flow.Amount
            }));
        }

        var read = await ReadSetAsync(slices);

        // N1: the opening, the deposit, the transfer, the conversion, the reversal and the fee; N2: the deposit of 30 March
        // on its first day and the transfer; U1: the conversion and the securities in, not the payment of 11 April.
        expected.Count.ShouldBe(10);
        read.ShouldBe(expected, ignoreOrder: true);
        read.Select(flow => flow.BookedAt).ShouldBeInOrder();
        read.Where(flow => flow.AccountId == n2).Select(flow => (flow.Date, flow.AccountAmount))
            .ShouldBe([(Apr(1), 70.00m), (Apr(3), 300.00m)]);
        read.Single(flow => flow.InstrumentId == bbb).Amount.ShouldBe(1_500.00m);
    }

    [Test]
    public async Task TheNumberOfQueries_DoesNotGrowWithTheAccounts()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);
        var ids = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            var id = await OpenAsync(token, customer.PublicId, "USD", $"Account {i}");
            var deposit = await PostAsync(token, Cash(id, "TransferIn", 1_000.00m + i, Iso(Apr(2), 9)));
            await PostAsync(token, TaxYearHttp.Security(id, "StockIn", bbb, 10m, Iso(Apr(3), 9), 900.00m));
            await ReverseAsync(token, deposit, At(Apr(4), 9));
            await StoreAsync(id,
            [
                new Day(Apr(3), 2_500.00m, true, new Line(bbb, 10m, 1_500.00m)),
                new Day(Apr(4), 1_500.00m, true, new Line(bbb, 10m, 1_500.00m))
            ]);
            ids.Add(id);
        }

        var accounts = await AccountsAsync([.. ids]);
        var two = await CountAsync(ids.Take(2).Select(id => new AccountFlowSlice(accounts[id], Apr(1), Apr(5), false)).ToList());
        var six = await CountAsync(ids.Select(id => new AccountFlowSlice(accounts[id], Apr(1), Apr(5), false)).ToList());

        // Each account: the deposit, the securities in, valued from their stored line, and the reversal of the deposit.
        two.Flows.ShouldBe(6);
        six.Flows.ShouldBe(18);
        six.Commands.ShouldBe(two.Commands);
        two.Commands.ShouldBeGreaterThan(0);
    }

    private static async Task<Dictionary<Guid, Account>> AccountsAsync(params Guid[] ids)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => ids.Contains(row.PublicId))
            .ToDictionaryAsync(row => row.PublicId);
    }

    private static async Task<IReadOnlyList<ReturnFlow>> ReadSetAsync(IReadOnlyList<AccountFlowSlice> slices)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAccountFlows>().ReadForAccountsAsync(slices, CancellationToken.None);
    }

    private static async Task<(int Flows, int Commands)> CountAsync(IReadOnlyList<AccountFlowSlice> slices)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        using var counter = SqlCommandCounter.Start(db);
        var flows = await scope.ServiceProvider.GetRequiredService<IAccountFlows>().ReadForAccountsAsync(slices, CancellationToken.None);
        return (flows.Count, counter.Count);
    }
}
