using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.TaxYears;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>
/// The worked example of account-performance §1.1: one Custodial account in NZD, created on Wednesday 1 April 2026 and
/// valued through Tuesday 5 May 2026. T1 to T7 are booked through the API on the account while it is External, at the
/// <c>bookedAt</c> of the example, and the account is then made Custodial; T8, the advisory fee, is written as the
/// advisory fee run writes it. The stored valuations are written as rows with the totals of the example, and the line of
/// <c>BBB</c> on 10 April that values T5.
/// </summary>
internal sealed record PerformanceWorld(
    Tenant Tenant,
    User Adviser,
    User Customer,
    string Token,
    Guid AccountId,
    Guid Aaa,
    Guid Bbb,
    IReadOnlyDictionary<string, Guid> T)
{
    public static DateOnly Apr(int day) => new(2026, 4, day);

    public static DateOnly May(int day) => new(2026, 5, day);

    public static readonly (DateOnly Day, decimal Total, bool Complete)[] Totals =
    [
        (Apr(1), 0.00m, true), (Apr(2), 0.00m, true), (Apr(3), 100_000.00m, true), (Apr(4), 100_000.00m, true),
        (Apr(5), 100_000.00m, true), (Apr(6), 100_250.00m, true), (Apr(7), 100_850.00m, true), (Apr(8), 105_450.00m, true),
        (Apr(9), 101_050.00m, true), (Apr(10), 126_550.00m, true), (Apr(11), 126_550.00m, true), (Apr(12), 126_550.00m, true),
        (Apr(13), 127_290.00m, true), (Apr(14), 127_242.00m, true), (Apr(15), 127_642.00m, true), (Apr(16), 127_842.00m, true),
        (Apr(17), 128_042.00m, true), (Apr(18), 102_050.00m, false), (Apr(19), 102_050.00m, false), (Apr(20), 92_250.00m, false),
        (Apr(21), 117_478.00m, true), (Apr(22), 117_850.00m, true), (Apr(23), 117_890.00m, true), (Apr(24), 118_414.00m, true),
        (Apr(25), 118_414.00m, true), (Apr(26), 118_414.00m, true), (Apr(27), 118_987.00m, true), (Apr(28), 118_787.00m, true),
        (Apr(29), 119_360.00m, true), (Apr(30), 119_560.00m, true), (May(1), 119_933.00m, true), (May(2), 119_866.80m, true),
        (May(3), 119_866.80m, true), (May(4), 120_395.80m, true), (May(5), 120_369.80m, true)
    ];

    public static async Task<PerformanceWorld> CreateAsync()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Managed", "Brokerage", "NZD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "NZD", price: null);
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);

        var t = new Dictionary<string, Guid>
        {
            ["T1"] = await PostAsync(token, Cash(accountId, "TransferIn", 100_000.00m, Iso(Apr(3), 10))),
            ["T2"] = await PostAsync(token, Trade(accountId, "Buy", aaa, 20_000m, 2.50m, Iso(Apr(6), 10), fee: 150.00m)),
            ["T3"] = await PostAsync(token, Cash(accountId, "TransferIn", 5_000.00m, Iso(Apr(8), 10)))
        };
        t["T4"] = await CustodialHttp.ReadIdAsync(await CustodialHttp.ReverseAsync(token, t["T3"]));
        await SetBookedAtAsync(t["T4"], At(Apr(9), 10));
        t["T5"] = await PostAsync(token, TaxYearHttp.Security(accountId, "StockIn", bbb, 100m, Iso(Apr(10), 10), 9_000.00m));
        t["T6"] = await PostAsync(token, Cash(accountId, "TransferOut", -10_000.00m, Iso(Apr(20), 10)));
        var dividend = new Dictionary<string, object?>
        {
            ["accountId"] = accountId,
            ["instrumentId"] = aaa,
            ["quantity"] = 20_000m,
            ["grossAmount"] = 400.00m,
            ["taxSource"] = "NewZealand",
            ["imputationCredit"] = 0.00m,
            ["taxes"] = ExternalDividendTests.Taxes(("Rwt", 33m, 132.00m)),
            ["bookedAt"] = Iso(Apr(23), 10)
        };
        var response = await ExternalDividendTests.PostAsync(token, dividend);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        t["T7"] = await CustodialHttp.ReadIdAsync(response);

        await ValuationRunDb.MakeCustodialAsync(accountId, At(Apr(1), 1));
        t["T8"] = await PostAdvisoryFeeAsync(accountId, 66.20m, At(May(2), 3));
        await StoreAsync(accountId, Totals
            .Select(row => row.Day == Apr(10)
                ? new Day(row.Day, row.Total, row.Complete, new Line(bbb, 100m, 25_500.00m))
                : new Day(row.Day, row.Total, row.Complete))
            .ToList());

        return new PerformanceWorld(tenant, adviser, customer, token, accountId, aaa, bbb, t);
    }

    /// <summary><c>GET /accounts/{id}/performance</c> with the query string as given.</summary>
    public static Task<HttpResponseMessage> PerformanceAsync(string? token, Guid accountId, string query = "") =>
        AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}/performance{query}", token);

    /// <summary>The item, asserted 200.</summary>
    public static async Task<JsonElement> ReadPerformanceAsync(string token, Guid accountId, string query = "")
    {
        var response = await PerformanceAsync(token, accountId, query);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
