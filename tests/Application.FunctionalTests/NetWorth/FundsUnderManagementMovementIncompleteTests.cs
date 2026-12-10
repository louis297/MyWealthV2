using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using static MyWealthV2.Application.FunctionalTests.NetWorth.MovementHttp;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>Funds-under-management-report R5, R9–R11, R14, R17: an end that is not complete is shown and not used, a
/// payment with no value leaves the sums it is in with none, and a currency needs no rate.</summary>
[Parallelizable]
public class FundsUnderManagementMovementIncompleteTests : TestBase
{
    private static JsonElement Currency(JsonElement item, string code) =>
        item.GetProperty("currencies").EnumerateArray().Single(row => row.GetProperty("currency").GetString() == code);

    private static (decimal Total, bool Complete, int Incomplete, int Missing) EndOf(JsonElement end) =>
        (end.GetProperty("total").GetDecimal(), end.GetProperty("complete").GetBoolean(),
            end.GetProperty("incompleteAccounts").GetInt32(), end.GetProperty("missingAccounts").GetInt32());

    [Test]
    public async Task AnIncompleteOpeningOrClosingDay_IsShownWithItsTotal_AndGivesNoResult()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await OpenCustodialAsync(token, customer.PublicId, "NZD", Jun(1));
        await StoreAsync(account, Enumerable.Range(0, 35).Select(i => Jun(1).AddDays(i))
            .Select(day => new Day(day, 1_000.00m, day != Jun(14) && day != Jul(5)))
            .ToList());

        var item = await GetAsync(token, Jun(15), Jul(5));

        EndOf(item.GetProperty("start")).ShouldBe((1_000.00m, false, 1, 0));
        EndOf(item.GetProperty("end")).ShouldBe((1_000.00m, false, 1, 0));
        var amounts = item.GetProperty("amounts");
        (Amount(amounts, "moneyIn"), Amount(amounts, "moneyOut"), Amount(amounts, "gain"), Amount(amounts, "gainBeforeAdvisoryFees"))
            .ShouldBe((0.00m, 0.00m, null, null));
        Amount(Currency(item, "NZD"), "gain").ShouldBeNull();
        item.GetProperty("days").EnumerateArray().ShouldAllBe(day => day.GetProperty("contributed").ValueKind == JsonValueKind.Null);
    }

    [Test]
    public async Task APaymentOnADayWithNoRate_HasNoValue_ButCountsInItsOwnCurrency()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var nzd = await OpenCustodialAsync(token, customer.PublicId, "NZD", Jun(1));
        var usd = await OpenAsync(token, customer.PublicId, "USD", "Dollars");
        var deposit = await PostAsync(token, Cash(usd, "TransferIn", 1_000.00m, Iso(Jun(20), 10)));
        await MakeCustodialAsync(usd, Jun(1));
        await StoreDaysAsync(nzd, Jun(1), Jul(5), 500.00m);
        await StoreDaysAsync(usd, Jun(1), Jun(19), 0.00m);
        await StoreDaysAsync(usd, Jun(20), Jul(5), 1_000.00m);

        var item = await GetAsync(token, Jun(15), Jul(5));

        EndOf(item.GetProperty("start")).ShouldBe((500.00m, false, 0, 0));
        var amounts = item.GetProperty("amounts");
        (Amount(amounts, "moneyIn"), Amount(amounts, "netFlow"), Amount(amounts, "gain")).ShouldBe((null, null, null));
        var dollars = Currency(item, "USD");
        (Amount(dollars, "startTotal"), Amount(dollars, "endTotal"), Amount(dollars, "moneyIn"), Amount(dollars, "gain"))
            .ShouldBe((0.00m, 1_000.00m, 1_000.00m, 0.00m));
        Amount(Currency(item, "NZD"), "gain").ShouldBe(0.00m);
        var largest = item.GetProperty("largestFlows");
        (largest.GetProperty("in").GetArrayLength(), largest.GetProperty("notValued").GetInt32()).ShouldBe((0, 1));
        var days = item.GetProperty("days").EnumerateArray().ToList();
        Amount(days.Single(day => day.GetProperty("date").GetString() == "2026-06-20"), "moneyIn").ShouldBeNull();
        deposit.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task AnAccountNotValuedOnTheClosingDay_IsMissing_AndGivesNoResultAtAll()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await OpenCustodialAsync(token, customer.PublicId, "NZD", Jun(1));
        await StoreDaysAsync(account, Jun(1), Jul(4), 1_000.00m);

        var item = await GetAsync(token, Jun(15), Jul(5));

        EndOf(item.GetProperty("end")).ShouldBe((0.00m, false, 0, 1));
        Amount(item.GetProperty("amounts"), "gain").ShouldBeNull();
        Amount(Currency(item, "NZD"), "gain").ShouldBeNull();
    }
}
