using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Valuations;

/// <summary>
/// The Tenant of closed-day-valuations §1.1, example 1, built through the API: External accounts E1 and E2 in USD and
/// Custodial account K1, with <c>TTT</c> quoted in USD so that a line needs no rate. Every hand entry is booked at 01:00
/// UTC of its day, with no fee. <c>TTT</c> has a bar on every weekday from 2 March to 8 May 2026, so every day is
/// complete. The Tenant has no close date.
/// </summary>
internal sealed record ClosedDayWorld(
    Tenant Tenant,
    User Adviser,
    User Customer,
    string Token,
    Guid Ttt,
    Guid E1,
    Guid E2,
    Guid K1,
    Guid H3)
{
    public static DateOnly Day(int month, int day) => new(2026, month, day);

    /// <summary>The close prices the examples name; every other weekday has a bar whose price does not matter.</summary>
    private static readonly Dictionary<DateOnly, decimal> Closes = new()
    {
        [Day(3, 3)] = 10.20m,
        [Day(3, 20)] = 15.10m,
        [Day(3, 31)] = 15.50m,
        [Day(4, 14)] = 16.20m
    };

    public static async Task<ClosedDayWorld> CreateAsync()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var ttt = await CustodialHttp.CreateInstrumentAsync(token, "TTT", "USD", price: null);

        var e1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "USD");
        await ValuationRunDb.SetCreatedAsync(e1, Day(3, 5));
        var e2 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E2", "Brokerage", "USD");
        await ValuationRunDb.SetCreatedAsync(e2, Day(4, 6));
        var k1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "K1", "Brokerage", "USD");
        await ValuationRunDb.MakeCustodialAsync(k1, new DateTimeOffset(2026, 4, 1, 9, 0, 0, TimeSpan.Zero));

        await PostAsync(token, Cash(e1, "TransferIn", 5_000.00m, At(3, 2)));
        await PostAsync(token, Trade(e1, "Buy", ttt, 100m, 10.00m, At(3, 3)));
        var h3 = await PostAsync(token, Trade(e1, "Sell", ttt, 40m, 15.00m, At(3, 20)));
        await PostAsync(token, Cash(e2, "TransferIn", 2_000.00m, At(4, 6)));
        await PostAsync(token, Trade(e1, "Sell", ttt, 20m, 16.00m, At(4, 14)));

        for (var day = Day(3, 2); day <= Day(5, 8); day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                await AddPriceAsync(ttt, "USD", day, Closes.GetValueOrDefault(day, day.Month == 3 ? 12.00m : 16.00m));
            }
        }

        return new ClosedDayWorld(tenant, adviser, customer, token, ttt, e1, e2, k1, h3);
    }

    /// <summary>01:00 UTC of a day of 2026, as a <c>bookedAt</c>.</summary>
    public static string At(int month, int day) => $"2026-{month:00}-{day:00}T01:00:00Z";

    /// <summary>Closes the Account through <c>POST /accounts/{id}/close</c> with its current <c>rowVersion</c>.</summary>
    public async Task CloseAccountAsync(Guid accountId)
    {
        var get = await AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}", Token);
        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        var rowVersion = json.RootElement.GetProperty("rowVersion").GetString();
        var response = await AccountHttp.Send(HttpMethod.Post, $"/accounts/{accountId}/close", Token, new { rowVersion });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }
}
