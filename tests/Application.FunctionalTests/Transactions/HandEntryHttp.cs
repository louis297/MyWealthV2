namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// The create routes of transaction-create-routes R2, and the bodies of §8.1. A body carries its route, so the shared
/// posting helpers send it where it belongs.
/// </summary>
internal static class HandEntryHttp
{
    public const string TransferInPath = "/transactions/transfer-in";
    public const string TransferOutPath = "/transactions/transfer-out";
    public const string BuyPath = "/transactions/buy";
    public const string SellPath = "/transactions/sell";

    /// <summary>The route of a type that has its own route, else null.</summary>
    public static string? RouteOf(string type) => type switch
    {
        "TransferIn" => TransferInPath,
        "TransferOut" => TransferOutPath,
        _ => null
    };

    /// <summary>The route that takes the shared body until the type moves (transaction-create-routes R22).</summary>
    public const string SharedPath = "/transactions";

    /// <summary>
    /// A hand entry of one amount, given as the cash leg books it: negative for a <c>TransferOut</c> or a
    /// <c>CloseOut</c>. A type with its own route gets its body, where the route gives the direction and the amount is
    /// sent above 0 (R12, R21); any other type keeps the shared body with <c>type</c> on <c>POST /transactions</c>.
    /// </summary>
    public static HandEntryBody Cash(Guid accountId, string type, decimal signedAmount, string? bookedAt = null)
    {
        if (RouteOf(type) is not { } route)
        {
            var shared = new HandEntryBody(SharedPath)
            {
                ["accountId"] = accountId,
                ["type"] = type,
                ["amount"] = signedAmount
            };
            if (bookedAt is not null)
            {
                shared["bookedAt"] = bookedAt;
            }

            return shared;
        }

        var amount = type is "TransferOut" or "CloseOut" ? -signedAmount : signedAmount;
        return CashEntry(route, accountId, amount, bookedAt);
    }

    public static HandEntryBody CashEntry(string route, Guid accountId, decimal amount, string? bookedAt = null)
    {
        var body = new HandEntryBody(route)
        {
            ["accountId"] = accountId,
            ["amount"] = amount
        };
        if (bookedAt is not null)
        {
            body["bookedAt"] = bookedAt;
        }

        return body;
    }

    public static HandEntryBody TransferIn(Guid accountId, decimal amount, string? bookedAt = null) =>
        CashEntry(TransferInPath, accountId, amount, bookedAt);

    public static HandEntryBody TransferOut(Guid accountId, decimal amount, string? bookedAt = null) =>
        CashEntry(TransferOutPath, accountId, amount, bookedAt);

    /// <summary>R14: a <c>buy</c> or <c>sell</c> body with the Instrument, the quantity and the caller's numbers at the
    /// top level; a number left null is not sent.</summary>
    public static HandEntryBody Trade(
        string route,
        Guid accountId,
        Guid instrumentId,
        decimal quantity,
        decimal? price,
        string? bookedAt,
        decimal? fee = null,
        decimal? fxRate = null)
    {
        var body = new HandEntryBody(route)
        {
            ["accountId"] = accountId,
            ["instrumentId"] = instrumentId,
            ["quantity"] = quantity
        };
        if (price is not null)
        {
            body["price"] = price;
        }

        if (fee is not null)
        {
            body["fee"] = fee;
        }

        if (fxRate is not null)
        {
            body["fxRate"] = fxRate;
        }

        if (bookedAt is not null)
        {
            body["bookedAt"] = bookedAt;
        }

        return body;
    }

    public static Task<HttpResponseMessage> PostAsync(string? accessToken, HandEntryBody body, Guid? key = null) =>
        TransactionHttp.Send(HttpMethod.Post, body.Route, accessToken, body, key ?? Guid.NewGuid());
}

/// <summary>A request body that knows the route it is sent to. The route is not a member of the body.</summary>
internal sealed class HandEntryBody(string route) : Dictionary<string, object?>
{
    public string Route { get; } = route;
}
