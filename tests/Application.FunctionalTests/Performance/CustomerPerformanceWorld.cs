using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>
/// The worked example of customer-performance §1.1: a Tenant in NZD with one Customer and two Custodial accounts, N1
/// in NZD created on Monday 15 June 2026 and U1 in USD created on Wednesday 17 June, both valued through Sunday 5 July.
/// T1 to T6 are booked through the API on the accounts while they are External, at the <c>bookedAt</c> of the example,
/// and the accounts are then made Custodial; T7 and T8, the advisory fees, are written as the advisory fee run writes
/// them. The stored valuations are written as rows with the totals of the example, and the USD → NZD rows for every day
/// from 17 June to 5 July except 25 to 30 June.
/// </summary>
internal sealed record CustomerPerformanceWorld(
    Tenant Tenant,
    User Adviser,
    User Customer,
    string Token,
    Guid N1,
    Guid U1,
    IReadOnlyDictionary<string, Guid> T)
{
    public static readonly (DateOnly Day, decimal N1, decimal? U1)[] Stored =
    [
        (Jun(15), 60_000.00m, null), (Jun(16), 59_970.00m, null), (Jun(17), 60_170.00m, 0.00m), (Jun(18), 43_070.00m, 9_860.00m),
        (Jun(19), 43_270.00m, 9_850.00m), (Jun(20), 43_270.00m, 9_850.00m), (Jun(21), 43_270.00m, 9_850.00m),
        (Jun(22), 43_370.00m, 11_900.00m), (Jun(23), 43_170.00m, 11_825.00m), (Jun(24), 43_470.00m, 11_950.00m),
        (Jun(25), 43_570.00m, 12_000.00m), (Jun(26), 43_370.00m, 11_975.00m), (Jun(27), 43_370.00m, 11_975.00m),
        (Jun(28), 43_370.00m, 11_975.00m), (Jun(29), 38_470.00m, 12_050.00m), (Jun(30), 38_670.00m, 12_025.00m),
        (Jul(1), 38_770.00m, 12_100.00m), (Jul(2), 38_552.25m, 12_045.76m), (Jul(3), 38_852.25m, 12_145.76m),
        (Jul(4), 38_852.25m, 12_145.76m), (Jul(5), 38_852.25m, 12_145.76m)
    ];

    public static readonly (DateOnly Day, decimal Rate)[] Rates =
    [
        (Jun(17), 1.7150m), (Jun(18), 1.7200m), (Jun(19), 1.7250m), (Jun(20), 1.7250m), (Jun(21), 1.7250m), (Jun(22), 1.7300m),
        (Jun(23), 1.7280m), (Jun(24), 1.7320m), (Jul(1), 1.7400m), (Jul(2), 1.7350m), (Jul(3), 1.7380m), (Jul(4), 1.7380m),
        (Jul(5), 1.7380m)
    ];

    public static async Task<CustomerPerformanceWorld> CreateAsync()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var n1 = await OpenAsync(token, customer.PublicId, "NZD", "N1");
        var u1 = await OpenAsync(token, customer.PublicId, "USD", "U1");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "NZD", price: null);
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);

        var t = new Dictionary<string, Guid>
        {
            ["T1"] = await PostAsync(token, Cash(n1, "TransferIn", 60_000.00m, Iso(Jun(15), 10))),
            ["T2"] = await PostAsync(token, Trade(n1, "Buy", aaa, 10_000m, 2.00m, Iso(Jun(16), 10), fee: 30.00m)),
            ["T3"] = await ConvertAsync(token, n1, u1, 17_000.00m, 9_860.00m, At(Jun(18), 10)),
            ["T4"] = await PostAsync(token, Trade(u1, "Buy", bbb, 50m, 150.00m, Iso(Jun(19), 10), fee: 10.00m)),
            ["T5"] = await PostAsync(token, Cash(u1, "TransferIn", 2_000.00m, Iso(Jun(22), 10))),
            ["T6"] = await PostAsync(token, Cash(n1, "TransferOut", -5_000.00m, Iso(Jun(29), 10)))
        };
        await MakeCustodialAsync(n1, Jun(15));
        await MakeCustodialAsync(u1, Jun(17));
        t["T7"] = await PostAdvisoryFeeAsync(n1, 17.75m, At(Jul(2), 3));
        t["T8"] = await PostAdvisoryFeeAsync(u1, 4.24m, At(Jul(2), 3, 5));
        foreach (var (day, rate) in Rates)
        {
            await AddRateAsync("USD", "NZD", day, rate);
        }

        await StoreAsync(n1, Stored.Select(row => new Day(row.Day, row.N1)).ToList());
        await StoreAsync(u1, Stored.Where(row => row.U1 is not null).Select(row => new Day(row.Day, row.U1!.Value)).ToList());
        return new CustomerPerformanceWorld(tenant, adviser, customer, token, n1, u1, t);
    }

    /// <summary><c>GET /users/customers/{id}/performance</c> with the query string as given.</summary>
    public static Task<HttpResponseMessage> PerformanceAsync(string? token, Guid customerId, string query = "") =>
        AccountHttp.Send(HttpMethod.Get, $"/users/customers/{customerId}/performance{query}", token);

    /// <summary>The item, asserted 200.</summary>
    public static async Task<JsonElement> ReadPerformanceAsync(string token, Guid customerId, string query = "")
    {
        var response = await PerformanceAsync(token, customerId, query);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
