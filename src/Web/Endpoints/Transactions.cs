using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using System.Text.Json;
using MyWealthV2.Application.Transactions.Commands.CreateCashEntry;
using MyWealthV2.Application.Transactions.Commands.CreateDividend;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Application.Transactions.Commands.CreateFxConversion;
using MyWealthV2.Application.Transactions.Commands.CreateInterest;
using MyWealthV2.Application.Transactions.Commands.CreateInternalTransfer;
using MyWealthV2.Application.Transactions.Commands.CreateOpeningHoldings;
using MyWealthV2.Application.Transactions.Commands.CreateShareChange;
using MyWealthV2.Application.Transactions.Commands.CreateStockMovement;
using MyWealthV2.Application.Transactions.Commands.CreateTrade;
using MyWealthV2.Application.Transactions.Commands.CreateTransaction;
using MyWealthV2.Application.Transactions.Commands.ReverseTransaction;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Transactions.Queries.GetFxConversionQuote;
using MyWealthV2.Application.Transactions.Queries.GetTransactionById;
using MyWealthV2.Application.Transactions.Queries.GetTransactions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyWealthV2.Web.Endpoints;

public class Transactions : IEndpointGroup
{
    public static string RoutePrefix => "/transactions";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetTransactions).RequireAuthorization(Policies.TransactionsRead);
        groupBuilder.MapGet(GetTransaction, "{id}").RequireAuthorization(Policies.TransactionsRead);
        groupBuilder.MapPost(CreateTransaction).RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateInternalTransfer, "transfer").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateFxConversion, "fx").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(GetFxConversionQuote, "fx/quote").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateDividend, "dividend").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateTransferIn, "transfer-in").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateTransferOut, "transfer-out").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateInterest, "interest").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateOpening, "opening").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateOpeningHoldings, "opening-holdings").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateCloseOut, "close-out").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateBuy, "buy").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateSell, "sell").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateStockIn, "stock-in").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateStockOut, "stock-out").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateSplit, "split").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateBonus, "bonus").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(CreateScrip, "scrip").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(ReverseTransaction, "{id}/reverse").RequireAuthorization(Policies.TransactionsCreate);
    }

    [EndpointSummary("List transactions")]
    [EndpointDescription("Returns a paged list of transactions in one tenant.")]
    public static async Task<Ok<PagedList<TransactionDto>>> GetTransactions(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? tenantId = null,
        Guid? accountId = null,
        Guid? customerId = null,
        string? type = null)
    {
        var result = await sender.Send(new GetTransactionsQuery(page, pageSize, tenantId, accountId, customerId, type));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a transaction")]
    [EndpointDescription("Returns one transaction by PublicId.")]
    public static async Task<Ok<TransactionDto>> GetTransaction(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetTransactionByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Create a transaction")]
    [EndpointDescription("Posts a cash transaction on an open account. Requires Idempotency-Key.")]
    public static async Task<IResult> CreateTransaction(
        ISender sender,
        HttpRequest httpRequest,
        CreateTransactionCommand command)
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        command.IdempotencyKey = string.IsNullOrWhiteSpace(key) ? null : key;
        command.RequestMethod = httpRequest.Method;
        command.RequestPath = httpRequest.Path.Value ?? "/transactions";
        var result = await sender.Send(command);
        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }

    [EndpointSummary("Record a dividend on an External account")]
    [EndpointDescription("Records a dividend an outside party paid into an External account, with the gross, each tax withheld and the imputation credit as the caller states them. Requires Idempotency-Key.")]
    public static async Task<IResult> CreateDividend(
        ISender sender,
        HttpRequest httpRequest,
        CreateDividendCommand command)
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        command.IdempotencyKey = string.IsNullOrWhiteSpace(key) ? null : key;
        command.RequestMethod = httpRequest.Method;
        command.RequestPath = httpRequest.Path.Value ?? "/transactions/dividend";
        var result = await sender.Send(command);
        if (result.StatusCode == StatusCodes.Status201Created)
        {
            using var body = JsonDocument.Parse(result.Body);
            httpRequest.HttpContext.Response.Headers.Location =
                $"/transactions/{body.RootElement.GetProperty("id").GetGuid()}";
        }

        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }

    [EndpointSummary("Create an internal transfer")]
    [EndpointDescription("Moves cash from one Open account to another Open account with the same currency in the same tenant. Requires Idempotency-Key.")]
    public static async Task<IResult> CreateInternalTransfer(
        ISender sender,
        HttpRequest httpRequest,
        CreateInternalTransferCommand command)
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        command.IdempotencyKey = string.IsNullOrWhiteSpace(key) ? null : key;
        command.RequestMethod = httpRequest.Method;
        command.RequestPath = httpRequest.Path.Value ?? "/transactions/transfer";
        var result = await sender.Send(command);
        if (result.StatusCode == StatusCodes.Status201Created)
        {
            using var body = JsonDocument.Parse(result.Body);
            httpRequest.HttpContext.Response.Headers.Location =
                $"/transactions/{body.RootElement.GetProperty("id").GetGuid()}";
        }

        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }

    [EndpointSummary("Create an FX conversion")]
    [EndpointDescription("Converts cash from one Open account to an Open account in another currency of the same customer, at the stored reference rate. Requires Idempotency-Key and expectedRate.")]
    public static async Task<IResult> CreateFxConversion(
        ISender sender,
        HttpRequest httpRequest,
        CreateFxConversionCommand command)
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        command.IdempotencyKey = string.IsNullOrWhiteSpace(key) ? null : key;
        command.RequestMethod = httpRequest.Method;
        command.RequestPath = httpRequest.Path.Value ?? "/transactions/fx";
        var result = await sender.Send(command);
        if (result.StatusCode == StatusCodes.Status201Created)
        {
            using var body = JsonDocument.Parse(result.Body);
            httpRequest.HttpContext.Response.Headers.Location =
                $"/transactions/{body.RootElement.GetProperty("id").GetGuid()}";
        }

        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }

    [EndpointSummary("Quote an FX conversion")]
    [EndpointDescription("Returns the stored rate, its as-of date and both amounts for a conversion. Writes nothing and holds no rate.")]
    public static async Task<Ok<FxConversionQuoteDto>> GetFxConversionQuote(
        ISender sender,
        GetFxConversionQuoteQuery query)
    {
        var quote = await sender.Send(query);
        return TypedResults.Ok(quote);
    }

    [EndpointSummary("Reverse a transaction")]
    [EndpointDescription("Posts an opposite cash transaction. Requires Idempotency-Key. Does not change the original row.")]
    public static async Task<IResult> ReverseTransaction(ISender sender, HttpRequest httpRequest, Guid id)
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        var result = await sender.Send(new ReverseTransactionCommand
        {
            Id = id,
            IdempotencyKey = string.IsNullOrWhiteSpace(key) ? null : key,
            RequestMethod = httpRequest.Method,
            RequestPath = httpRequest.Path.Value ?? $"/transactions/{id}/reverse"
        });
        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }

    [EndpointSummary("Record money in on an External account")]
    [EndpointDescription("Books a TransferIn of the amount, above 0, on an External account. Requires Idempotency-Key.")]
    public static Task<IResult> CreateTransferIn(ISender sender, HttpRequest httpRequest, CreateCashEntryCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.TransferIn);

    [EndpointSummary("Record money out of an External account")]
    [EndpointDescription("Books a TransferOut: the amount, above 0, leaves the account. Requires Idempotency-Key.")]
    public static Task<IResult> CreateTransferOut(ISender sender, HttpRequest httpRequest, CreateCashEntryCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.TransferOut);

    [EndpointSummary("Record the opening cash of an External account")]
    [EndpointDescription("Books an Opening of the amount, above 0, as the first entry of the account. Requires Idempotency-Key.")]
    public static Task<IResult> CreateOpening(ISender sender, HttpRequest httpRequest, CreateCashEntryCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Opening);

    [EndpointSummary("Record the opening holdings of an External account")]
    [EndpointDescription("Books OpeningHoldings: one leg per instrument at the caller's cost, with no cash. Requires Idempotency-Key.")]
    public static Task<IResult> CreateOpeningHoldings(
        ISender sender, HttpRequest httpRequest, CreateOpeningHoldingsCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.OpeningHoldings);

    [EndpointSummary("Write off the cash of an External account")]
    [EndpointDescription("Books a CloseOut of the amount, above 0, which must equal the cash balance; the balance is then 0. Requires Idempotency-Key.")]
    public static Task<IResult> CreateCloseOut(ISender sender, HttpRequest httpRequest, CreateCashEntryCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.CloseOut);

    [EndpointSummary("Record interest on an External account")]
    [EndpointDescription("Books an Interest of the signed amount, or of the gross with the taxes an outside payer withheld. Requires Idempotency-Key.")]
    public static Task<IResult> CreateInterest(ISender sender, HttpRequest httpRequest, CreateInterestCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Interest);

    [EndpointSummary("Record a buy on an External account")]
    [EndpointDescription("Books a Buy of the instrument at the price the outside broker filled it, with its fee and, across currencies, the caller's FX rate. Requires Idempotency-Key.")]
    public static Task<IResult> CreateBuy(ISender sender, HttpRequest httpRequest, CreateTradeCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Buy);

    [EndpointSummary("Record a sell on an External account")]
    [EndpointDescription("Books a Sell of the instrument at the price the outside broker filled it, with its fee and, across currencies, the caller's FX rate. Requires Idempotency-Key.")]
    public static Task<IResult> CreateSell(ISender sender, HttpRequest httpRequest, CreateTradeCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Sell);

    [EndpointSummary("Record securities moved into an External account")]
    [EndpointDescription("Books a StockIn of the instrument at the cost the caller states, with no cash. Requires Idempotency-Key.")]
    public static Task<IResult> CreateStockIn(ISender sender, HttpRequest httpRequest, CreateStockInCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.StockIn);

    [EndpointSummary("Record securities moved out of an External account")]
    [EndpointDescription("Books a StockOut of the instrument at the average cost of the holding at its booked time, with no cash. Requires Idempotency-Key.")]
    public static Task<IResult> CreateStockOut(ISender sender, HttpRequest httpRequest, CreateStockOutCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.StockOut);

    [EndpointSummary("Record a split on an External account")]
    [EndpointDescription("Books a Split: quantity is the new total of the holding from bookedAt; the total cost does not change. Requires Idempotency-Key.")]
    public static Task<IResult> CreateSplit(ISender sender, HttpRequest httpRequest, CreateShareChangeCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Split);

    [EndpointSummary("Record a bonus issue on an External account")]
    [EndpointDescription("Books a Bonus: quantity is the new total of the holding from bookedAt; the total cost does not change. Requires Idempotency-Key.")]
    public static Task<IResult> CreateBonus(ISender sender, HttpRequest httpRequest, CreateShareChangeCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Bonus);

    [EndpointSummary("Record a scrip issue on an External account")]
    [EndpointDescription("Books a Scrip: quantity is the new total of the holding from bookedAt; the total cost does not change. Requires Idempotency-Key.")]
    public static Task<IResult> CreateScrip(ISender sender, HttpRequest httpRequest, CreateShareChangeCommand command) =>
        SendHandEntryAsync(sender, httpRequest, command, TransactionType.Scrip);

    /// <summary>Transaction-create-routes R2, R8, R9: the type from the route, the key from the header, and
    /// <c>Location</c> on the 201.</summary>
    private static async Task<IResult> SendHandEntryAsync<TCommand>(
        ISender sender,
        HttpRequest httpRequest,
        TCommand command,
        TransactionType type)
        where TCommand : HandEntryCommand
    {
        var key = httpRequest.Headers["Idempotency-Key"].ToString();
        command.SetRoute(new HandEntryRoute(
            type,
            string.IsNullOrWhiteSpace(key) ? null : key,
            httpRequest.Method,
            httpRequest.Path.Value ?? HandEntryRules.PathOf(type)));
        var result = await sender.Send(command);
        if (result.StatusCode == StatusCodes.Status201Created)
        {
            using var body = JsonDocument.Parse(result.Body);
            httpRequest.HttpContext.Response.Headers.Location =
                $"/transactions/{body.RootElement.GetProperty("id").GetGuid()}";
        }

        return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
    }
}
