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
    public const string StockInPath = "/transactions/stock-in";
    public const string StockOutPath = "/transactions/stock-out";
    public const string SplitPath = "/transactions/split";
    public const string BonusPath = "/transactions/bonus";
    public const string ScripPath = "/transactions/scrip";
    public const string InterestPath = "/transactions/interest";
    public const string OpeningPath = "/transactions/opening";
    public const string OpeningHoldingsPath = "/transactions/opening-holdings";
    public const string CloseOutPath = "/transactions/close-out";

    /// <summary>The route of a type that has its own route, else null.</summary>
    public static string? RouteOf(string type) => type switch
    {
        "TransferIn" => TransferInPath,
        "TransferOut" => TransferOutPath,
        "Interest" => InterestPath,
        "Opening" => OpeningPath,
        "CloseOut" => CloseOutPath,
        "OpeningHoldings" => OpeningHoldingsPath,
        "Buy" => BuyPath,
        "Sell" => SellPath,
        "StockIn" => StockInPath,
        "StockOut" => StockOutPath,
        "Split" => SplitPath,
        "Bonus" => BonusPath,
        "Scrip" => ScripPath,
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

    /// <summary>
    /// A hand entry of one Instrument. A type with its own route gets its flat body (R14, R16–R18); any other type keeps
    /// the shared body, with one <c>security</c> leg and <c>type</c>, on <c>POST /transactions</c>. A value left null is
    /// not sent.
    /// </summary>
    public static HandEntryBody Security(
        Guid accountId,
        string type,
        Guid instrumentId,
        decimal quantity,
        decimal? price = null,
        decimal? cost = null,
        string? bookedAt = null,
        decimal? fee = null,
        decimal? fxRate = null)
    {
        HandEntryBody body;
        if (RouteOf(type) is { } route)
        {
            body = new HandEntryBody(route)
            {
                ["accountId"] = accountId,
                ["instrumentId"] = instrumentId,
                ["quantity"] = quantity
            };
            Add(body, "price", price);
            Add(body, "cost", cost);
        }
        else
        {
            var leg = new Dictionary<string, object?> { ["instrumentId"] = instrumentId, ["quantity"] = quantity };
            Add(leg, "price", price);
            Add(leg, "cost", cost);
            body = new HandEntryBody(SharedPath)
            {
                ["accountId"] = accountId,
                ["type"] = type,
                ["security"] = new[] { leg }
            };
        }

        Add(body, "fee", fee);
        Add(body, "fxRate", fxRate);
        if (bookedAt is not null)
        {
            body["bookedAt"] = bookedAt;
        }

        return body;
    }

    private static void Add(Dictionary<string, object?> body, string name, decimal? value)
    {
        if (value is not null)
        {
            body[name] = value;
        }
    }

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

    /// <summary>R20: an <c>opening-holdings</c> body, one leg per Instrument.</summary>
    public static HandEntryBody OpeningHoldings(
        Guid accountId, string? bookedAt, params (Guid InstrumentId, decimal Quantity, decimal Cost)[] legs)
    {
        var body = new HandEntryBody(OpeningHoldingsPath)
        {
            ["accountId"] = accountId,
            ["security"] = legs.Select(leg => new { instrumentId = leg.InstrumentId, quantity = leg.Quantity, cost = leg.Cost }).ToArray()
        };
        if (bookedAt is not null)
        {
            body["bookedAt"] = bookedAt;
        }

        return body;
    }

    /// <summary>R20: an <c>opening-holdings</c> body with the legs as given, for a test that shapes them itself.</summary>
    public static HandEntryBody OpeningHoldingsBody(Guid accountId, object security, string? bookedAt)
    {
        var body = new HandEntryBody(OpeningHoldingsPath) { ["accountId"] = accountId, ["security"] = security };
        if (bookedAt is not null)
        {
            body["bookedAt"] = bookedAt;
        }

        return body;
    }

    /// <summary>R16: a <c>stock-in</c> body.</summary>
    public static HandEntryBody StockIn(Guid accountId, Guid instrumentId, decimal quantity, decimal cost, string? bookedAt)
    {
        var body = Flat(StockInPath, accountId, instrumentId, quantity, bookedAt);
        body["cost"] = cost;
        return body;
    }

    /// <summary>R17: a <c>stock-out</c> body, with no cost.</summary>
    public static HandEntryBody StockOut(Guid accountId, Guid instrumentId, decimal quantity, string? bookedAt) =>
        Flat(StockOutPath, accountId, instrumentId, quantity, bookedAt);

    /// <summary>R18: a <c>split</c>, <c>bonus</c> or <c>scrip</c> body; the quantity is the new total.</summary>
    public static HandEntryBody ShareChange(string route, Guid accountId, Guid instrumentId, decimal newTotal, string? bookedAt) =>
        Flat(route, accountId, instrumentId, newTotal, bookedAt);

    private static HandEntryBody Flat(string route, Guid accountId, Guid instrumentId, decimal quantity, string? bookedAt)
    {
        var body = new HandEntryBody(route)
        {
            ["accountId"] = accountId,
            ["instrumentId"] = instrumentId,
            ["quantity"] = quantity
        };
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
