using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>A unit holder of the example, with the one Custodial account they deal on.</summary>
internal sealed record PricingErrorHolder(User Person, Guid AccountId);

/// <summary>
/// The example of docs/features/fund-pricing-errors.md §1.1, six years early: June 2021 has the weekdays of June 2027, and every
/// day of it is final. The fund starts on Monday 06-07 at a launch price of 1.1000 with 1,001,508.1781 units, and pays a management
/// fee of 1% a year from 06-08. It holds 1,000 <c>KORU.SIM</c>, which consolidates 10 for 1 on 06-08 and is entered on 06-11, so the
/// prices of 06-08 and 06-09 are 1.1059 and 1.1078 where 1.1005 and 1.1025 are right. Its cash makes every net asset value of the
/// example come out to the cent.
/// </summary>
internal sealed record PricingErrorWorld(
    FundWorld Fund, Guid CashAccountId, Guid KoruId, PricingErrorHolder Sam, PricingErrorHolder Taylor, PricingErrorHolder Jordan,
    PricingErrorHolder Riley, PricingErrorHolder Casey)
{
    /// <summary>What each of the two days had too much.</summary>
    public const decimal Overstatement = 5_400.00m;

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    public string SecondAdmin => Fund.SecondAdmin;

    public static DateOnly June(int day) => new(2021, 6, day);

    /// <summary>The five deals of the two days, dealt, and the consolidation not entered.</summary>
    public static async Task<PricingErrorWorld> BeforeTheEntryAsync(
        decimal minimumCompensation = 5.00m, string name = "North Advisory", string code = "north-advisory")
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD");
        await FundValuationDb.StartOnAsync(fund.FundId, June(7));
        var cash = await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", June(7), 1_101_590.34m);
        var koru = await CustodialHttp.CreateInstrumentAsync(fund.Admin, "KORU.SIM", "NZD", price: null);
        await PostedBeforeTheEntryCheck.InsertSecurityAsync(cash, "StockIn", koru, 1_000m, FundValuationDb.At(June(7)).ToString("o"), cost: 600m);
        await CorporateActionHttp.AddPriceAsync(koru, June(7), 0.60m);
        for (var day = June(8); day <= June(30); day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                await CorporateActionHttp.AddPriceAsync(koru, day, 6.00m);
            }
        }

        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId, new { launchPrice = 1.1000m, minimumCompensationAmount = minimumCompensation });
        await FundChargeDb.AddRateAsync(fund.FundId, June(8), 1m);
        await ValuationRunDb.RunAsync(fund.Tenant.Id, June(7));

        async Task<PricingErrorHolder> HolderAsync(string person, decimal cashAmount = 0m, decimal units = 0m)
        {
            var customer = await TestApp.CreatePersonAsync(
                UserRole.Customer, person, $"{person.Split(' ')[0].ToLowerInvariant()}@{code}.example", "Password1!", fund.Tenant.Id,
                fund.People.Adviser.Id);
            var account = await CustodialHttp.OpenCustodialAsync(fund.Admin, customer.PublicId, $"{person.Split(' ')[0]} custodial NZD", "NZD");
            await ValuationRunDb.SetCreatedAsync(account, June(8));
            if (cashAmount > 0m)
            {
                await FundAccountHttp.AddCashAsync(account, cashAmount, FundValuationDb.At(June(8), 1));
            }

            if (units > 0m)
            {
                await FundUnitDb.IssueAsync(fund.FundId, account, June(7), units);
            }

            return new PricingErrorHolder(customer, account);
        }

        var world = new PricingErrorWorld(
            fund, cash, koru, await HolderAsync("Sam Patel", 20_000m), await HolderAsync("Taylor Reid", 3_000m),
            await HolderAsync("Jordan Lee", units: 60_000m), await HolderAsync("Riley Chen", 500m), await HolderAsync("Casey Wong", units: 40_000m));
        await HolderAsync("Morgan Hale", units: 901_508.1781m);
        await DealingDb.ApplyAsync(world.FundId, world.Sam.AccountId, 20_000m, June(8));
        await DealingDb.ApplyAsync(world.FundId, world.Taylor.AccountId, 3_000m, June(8));
        await DealingDb.RedeemAsync(world.FundId, world.Jordan.AccountId, RedemptionForm.Units, 5_000m, June(8));
        await DealingDb.ApplyAsync(world.FundId, world.Riley.AccountId, 500m, June(9));
        await DealingDb.RedeemAsync(world.FundId, world.Casey.AccountId, RedemptionForm.All, null, June(9));
        await world.ChangeAsync(June(9), 1_950.53m);
        await world.RunAsync(June(9));
        return world;
    }

    /// <summary>The world on Monday 06-21: the consolidation entered, Taylor's units redeemed at the price of 06-14, and every day
    /// through Thursday 06-17 priced and dealt.</summary>
    public static async Task<PricingErrorWorld> CreateAsync(
        decimal minimumCompensation = 5.00m, string name = "North Advisory", string code = "north-advisory")
    {
        var world = await BeforeTheEntryAsync(minimumCompensation, name, code);
        await world.ConsolidateAsync();
        await DealingDb.RedeemAsync(world.FundId, world.Taylor.AccountId, RedemptionForm.All, null, June(14));
        await world.RunAsync(June(17));
        return world;
    }

    public Task<ValuationRun> RunAsync(DateOnly through) => ValuationRunDb.RunAsync(Fund.Tenant.Id, through);

    /// <summary>Moves the cash of the fund, and so its net asset value, on a day.</summary>
    public Task ChangeAsync(DateOnly day, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(
            CashAccountId, amount > 0m ? "TransferIn" : "TransferOut", amount, FundValuationDb.At(day).ToString("o"));

    /// <summary>The consolidation, entered by hand and posted on Friday 06-11 at 15:00: no route enters an ex-date that far
    /// back.</summary>
    public async Task ConsolidateAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == CashAccountId);
        var koru = await db.Instruments.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == KoruId);
        var (at, ratio) = (FundValuationDb.At(June(11), 15), new CorporateActionRatio(1, 10));
        var action = CorporateAction.Enter(
            account.TenantId, koru.Id, CorporateActionKind.Consolidation, ratio, June(8), null, null, null);
        action.CreatedBy = "test";
        action.MakeEffective(at);
        db.CorporateActions.Add(action);
        await db.SaveChangesAsync();
        var posting = Transaction.PostCorporateAction(
            account.TenantId, account.Id, koru.Id, "NZD", CorporateActionKind.Consolidation, ratio, June(8), null, null, 1_000m, 100m, at,
            TransactionSource.CorporateAction(action.PublicId));
        posting.CreatedBy = "test";
        posting.SecurityLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(posting);
        await db.SaveChangesAsync();
        (await db.Holdings.IgnoreQueryFilters().Where(row => row.AccountId == account.Id && row.InstrumentId == koru.Id)
            .ExecuteUpdateAsync(row => row.SetProperty(holding => holding.Quantity, 100m))).ShouldBe(1);
    }
}
