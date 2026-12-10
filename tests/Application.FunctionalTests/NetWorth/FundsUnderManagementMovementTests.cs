using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>Funds-under-management-report §1.1, R2–R18: the movement of the firm of the worked example.</summary>
[Parallelizable]
public class FundsUnderManagementMovementTests : TestBase
{
    private static (decimal Total, bool Complete, int Customers, int Accounts) EndOf(MovementEnd end) =>
        (end.Day.Total, end.Day.Complete, end.Customers, end.Day.Accounts);

    [Test]
    public async Task TheFirm_StartsAndEndsAtItsFoldedDays_AndItsLinesAddUp()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        (read.ReportingCurrency, read.From, read.To, read.DayCount).ShouldBe(("NZD", Jun(15), Jul(5), 21));
        read.Start.Day.Date.ShouldBe(Jun(14));
        EndOf(read.Start).ShouldBe((25_000.00m, true, 1, 1));
        read.End.Day.Date.ShouldBe(Jul(5));
        EndOf(read.End).ShouldBe((83_371.58m, true, 2, 3));
        read.Amounts.ShouldBe(new MovementAmounts(
            MoneyIn: 63_460.00m,
            MoneyOut: 7_000.00m,
            NetFlow: 56_460.00m,
            WithholdingTax: 0.00m,
            AdvisoryFees: 35.51m,
            TradeFees: 47.25m,
            Fees: 82.76m,
            Income: 0.00m,
            ForeignTax: 0.00m,
            Gain: 1_911.58m,
            GainBeforeAdvisoryFees: 1_947.09m));
        (read.Start.Day.Total + read.Amounts.MoneyIn - read.Amounts.MoneyOut + read.Amounts.GainBeforeAdvisoryFees - read.Amounts.AdvisoryFees)
            .ShouldBe(read.End.Day.Total);
    }

    [Test]
    public async Task EachCurrency_AddsUpInItsOwnCurrency_WithTheConversionExchangedOnBothRows()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        read.Currencies.ShouldBe(
        [
            new MovementCurrency("NZD", 25_000.00m, 62_262.25m, 60_000.00m, 7_000.00m, -17_000.00m, 28.15m, 1_262.25m, 1_290.40m),
            new MovementCurrency("USD", 0.00m, 12_145.76m, 2_000.00m, 0.00m, 9_860.00m, 4.24m, 285.76m, 290.00m)
        ]);
        foreach (var row in read.Currencies)
        {
            (row.StartTotal + row.MoneyIn - row.MoneyOut + row.Internal + row.GainBeforeAdvisoryFees - row.AdvisoryFees).ShouldBe(row.EndTotal);
        }
    }

    [Test]
    public async Task EachAdviser_HasTheMovementOfTheirCustomers_AndTheirPaymentsAndFeesAddUpToTheFirms()
    {
        var world = await MovementWorld.CreateAsync();
        var cleo = await TestApp.CreatePersonAsync(UserRole.Adviser, "Cleo Adviser", "cleo@north.example", "Password1!", world.Tenant.Id);
        var later = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cal Customer", "cal@north.example", "Password1!", world.Tenant.Id, cleo.Id);
        await OpenCustodialAsync(world.Token, later.PublicId, "NZD", Jul(10));

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        read.ByAdviser.Select(entry => (entry.AdviserId, entry.Name, entry.Start, entry.End)).ShouldBe(
        [
            (world.A.Adviser.PublicId, world.A.Adviser.Name, new MovementAdviserEnd(0.00m, true, 0, 0), new MovementAdviserEnd(59_961.58m, true, 1, 2)),
            (world.Ben.PublicId, "Ben Adviser", new MovementAdviserEnd(25_000.00m, true, 1, 1), new MovementAdviserEnd(23_410.00m, true, 1, 1))
        ]);
        read.ByAdviser[0].Amounts.ShouldBe(new MovementAmounts(
            63_460.00m, 5_000.00m, 58_460.00m, 0.00m, 25.11m, 47.25m, 72.36m, 0.00m, 0.00m, 1_501.58m, 1_526.69m));
        read.ByAdviser[1].Amounts.ShouldBe(new MovementAmounts(
            0.00m, 2_000.00m, -2_000.00m, 0.00m, 10.40m, 0.00m, 10.40m, 0.00m, 0.00m, 410.00m, 420.40m));
        read.ByAdviser.Sum(entry => entry.Amounts.MoneyIn).ShouldBe(read.Amounts.MoneyIn);
        read.ByAdviser.Sum(entry => entry.Amounts.MoneyOut).ShouldBe(read.Amounts.MoneyOut);
        read.ByAdviser.Sum(entry => entry.Amounts.AdvisoryFees).ShouldBe(read.Amounts.AdvisoryFees);
    }

    [Test]
    public async Task AReassignedCustomer_TakesTheirWholePeriodToTheAdviserOfNow()
    {
        var world = await MovementWorld.CreateAsync();
        await ReassignAsync(world.CustomerB.Id, world.A.Adviser.Id);

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        var entry = read.ByAdviser.ShouldHaveSingleItem();
        entry.AdviserId.ShouldBe(world.A.Adviser.PublicId);
        (entry.Start, entry.End).ShouldBe((new MovementAdviserEnd(25_000.00m, true, 1, 1), new MovementAdviserEnd(83_371.58m, true, 2, 3)));
        entry.Amounts.ShouldBe(read.Amounts);
    }

    [Test]
    public async Task TheScopeOfOneAdviser_HasNoEntryPerAdviser()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5), adviserId: world.Ben.Id);

        read.ByAdviser.ShouldBeEmpty();
        (read.Start.Day.Total, read.End.Day.Total, read.Amounts.Gain).ShouldBe((25_000.00m, 23_410.00m, 410.00m));
    }

    [Test]
    public async Task TheLargestPayments_AreSingleLegs_WithTheirCustomerAndTransaction_AndNoInternalMovementOrFee()
    {
        var world = await MovementWorld.CreateAsync();
        var (a, b) = (world.A.Customer, world.CustomerB);
        var (ann, ben) = (world.A.Adviser.PublicId, world.Ben.PublicId);

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        var t = world.A.T;
        read.LargestFlows.In.Select(Row).ShouldBe(
        [
            (Jun(15), t["T1"], "TransferIn", a.PublicId, a.Name, world.A.N1, "N1", ann, "NZD", 60_000.00m, 60_000.00m),
            (Jun(22), t["T5"], "TransferIn", a.PublicId, a.Name, world.A.U1, "U1", ann, "USD", 2_000.00m, 3_460.00m)
        ]);
        read.LargestFlows.Out.Select(Row).ShouldBe(
        [
            (Jun(29), t["T6"], "TransferOut", a.PublicId, a.Name, world.A.N1, "N1", ann, "NZD", -5_000.00m, -5_000.00m),
            (Jun(24), world.W1, "TransferOut", b.PublicId, b.Name, world.M1, "M1", ben, "NZD", -2_000.00m, -2_000.00m)
        ]);
        read.LargestFlows.In.Concat(read.LargestFlows.Out).ShouldAllBe(flow => flow.InstrumentId == null && flow.Quantity == null);
        read.LargestFlows.NotValued.ShouldBe(0);
    }

    [Test]
    public async Task TheLargestPayments_AreTheTenGreatest_TheEarlierFirstAmongEqualValues()
    {
        var (tenant, _, customer, tokens) = await Accounts.AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await OpenAsync(token, customer.PublicId, "NZD");
        var deposits = new List<Guid>();
        for (var i = 0; i < 12; i++)
        {
            var amount = i == 11 ? 500.00m : 100.00m;
            deposits.Add(await Valuations.ValuationHttp.PostAsync(token, Valuations.ValuationHttp.Cash(
                account, "TransferIn", amount, Performance.PerformanceDb.Iso(Jun(16), 1 + i))));
        }

        await MakeCustodialAsync(account, Jun(15));
        await StoreDaysAsync(account, Jun(15), Jun(16), 1_600.00m);

        var read = await MovementWorld.ReadAsync(tenant.Id, Jun(16), Jun(16));

        read.LargestFlows.In.Select(flow => flow.TransactionId).ShouldBe([deposits[11], .. deposits.Take(9)]);
        read.LargestFlows.Out.ShouldBeEmpty();
    }

    [Test]
    public async Task EachDay_HasTheSeriesOfTheScope_WhatWasPaidOnIt_AndTheStartValuePlusTheNetMoneyIn()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5));

        read.Days.Select(day => day.Day.Date).ShouldBe(Enumerable.Range(0, 21).Select(i => Jun(15).AddDays(i)));
        DayOf(read, Jun(15)).ShouldBe((60_000.00m + 25_000.00m, true, 2, 60_000.00m, 0.00m, 0.00m, 85_000.00m));
        DayOf(read, Jun(29)).ShouldBe((61_650.00m, false, 3, 0.00m, 5_000.00m, 0.00m, 81_460.00m));
        DayOf(read, Jul(2)).Item6.ShouldBe(35.51m);
        DayOf(read, Jul(5)).ShouldBe((83_371.58m, true, 3, 0.00m, 0.00m, 0.00m, 81_460.00m));
        (read.Days[^1].Day.Total - read.Days[^1].Contributed).ShouldBe(read.Amounts.Gain);
    }

    [Test]
    public async Task TheRoute_AnswersTheWorkedExample_AndItsDaysAreTheSeriesOfTheSameDays()
    {
        var world = await MovementWorld.CreateAsync();

        var item = await MovementHttp.GetAsync(world.Token, Jun(15), Jul(5));
        var series = await FundsHttp.GetAsync(world.Token, FundsHttp.Range(Jun(15), Jul(5)));

        (item.GetProperty("reportingCurrency").GetString(), item.GetProperty("from").GetString(), item.GetProperty("to").GetString(),
                item.GetProperty("dayCount").GetInt32())
            .ShouldBe(("NZD", "2026-06-15", "2026-07-05", 21));
        var start = item.GetProperty("start");
        (start.GetProperty("date").GetString(), start.GetProperty("total").GetDecimal(), start.GetProperty("customers").GetInt32())
            .ShouldBe(("2026-06-14", 25_000.00m, 1));
        var end = item.GetProperty("end");
        var usd = end.GetProperty("currencies")[1];
        (usd.GetProperty("currency").GetString(), usd.GetProperty("status").GetString(), usd.GetProperty("fx").GetProperty("rate").GetDecimal(),
                usd.GetProperty("value").GetDecimal())
            .ShouldBe(("USD", "Folded", 1.738m, 21_109.33m));
        var amounts = item.GetProperty("amounts");
        string[] names = ["moneyIn", "moneyOut", "netFlow", "withholdingTax", "advisoryFees", "tradeFees", "fees", "income", "foreignTax", "gain", "gainBeforeAdvisoryFees"];
        names.Select(name => MovementHttp.Amount(amounts, name))
            .ShouldBe([63_460.00m, 7_000.00m, 56_460.00m, 0.00m, 35.51m, 47.25m, 82.76m, 0.00m, 0.00m, 1_911.58m, 1_947.09m]);
        item.GetProperty("currencies").EnumerateArray().Select(row => (row.GetProperty("currency").GetString(), row.GetProperty("internal").GetDecimal()))
            .ShouldBe([("NZD", -17_000.00m), ("USD", 9_860.00m)]);
        var entries = item.GetProperty("byAdviser");
        entries.EnumerateArray().Select(entry => entry.GetProperty("name").GetString()).ShouldBe([world.A.Adviser.Name, "Ben Adviser"]);
        entries[1].GetProperty("start").GetProperty("total").GetDecimal().ShouldBe(25_000.00m);
        entries[1].GetProperty("amounts").GetProperty("gain").GetDecimal().ShouldBe(410.00m);
        var payment = item.GetProperty("largestFlows").GetProperty("out")[1];
        (payment.GetProperty("transactionId").GetGuid(), payment.GetProperty("type").GetString(), payment.GetProperty("accountName").GetString(),
                payment.GetProperty("amount").GetDecimal(), payment.GetProperty("value").GetDecimal())
            .ShouldBe((world.W1, "TransferOut", "M1", -2_000.00m, -2_000.00m));

        string[] seriesFields = ["date", "currencies", "total", "complete", "accounts", "incompleteAccounts", "missingAccounts"];
        var days = item.GetProperty("days").EnumerateArray().ToList();
        days.Select(day => string.Join("|", seriesFields.Select(field => day.GetProperty(field).GetRawText())))
            .ShouldBe(series.GetProperty("days").EnumerateArray().Select(day => string.Join("|", seriesFields.Select(field => day.GetProperty(field).GetRawText()))));
        var june29 = days.Single(day => day.GetProperty("date").GetString() == "2026-06-29");
        (june29.GetProperty("moneyOut").GetDecimal(), june29.GetProperty("contributed").GetDecimal()).ShouldBe((5_000.00m, 81_460.00m));
    }

    private static (decimal, bool, int, decimal?, decimal?, decimal?, decimal?) DayOf(FundsUnderManagementMovementRead read, DateOnly date) =>
        read.Days.Single(day => day.Day.Date == date) is var day
            ? (day.Day.Total, day.Day.Complete, day.Day.Accounts, day.MoneyIn, day.MoneyOut, day.AdvisoryFees, day.Contributed)
            : default;

    private static (DateOnly, Guid, string, Guid, string, Guid, string, Guid?, string, decimal?, decimal) Row(MovementFlow flow) =>
        (flow.Date, flow.TransactionId, flow.Type.ToString(), flow.CustomerId, flow.CustomerName, flow.AccountId, flow.AccountName,
            flow.AdviserId, flow.Currency, flow.Amount, flow.Value);

    private static async Task ReassignAsync(int customerId, int adviserId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Users] SET [AdviserId] = {adviserId} WHERE [Id] = {customerId}");
    }

    [Test]
    public async Task AScopeOfOneCustomer_HasTheAmountsOfThePerformanceOfThatCustomer()
    {
        var world = await MovementWorld.CreateAsync();

        var read = await MovementWorld.ReadAsync(world.Tenant.Id, Jun(15), Jul(5), customerId: world.A.Customer.Id);
        var performance = await ReadAsync(world.A.Customer.PublicId, Jun(15), Jul(5));

        var amounts = performance.Return!.Amounts;
        read.Amounts.ShouldBe(new MovementAmounts(
            amounts.MoneyIn, amounts.MoneyOut, amounts.MoneyIn - amounts.MoneyOut, amounts.WithholdingTax, amounts.AdvisoryFees,
            amounts.TradeFees, amounts.Fees, amounts.Income, amounts.ForeignTax, amounts.Gain, amounts.GainBeforeAdvisoryFees));
        read.Amounts.Gain.ShouldBe(1_501.58m);
        EndOf(read.Start).ShouldBe((0.00m, true, 0, 0));
    }
}
