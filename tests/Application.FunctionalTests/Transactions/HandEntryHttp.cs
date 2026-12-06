namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// The create routes of transaction-create-routes R2, and the bodies of §8.1. A body carries its route, so the shared
/// posting helpers send it where it belongs.
/// </summary>
internal static class HandEntryHttp
{
    public const string TransferInPath = "/transactions/transfer-in";
    public const string TransferOutPath = "/transactions/transfer-out";

    /// <summary>The route of a type that has its own route, else null.</summary>
    public static string? RouteOf(string type) => type switch
    {
        "TransferIn" => TransferInPath,
        "TransferOut" => TransferOutPath,
        _ => null
    };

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

    public static Task<HttpResponseMessage> PostAsync(string? accessToken, HandEntryBody body, Guid? key = null) =>
        TransactionHttp.Send(HttpMethod.Post, body.Route, accessToken, body, key ?? Guid.NewGuid());
}

/// <summary>A request body that knows the route it is sent to. The route is not a member of the body.</summary>
internal sealed class HandEntryBody(string route) : Dictionary<string, object?>
{
    public string Route { get; } = route;
}
