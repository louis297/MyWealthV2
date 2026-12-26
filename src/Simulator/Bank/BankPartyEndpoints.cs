using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Data;

namespace MyWealthV2.Simulator.Bank;

/// <summary>Deposit matching R43–R45: the statement feed the platform's bank feed adapter reads. Withdrawals R49–R51:
/// the payments the platform's bank payments adapter sends.</summary>
public static class BankPartyEndpoints
{
    public const int DefaultLimit = 100;
    public const int MaxLimit = 100;

    public static RouteGroupBuilder MapBankPartyEndpoints(this RouteGroupBuilder party)
    {
        party.MapGet("/bank/accounts/{accountNumber}/statement-lines", GetStatementLinesAsync);
        party.MapPost("/bank/accounts/{accountNumber}/payments", PayAsync);
        return party;
    }

    private static async Task<IResult> GetStatementLinesAsync(
        string accountNumber,
        string? after,
        int? limit,
        SimulatorDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var world = await db.Worlds.AsNoTracking().SingleAsync(cancellationToken);
        if (!BankFeedCursor.TryRead(after, world.WorldId, out var afterPlace))
        {
            return Results.BadRequest();
        }

        var account = await db.BankAccounts.AsNoTracking()
            .SingleOrDefaultAsync(row => row.AccountNumber == accountNumber, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        await PlaceAvailableLinesAsync(db, account.Id, world.Now(time.GetUtcNow()), cancellationToken);

        var rows = await (
                from place in db.BankFeedPlaces.AsNoTracking()
                join line in db.BankLines.AsNoTracking() on place.BankLineId equals line.Id
                where place.BankAccountId == account.Id && place.Place > afterPlace
                orderby place.Place
                select new
                {
                    place.Place,
                    line,
                    ReturnOf = db.BankLines.Where(returned => returned.Id == line.ReturnOfLineId)
                        .Select(returned => returned.OutsideId)
                        .FirstOrDefault()
                })
            .ToListAsync(cancellationToken);

        // Bank-reconciliation R28: a line left out of the feed keeps its place and is passed over. The page ends on its
        // last item, or at the last place when no item follows, so the cursor passes trailing left-out lines.
        var page = rows.Where(row => !row.line.OmitFromFeed).Take(take).ToList();
        var last = page.Count > 0 ? page[^1].Place : afterPlace;
        var hasMore = rows.Any(row => row.Place > last && !row.line.OmitFromFeed);
        if (!hasMore && rows.Count > 0)
        {
            last = Math.Max(last, rows[^1].Place);
        }

        var items = page.Select(row => new BankFeedItem(
            row.line.OutsideId,
            row.line.ValueDate,
            row.line.Direction == BankLine.CreditDirection ? "Credit" : "Debit",
            row.line.Amount,
            account.Currency.Trim(),
            row.line.PayerName,
            row.line.PayerAccount,
            row.line.Reference,
            row.line.EndToEndId,
            row.ReturnOf,
            row.line.ReturnReason,
            row.line.Kind == BankLine.InterestKind ? "Interest" : null)).ToList();

        // The place of the last item; with no item, the request's place in this world (0: before the first place).
        var cursor = BankFeedCursor.Format(world.WorldId, last);
        var balance = await BankStatementBalance.AtAsync(db, account.Id, last, cancellationToken);
        return Results.Ok(new BankFeedResponse(items, cursor, hasMore, balance));
    }

    /// <summary>
    /// Withdrawals R49–R51, R53: one payment from a trust account. Unknown account → 404; a body outside the field
    /// rules → 400; the same instruction id and body again → the first answer; the same id with another body → 409.
    /// The payment mode decides the answer (R52); an executed payment is a debit line in the feed at once. A payment
    /// names a payee, or a credit line of the account to send back to its payer (bank-returns R12, R13). A payee that is
    /// another account of the bank gets its credit line with the debit line (fund-dealing R31).
    /// </summary>
    private static async Task<IResult> PayAsync(
        string accountNumber,
        PaymentRequest body,
        SimulatorDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var account = await db.BankAccounts.AsNoTracking()
            .SingleOrDefaultAsync(row => row.AccountNumber == accountNumber, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        if (!Valid(body, account))
        {
            return Results.BadRequest();
        }

        var instructionId = body.InstructionId!;
        var hash = Hash(body);
        var known = await db.BankPayments.AsNoTracking()
            .SingleOrDefaultAsync(row => row.BankAccountId == account.Id && row.InstructionId == instructionId, cancellationToken);
        if (known is not null)
        {
            return Replay(known, hash);
        }

        var world = await db.Worlds.SingleAsync(cancellationToken);
        var simulatorNow = world.Now(time.GetUtcNow());
        var receipt = body.ReturnOf is { } returnOf
            ? await BankReturns.ReturnableAsync(db, account.Id, returnOf, cancellationToken)
            : null;
        var payment = body.ReturnOf is not null
            ? BankPayment.ReceiveReturn(
                world.TakePaymentId(),
                account.Id,
                instructionId,
                hash,
                body.Amount!.Value,
                body.ReturnOf,
                receipt?.Id,
                (BankPaymentMode)world.BankPaymentMode,
                world.BankPaymentRejectReason,
                simulatorNow)
            : BankPayment.Receive(
                world.TakePaymentId(),
                account.Id,
                instructionId,
                hash,
                body.Amount!.Value,
                BankRules.Text(body.Reference),
                body.Payee!.AccountNumber!.Trim(),
                body.Payee.Name!.Trim(),
                (BankPaymentMode)world.BankPaymentMode,
                world.BankPaymentRejectReason,
                simulatorNow);
        var line = payment.Status != BankPaymentStatus.Executed
            ? null
            : receipt is not null
                ? BankLine.ReceiptReturn(world.TakeLineOutsideId(), payment, receipt, DateOnly.FromDateTime(simulatorNow.UtcDateTime), simulatorNow)
                : BankLine.Payment(world.TakeLineOutsideId(), payment, DateOnly.FromDateTime(simulatorNow.UtcDateTime), simulatorNow);
        var arrival = line is not null && await BankTransfers.PayeeAccountIdAsync(db, payment, account, cancellationToken) is int payeeId
            ? BankLine.PaymentArrival(world.TakeLineOutsideId(), payment, account, payeeId, DateOnly.FromDateTime(simulatorNow.UtcDateTime), simulatorNow)
            : null;
        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                db.BankPayments.Add(payment);
                if (line is not null)
                {
                    db.BankLines.Add(line);
                }

                if (arrival is not null)
                {
                    db.BankLines.Add(arrival);
                }

                await db.SaveChangesAsync(cancellationToken);
                if (line is not null)
                {
                    payment.Executed(line.Id);
                    await db.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });
        }
        catch (DbUpdateException)
        {
            // Another call with the same instruction id, or another write on the world, got there first.
            db.ChangeTracker.Clear();
            var winner = await db.BankPayments.AsNoTracking()
                .SingleOrDefaultAsync(row => row.BankAccountId == account.Id && row.InstructionId == instructionId, cancellationToken);
            return winner is null ? Results.StatusCode(StatusCodes.Status409Conflict) : Replay(winner, hash);
        }

        return Results.Ok(PaymentAnswer.From(payment));
    }

    private static IResult Replay(BankPayment known, byte[] hash) =>
        CryptographicOperations.FixedTimeEquals(known.RequestHash, hash)
            ? Results.Ok(PaymentAnswer.From(known))
            : Results.StatusCode(StatusCodes.Status409Conflict);

    /// <summary>R49: the field rules of a payment; bank-returns R12: exactly one of a payee and <c>returnOf</c>.</summary>
    private static bool Valid(PaymentRequest body, BankAccount account) =>
        body.InstructionId?.Length is >= 1 and <= BankRules.InstructionIdMaxLength
        && BankRules.IsAmount(body.Amount)
        && string.Equals(body.Currency, account.Currency.Trim(), StringComparison.Ordinal)
        && (body.Reference?.Length ?? 0) <= BankRules.PaymentReferenceMaxLength
        && (body.Payee is null) != (body.ReturnOf is null)
        && (body.Payee is null || (BankRules.IsAccountNumber(body.Payee.AccountNumber) && BankRules.IsName(body.Payee.Name)))
        && (body.ReturnOf is null || body.ReturnOf.Length is >= 1 and <= BankRules.InstructionIdMaxLength);

    private static byte[] Hash(PaymentRequest body) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body.Payee is not null
            ? new object?[]
            {
                body.InstructionId,
                body.Amount!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                body.Currency,
                body.Reference,
                body.Payee.AccountNumber,
                body.Payee.Name
            }
            : new object?[]
            {
                body.InstructionId,
                body.Amount!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                body.Currency,
                body.Reference,
                "returnOf",
                body.ReturnOf
            })));

    /// <summary>
    /// R43: a line takes the next place of its account when simulator now reaches its <c>availableAt</c>, two places
    /// with <c>deliverTwice</c>. The account row is locked so two reads at once place a line only once.
    /// </summary>
    private static Task PlaceAvailableLinesAsync(
        SimulatorDbContext db,
        int accountId,
        DateTimeOffset simulatorNow,
        CancellationToken cancellationToken) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await PlaceInTransactionAsync(db, accountId, simulatorNow, cancellationToken);
        });

    private static async Task PlaceInTransactionAsync(
        SimulatorDbContext db,
        int accountId,
        DateTimeOffset simulatorNow,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM [BankAccounts] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {accountId}", cancellationToken);
        var unplaced = await db.BankLines
            .Where(line => line.BankAccountId == accountId
                           && line.AvailableAt <= simulatorNow
                           && !db.BankFeedPlaces.Any(place => place.BankLineId == line.Id))
            .OrderBy(line => line.AvailableAt)
            .ThenBy(line => line.Id)
            .ToListAsync(cancellationToken);
        if (unplaced.Count == 0)
        {
            return;
        }

        foreach (var line in unplaced)
        {
            // One save per place keeps the identity order equal to the feed order.
            db.BankFeedPlaces.Add(BankFeedPlace.For(line));
            await db.SaveChangesAsync(cancellationToken);
            if (line.DeliverTwice)
            {
                db.BankFeedPlaces.Add(BankFeedPlace.For(line));
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
    }
}

public sealed record PaymentRequest(
    string? InstructionId,
    decimal? Amount,
    string? Currency,
    string? Reference,
    PaymentPayee? Payee,
    string? ReturnOf = null);

public sealed record PaymentPayee(string? AccountNumber, string? Name);

/// <summary>Withdrawals R50: the bank's answer to a payment.</summary>
public sealed record PaymentAnswer(string PaymentId, string Status, string? Reason)
{
    public static PaymentAnswer From(BankPayment payment) => payment.Status == BankPaymentStatus.Rejected
        ? new PaymentAnswer(payment.PaymentId, "Rejected", payment.RejectReason)
        : new PaymentAnswer(payment.PaymentId, "Accepted", null);
}

/// <summary>R45: the wire item; the payer account is sent in full. On a debit line the payer fields carry the payee;
/// <c>endToEndId</c>, <c>returnOf</c> and <c>returnReason</c> come with withdrawals R48.</summary>
public sealed record BankFeedItem(
    string Id,
    DateOnly ValueDate,
    string Direction,
    decimal Amount,
    string Currency,
    string? PayerName,
    string? PayerAccount,
    string? Reference,
    string? EndToEndId,
    string? ReturnOf,
    string? ReturnReason,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Kind = null);

public sealed record BankFeedResponse(IReadOnlyList<BankFeedItem> Items, string Cursor, bool HasMore, decimal Balance);
