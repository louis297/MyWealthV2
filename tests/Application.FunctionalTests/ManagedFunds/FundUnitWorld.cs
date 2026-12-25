using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// The fund units test world (docs/features/fund-units.md §10): the managed funds world, whose fund starts on a Monday of
/// the past with 1,000,000.00 NZD on an account opened that day. Unless it is asked not to, the fund has the unit
/// <c>NBF</c> with a launch price of 1.0000 and the starting settings: Monday to Friday, 4 decimals, a limit of 5%.
/// </summary>
internal sealed record FundUnitWorld(FundWorld Fund, Guid CashAccountId)
{
    /// <summary>The latest Monday whose next week has its Friday on or before the last final day: the 1 February of the
    /// example of §1.1.</summary>
    public static DateOnly Monday
    {
        get
        {
            var day = FundValuationDb.Last.AddDays(-11);
            return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        }
    }

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    public string SecondAdmin => Fund.SecondAdmin;

    /// <summary>The day <paramref name="index"/> days after the Monday.</summary>
    public static DateOnly Day(int index) => Monday.AddDays(index);

    public static async Task<FundUnitWorld> CreateAsync(
        bool unit = true, object? settings = null, string name = "North Advisory", string code = "north-advisory")
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD", "USD");
        await FundValuationDb.StartOnAsync(fund.FundId, Monday);
        var cash = await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Monday, 1_000_000m);
        if (unit)
        {
            await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId, settings);
        }

        return new FundUnitWorld(fund, cash);
    }

    public Task<ValuationRun> RunAsync(int day) => ValuationRunDb.RunAsync(Fund.Tenant.Id, Day(day));

    /// <summary>Moves the cash of the fund, and so its net asset value, on a day.</summary>
    public Task ChangeAsync(int day, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(
            CashAccountId, amount > 0m ? "TransferIn" : "TransferOut", amount, FundValuationDb.At(Day(day)).ToString("o"));

    /// <summary>An amount in another currency on the fund from a day on. Without a rate row it is left out of the fund
    /// valuation, which is then incomplete.</summary>
    public Task<Guid> AddDollarsAsync(int day, decimal amount) => FundValuationDb.AddAccountAsync(FundId, "USD", Day(day), amount);

    /// <summary>A Custodial account of Ned in the currency of the fund, opened on the Tuesday, with no unit.</summary>
    public async Task<Guid> OpenHolderAsync(string name = "Units")
    {
        var id = await CustodialHttp.OpenCustodialAsync(Admin, Fund.People.Customer.PublicId, name, "NZD");
        await ValuationRunDb.SetCreatedAsync(id, Day(1));
        return id;
    }

    /// <summary>The Monday priced at the launch price, and then 1,000,000 units issued at it to a new account of Ned.</summary>
    public async Task<Guid> LaunchAsync()
    {
        await RunAsync(0);
        var holder = await OpenHolderAsync();
        await FundUnitDb.IssueAsync(FundId, holder, Monday, 1_000_000m);
        return holder;
    }
}
