using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.FunctionalTests.NetWorth;
using MyWealthV2.Domain.Valuations;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeWorld;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary>Fee-income-report R2–R17 on the worked example of §1.1, as the service reads it.</summary>
[Parallelizable]
public class FeeIncomeTests : TestBase
{
    private static FeeIncomeCurrency Currency(FeeIncomeRead read, string code) => read.Currencies.Where(row => row.Currency == code).ShouldHaveSingleItem();

    /// <summary>R5–R8, R12: each currency of §1.1, in its own currency.</summary>
    [Test]
    public async Task EachCurrency_HasTheFiguresOfTheWorkedExample()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var read = await ReadAsync(world.Tenant.Id, From, To);

        read.Currencies.Select(row => row.Currency).ShouldBe(["NZD", "USD"]);
        var nzd = Currency(read, "NZD");
        (nzd.Accrued, nzd.UnpaidAtStart, nzd.Billed, nzd.Collected, nzd.Waived, nzd.UnpaidAtEnd, nzd.TradeFees, nzd.Taken)
            .ShouldBe((1_380.00m, 50.00m, 1_280.00m, 1_180.00m, 50.00m, 100.00m, 55.00m, 1_235.00m));
        var usd = Currency(read, "USD");
        (usd.Accrued, usd.UnpaidAtStart, usd.Billed, usd.Collected, usd.Waived, usd.UnpaidAtEnd, usd.TradeFees, usd.Taken)
            .ShouldBe((184.00m, 0.00m, 164.00m, 164.00m, 0.00m, 0.00m, 12.50m, 176.50m));
        (read.ReportingCurrency, read.From, read.To, read.DayCount).ShouldBe(("NZD", From, To, 92));
    }

    /// <summary>R10, R11: the firm in NZD, each amount at the rate of its own day and an unpaid one at the rate of its
    /// end; the lines do not add up across two currencies.</summary>
    [Test]
    public async Task TheAmountsOfTheFirm_AreValuedAtTheRateOfTheirOwnDay()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var read = await ReadAsync(world.Tenant.Id, From, To);

        read.Amounts.ShouldBe(new FeeIncomeAmounts(1_688.50m, 50.00m, 1_555.56m, 1_456.31m, 50.00m, 100.00m, 76.25m, 1_532.56m));
        (read.Amounts.UnpaidAtStart + read.Amounts.Billed - read.Amounts.Collected - read.Amounts.Waived).ShouldBe(99.25m);
    }

    /// <summary>R12: the line of each currency in the fold of the opening day and of the last day.</summary>
    [Test]
    public async Task EachCurrency_HasItsRateAtEachEnd()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var read = await ReadAsync(world.Tenant.Id, From, To);

        var nzd = Currency(read, "NZD");
        (nzd.StartRate, nzd.EndRate).ShouldBe((new FeeIncomeRate(FoldLineStatus.Folded, null), new FeeIncomeRate(FoldLineStatus.Folded, null)));
        var usd = Currency(read, "USD");
        usd.StartRate.ShouldBe(new FeeIncomeRate(FoldLineStatus.Folded, new StoredRate(1.6500m, D(6, 30), "Frankfurter")));
        usd.EndRate.ShouldBe(new FeeIncomeRate(FoldLineStatus.Folded, new StoredRate(1.6800m, D(9, 30), "Frankfurter")));
    }

    /// <summary>R11, §5: collected, the trade fees and taken are the advisory fees, the trade fees and the fees of the
    /// movement of funds under management, for the firm and for each Adviser's Customers.</summary>
    [Test]
    public async Task CollectedAndTradeFees_AreTheFeesOfTheMovementOfFundsUnderManagement()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        foreach (var (from, to) in new[] { (From, To), (D(8, 1), D(8, 31)) })
        {
            var read = await ReadAsync(world.Tenant.Id, from, to);
            var movement = await MovementWorld.ReadAsync(world.Tenant.Id, from, to);
            (read.Amounts.Collected, read.Amounts.TradeFees, read.Amounts.Taken)
                .ShouldBe((movement.Amounts.AdvisoryFees, movement.Amounts.TradeFees, movement.Amounts.Fees));

            var ann = await ReadAsync(world.Tenant.Id, from, to, world.Ann.Id);
            var annMovement = await MovementWorld.ReadAsync(world.Tenant.Id, from, to, world.Ann.Id);
            (ann.Amounts.Collected, ann.Amounts.TradeFees, ann.Amounts.Taken)
                .ShouldBe((annMovement.Amounts.AdvisoryFees, annMovement.Amounts.TradeFees, annMovement.Amounts.Fees));
        }
    }

    /// <summary>R13, R15: for the firm, one entry per Adviser and per Customer of §1.1, each adding up to the firm.</summary>
    [Test]
    public async Task TheFirm_HasAnEntryPerAdviserAndPerCustomer_ThatAddUp()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var read = await ReadAsync(world.Tenant.Id, From, To);

        var ana = new FeeIncomeAmounts(1_228.50m, 0.00m, 1_095.56m, 1_096.31m, 0.00m, 0.00m, 76.25m, 1_172.56m);
        var ben = new FeeIncomeAmounts(460.00m, 50.00m, 460.00m, 360.00m, 50.00m, 100.00m, 0.00m, 360.00m);
        read.ByAdviser.ShouldBe([
            new FeeIncomeAdviser(world.Ann.PublicId, "Ann Adviser", 1, ana),
            new FeeIncomeAdviser(world.Ben.PublicId, "Ben Adviser", 1, ben)
        ]);
        read.ByCustomer.ShouldBe([
            new FeeIncomeCustomer(world.Amy.PublicId, "Amy Customer", world.Ann.PublicId, ana),
            new FeeIncomeCustomer(world.Bea.PublicId, "Bea Customer", world.Ben.PublicId, ben)
        ]);
        read.ByCustomer.Sum(row => row.Amounts.Billed).ShouldBe(read.Amounts.Billed);
        read.ByAdviser.Sum(row => row.Amounts.Collected).ShouldBe(read.Amounts.Collected);
    }

    /// <summary>R13, R15: an Adviser reads their own Customers, with no entry per Adviser.</summary>
    [Test]
    public async Task AnAdviser_ReadsTheirOwnCustomers_WithNoEntryPerAdviser()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var read = await ReadAsync(world.Tenant.Id, From, To, world.Ann.Id);

        read.ByAdviser.ShouldBeEmpty();
        read.Amounts.ShouldBe(new FeeIncomeAmounts(1_228.50m, 0.00m, 1_095.56m, 1_096.31m, 0.00m, 0.00m, 76.25m, 1_172.56m));
        read.ByCustomer.Select(row => row.CustomerId).ShouldBe([world.Amy.PublicId]);
        read.Currencies.Select(row => row.Currency).ShouldBe(["NZD", "USD"]);
    }

    /// <summary>R14: a reassigned Customer takes their whole period to the Adviser of now.</summary>
    [Test]
    public async Task ACustomerCountsUnderTheAdviserOfNow()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        await SetAdviserAsync(world.Amy.Id, world.Ben.Id);

        var read = await ReadAsync(world.Tenant.Id, From, To);

        var entry = read.ByAdviser.ShouldHaveSingleItem();
        (entry.AdviserId, entry.Customers, entry.Amounts).ShouldBe((world.Ben.PublicId, 2, read.Amounts));
        read.ByCustomer.Select(row => row.AdviserId).ShouldBe([world.Ben.PublicId, world.Ben.PublicId]);
        read.Amounts.Billed.ShouldBe(1_555.56m);
    }

    /// <summary>R9: unpaid at the start, plus billed, less collected and waived, is unpaid at the end, in every currency
    /// and for every period.</summary>
    [Test]
    public async Task EachCurrency_AddsUp()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        foreach (var (from, to) in new[] { (From, To), (D(6, 1), D(6, 30)), (D(7, 16), D(8, 10)), (D(9, 2), D(9, 2)) })
        {
            var read = await ReadAsync(world.Tenant.Id, from, to);
            read.Currencies.ShouldNotBeEmpty();
            read.Currencies.ShouldAllBe(row => row.UnpaidAtStart + row.Billed - row.Collected - row.Waived == row.UnpaidAtEnd);
            read.Currencies.ShouldAllBe(row => row.Taken == row.Collected + row.TradeFees);
        }

        var june = Currency(await ReadAsync(world.Tenant.Id, D(6, 1), D(6, 30)), "NZD");
        (june.UnpaidAtStart, june.Billed, june.Collected, june.Waived, june.UnpaidAtEnd).ShouldBe((0m, 155.00m, 105.00m, 0m, 50.00m));
    }

    /// <summary>R7: a trade fee reversed later lowers the trade fees of the day of its Reversal.</summary>
    [Test]
    public async Task AReversedTradeFee_LowersTradeFees_OnTheDayOfItsReversal()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        var aaa = await Custody.CustodialHttp.CreateInstrumentAsync(world.Token, "CCC", "NZD", price: null);
        var m2 = await OpenAsync(world.Token, world.Bea.PublicId, "NZD", "M2");
        await PostAsync(world.Token, Cash(m2, "TransferIn", 1_000.00m, Iso(D(7, 1), 10)));
        var trade = await PostAsync(world.Token, Trade(m2, "Buy", aaa, 1m, 1.00m, Iso(D(7, 20), 10), fee: 20.00m));
        await ReverseAsync(world.Token, trade, At(D(8, 5), 10));
        await MakeCustodialAsync(m2, D(7, 1));

        Currency(await ReadAsync(world.Tenant.Id, D(7, 1), D(7, 31)), "NZD").TradeFees.ShouldBe(25.00m + 20.00m);
        Currency(await ReadAsync(world.Tenant.Id, D(8, 1), D(8, 31)), "NZD").TradeFees.ShouldBe(30.00m - 20.00m);
        Currency(await ReadAsync(world.Tenant.Id, From, To), "NZD").TradeFees.ShouldBe(55.00m);
    }

    /// <summary>R2: an External account is in no figure, and a scope with no account answers zeros and empty lists.</summary>
    [Test]
    public async Task AnExternalAccount_IsInNoFigure_AndAScopeWithNoAccountIsEmpty()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var read = await ReadAsync(world.Tenant.Id, D(7, 10), D(7, 10));
        Currency(read, "NZD").TradeFees.ShouldBe(0m);

        var empty = await ReadAsync(world.Tenant.Id, From, To, adviserId: -1);
        empty.Currencies.ShouldBeEmpty();
        (empty.DayCount, empty.NotAccruedAccounts, empty.IncompleteAccruals).ShouldBe((92, 0, 0));
    }
}
