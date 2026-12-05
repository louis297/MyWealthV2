using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.Performance;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Customer-performance R2–R9: the accounts of a Customer, the days each is expected on, the first day, the
/// day the Customer is valued through, the period and the folded value of each day.</summary>
[Parallelizable]
public class CustomerPerformanceAccountsTests : TestBase
{
    private static IEnumerable<(DateOnly, decimal, bool, int, int, int)> Days(CustomerPerformanceRead read) =>
        read.Days.Select(day => (day.Date, day.Total, day.Complete, day.Accounts, day.IncompleteAccounts, day.MissingAccounts));

    [Test]
    public async Task AnAccountOpenedInsideThePeriod_CountsFromItsFirstDay_AndIsNotMissingBeforeIt()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var b = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(18), "Second");
        await StoreDaysAsync(a, Jun(15), Jun(20), 100.00m);
        await StoreDaysAsync(b, Jun(18), Jun(20), 50.00m);

        var read = await ReadAsync(customer.PublicId);

        (read.Status, read.Currency, read.FirstDay, read.ValuedThrough).ShouldBe((CustomerPerformanceStatus.Ok, "NZD", Jun(15), Jun(20)));
        (read.Return!.From, read.Return.To, read.Return.DayCount).ShouldBe((Jun(15), Jun(20), 6));
        Days(read).ShouldBe(
        [
            (Jun(15), 100.00m, true, 1, 0, 0), (Jun(16), 100.00m, true, 1, 0, 0), (Jun(17), 100.00m, true, 1, 0, 0),
            (Jun(18), 150.00m, true, 2, 0, 0), (Jun(19), 150.00m, true, 2, 0, 0), (Jun(20), 150.00m, true, 2, 0, 0)
        ]);
        read.Return.Days.Select(day => (day.Date, day.Value, day.Complete)).ShouldBe(read.Days.Select(day => (day.Date, (decimal?)day.Total, day.Complete)));
    }

    [Test]
    public async Task AnAccountClosedInsideThePeriod_IsInTheTotalThroughItsClosureDay()
    {
        var (_, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var b = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15), "Second");
        await StoreDaysAsync(a, Jun(15), Jun(20), 100.00m);
        await StoreDaysAsync(b, Jun(15), Jun(17), 50.00m);
        await CloseAsync(b, Jun(17), adviser.Id);

        var read = await ReadAsync(customer.PublicId);

        read.ValuedThrough.ShouldBe(Jun(20));
        Days(read).ShouldBe(
        [
            (Jun(15), 150.00m, true, 2, 0, 0), (Jun(16), 150.00m, true, 2, 0, 0), (Jun(17), 150.00m, true, 2, 0, 0),
            (Jun(18), 100.00m, true, 1, 0, 0), (Jun(19), 100.00m, true, 1, 0, 0), (Jun(20), 100.00m, true, 1, 0, 0)
        ]);
    }

    [Test]
    public async Task ACustomerWhoseAccountsAreAllClosed_IsValuedThroughTheLastClosureDay()
    {
        var (_, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var b = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(16), "Second");
        await StoreDaysAsync(a, Jun(15), Jun(17), 100.00m);
        await StoreDaysAsync(b, Jun(16), Jun(18), 50.00m);
        await CloseAsync(a, Jun(17), adviser.Id);
        await CloseAsync(b, Jun(18), adviser.Id);

        var read = await ReadAsync(customer.PublicId);

        (read.FirstDay, read.ValuedThrough, read.Return!.To).ShouldBe((Jun(15), Jun(18), Jun(18)));
        Days(read).Last().ShouldBe((Jun(18), 50.00m, true, 1, 0, 0));
    }

    [Test]
    public async Task OneAccountADayBehind_TheCustomerIsValuedThroughTheEarlierDay()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var b = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15), "Second");
        await StoreDaysAsync(a, Jun(15), Jun(20), 100.00m);
        await StoreDaysAsync(b, Jun(15), Jun(19), 50.00m);

        var read = await ReadAsync(customer.PublicId);

        (read.ValuedThrough, read.Return!.To).ShouldBe((Jun(19), Jun(19)));
        var refused = await Should.ThrowAsync<ValidationException>(() => ReadAsync(customer.PublicId, to: Jun(20)));
        refused.Errors["To"].ShouldBe(["A return can be read only up to the last day the Customer is valued for."]);
    }

    [Test]
    public async Task AnExternalAccountOfTheCustomer_IsInNoFigure_AlsoWithStoredClosedDays()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var external = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Bank", "Bank", "NZD");
        await StoreDaysAsync(a, Jun(15), Jun(17), 100.00m);
        await StoreDaysAsync(external, Jun(15), Jun(17), 999.00m);

        var read = await ReadAsync(customer.PublicId);

        Days(read).ShouldBe([(Jun(15), 100.00m, true, 1, 0, 0), (Jun(16), 100.00m, true, 1, 0, 0), (Jun(17), 100.00m, true, 1, 0, 0)]);
    }

    [Test]
    public async Task ACustomerWithExternalAccountsOnly_HasNoCustodialAccount_AlsoWithStoredClosedDays()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var external = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Bank", "Bank", "NZD");
        await StoreDaysAsync(external, Jun(15), Jun(17), 999.00m);

        var read = await ReadAsync(customer.PublicId, Jun(15), Jun(17));

        (read.Status, read.Currency, read.FirstDay, read.ValuedThrough, read.Return).ShouldBe(
            (CustomerPerformanceStatus.NoCustodialAccount, "NZD", null, null, null));
        (read.Days.Count, read.Accounts.Count).ShouldBe((0, 0));
    }

    [Test]
    public async Task ACustomerWhoseCustodialAccountIsNotValuedYet_IsNotValued_WhateverTheDates()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));

        var read = await ReadAsync(customer.PublicId, Jun(15), Jun(17));

        (read.Status, read.Currency, read.FirstDay, read.ValuedThrough, read.Return).ShouldBe(
            (CustomerPerformanceStatus.NotValued, "NZD", null, null, null));
    }

    [Test]
    public async Task ThePeriod_DefaultsToTheFirstDayAndValuedThrough_AndAFromBeforeTheFirstDayIsReadAsIt()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        await StoreDaysAsync(a, Jun(15), Jun(20), 100.00m);

        var early = await ReadAsync(customer.PublicId, from: Jun(1), to: Jun(17));
        var middle = await ReadAsync(customer.PublicId, from: Jun(17));

        (early.Return!.From, early.Return.To, early.Return.DayCount, early.Return.StartValue).ShouldBe((Jun(15), Jun(17), 3, 0.00m));
        // R8: the opening value is the value of the day before from.
        (middle.Return!.From, middle.Return.To, middle.Return.DayCount, middle.Return.StartValue).ShouldBe((Jun(17), Jun(20), 4, 100.00m));
        middle.Days.Select(day => day.Date).ShouldBe([Jun(17), Jun(18), Jun(19), Jun(20)]);
    }

    [Test]
    public async Task APeriodTheCustomerRefuses_IsAValidationFailure()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        await StoreDaysAsync(a, Jun(15), Jun(20), 100.00m);

        async Task<(string Field, string Message)> RefusedAsync(DateOnly? from, DateOnly? to)
        {
            var refused = await Should.ThrowAsync<ValidationException>(() => ReadAsync(customer.PublicId, from, to));
            var (field, messages) = refused.Errors.Single();
            return (field, messages.Single());
        }

        (await RefusedAsync(null, Jun(21))).ShouldBe(("To", "A return can be read only up to the last day the Customer is valued for."));
        (await RefusedAsync(null, Jun(14))).ShouldBe(("To", "A return can be read only from the first day the Customer is valued for."));
        (await RefusedAsync(Jun(19), Jun(18))).ShouldBe(("From", "From must not be after To."));
    }

    [Test]
    public async Task APeriodOfMoreThan3660Days_IsRefused()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", new DateOnly(2016, 6, 1));
        await StoreAsync(a, [new Day(new DateOnly(2016, 6, 1), 100.00m), new Day(Jun(20), 100.00m)]);

        var refused = await Should.ThrowAsync<ValidationException>(() => ReadAsync(customer.PublicId, new DateOnly(2016, 6, 1), Jun(20)));

        refused.Errors["From"].ShouldBe(["A period covers at most 3,660 days."]);
    }

    [Test]
    public async Task ADayOfAnAccountInAnotherCurrency_IsFoldedAtTheRowOfTheDay_AndIncompleteWithARowTooOld()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var nzd = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var usd = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "USD", Jun(15), "Dollars");
        await StoreDaysAsync(nzd, Jun(15), Jun(21), 100.00m);
        await StoreDaysAsync(usd, Jun(15), Jun(21), 10.00m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Jun(15), 1.7000m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Jun(16), 1.7155m);

        var read = await ReadAsync(customer.PublicId);

        // 16 June's row is 4 days old on 20 June and still used; on 21 June it is 5 days old.
        Days(read).ShouldBe(
        [
            (Jun(15), 117.00m, true, 2, 0, 0), (Jun(16), 117.16m, true, 2, 0, 0), (Jun(17), 117.16m, true, 2, 0, 0),
            (Jun(18), 117.16m, true, 2, 0, 0), (Jun(19), 117.16m, true, 2, 0, 0), (Jun(20), 117.16m, true, 2, 0, 0),
            (Jun(21), 100.00m, false, 2, 0, 0)
        ]);
        read.Days[^1].Fold.Lines.Select(line => (line.Currency, line.Status.ToString())).ShouldBe([("NZD", "Folded"), ("USD", "StaleRate")]);
        read.Return!.TimeWeighted.Status.ShouldBe(MyWealthV2.Domain.Performance.ReturnStatus.ClosingIncomplete);
    }

    [Test]
    public async Task AnIncompleteStoredValuation_OrAMissingOne_MakesTheDayIncomplete()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var a = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15));
        var b = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", Jun(15), "Second");
        await StoreAsync(a, [new Day(Jun(15), 100.00m), new Day(Jun(16), 100.00m, false), new Day(Jun(17), 100.00m), new Day(Jun(18), 100.00m)]);
        await StoreAsync(b, [new Day(Jun(15), 50.00m), new Day(Jun(16), 50.00m), new Day(Jun(18), 50.00m)]);

        var read = await ReadAsync(customer.PublicId);

        Days(read).ShouldBe(
        [
            (Jun(15), 150.00m, true, 2, 0, 0), (Jun(16), 150.00m, false, 2, 1, 0), (Jun(17), 100.00m, false, 2, 0, 1),
            (Jun(18), 150.00m, true, 2, 0, 0)
        ]);
        (read.Return!.TimeWeighted.Approximate, read.Return.TimeWeighted.BridgedDays).ShouldBe((true, 2));
    }

    [Test]
    public async Task TheFigures_AreInTheReportingCurrencyAtTheRead()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var usd = await OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "USD", Jun(15));
        await StoreDaysAsync(usd, Jun(15), Jun(16), 10.00m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Jun(15), 1.7000m);

        var inNzd = await ReadAsync(customer.PublicId);
        await SetReportingCurrencyAsync(tenant.Id, "USD");
        var inUsd = await ReadAsync(customer.PublicId);

        (inNzd.Currency, inNzd.Days[0].Total, inNzd.Return!.EndValue).ShouldBe(("NZD", 17.00m, 17.00m));
        (inUsd.Currency, inUsd.Days[0].Total, inUsd.Return!.EndValue).ShouldBe(("USD", 10.00m, 10.00m));
    }

    [Test]
    public async Task TheAccounts_EachHaveTheirReturn_OverTheirDaysOfThePeriod_InTheOrderTheyWereCreated()
    {
        var (_, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var closedEarly = await OpenAsync(token, customer.PublicId, "NZD", "Closed early");
        var open = await OpenAsync(token, customer.PublicId, "NZD", "Open");
        var closedInside = await OpenAsync(token, customer.PublicId, "USD", "Closed inside");
        var external = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Bank", "Bank", "NZD");
        await PostAsync(token, Cash(closedEarly, "TransferIn", 10.00m, Iso(Jun(10), 10)));
        await PostAsync(token, Cash(open, "TransferIn", 100.00m, Iso(Jun(15), 10)));
        await PostAsync(token, Cash(closedInside, "TransferIn", 50.00m, Iso(Jun(16), 10)));
        await PostAsync(token, Cash(external, "TransferIn", 999.00m, Iso(Jun(15), 10)));
        await MakeCustodialAsync(closedEarly, Jun(10));
        await MakeCustodialAsync(open, Jun(15));
        await MakeCustodialAsync(closedInside, Jun(16));
        await AddRatesAsync(Jun(10), Jun(20), 1.7000m);
        await StoreDaysAsync(closedEarly, Jun(10), Jun(12), 10.00m);
        await StoreDaysAsync(open, Jun(15), Jun(20), 100.00m);
        await StoreAsync(closedInside, [new Day(Jun(16), 50.00m), new Day(Jun(17), 51.00m), new Day(Jun(18), 51.00m)]);
        await StoreDaysAsync(external, Jun(15), Jun(20), 999.00m);
        await CloseAsync(closedEarly, Jun(12), adviser.Id);
        await CloseAsync(closedInside, Jun(18), adviser.Id);

        var read = await ReadAsync(customer.PublicId, from: Jun(15));

        read.Accounts.Select(entry => (entry.AccountId, entry.Currency, entry.Return.From, entry.Return.To, entry.Return.DayCount))
            .ShouldBe([(open, "NZD", Jun(15), Jun(20), 6), (closedInside, "USD", Jun(16), Jun(18), 3)]);
        read.Accounts[1].Return.TimeWeighted.Net.ReturnPercent.ShouldBe(2.0000m);
        read.Days.Select(day => day.Accounts).ShouldBe([1, 2, 2, 2, 1, 1]);
    }
}
