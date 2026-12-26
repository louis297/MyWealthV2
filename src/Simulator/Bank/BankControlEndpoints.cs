using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Control;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Worlds;

namespace MyWealthV2.Simulator.Bank;

/// <summary>Deposit matching R40, R41, R46, withdrawals R52–R55 and bank-returns R14, R15: the simulator bank on the
/// control surface.</summary>
public static class BankControlEndpoints
{
    public static RouteGroupBuilder MapBankControlEndpoints(this RouteGroupBuilder control)
    {
        var bank = control.MapGroup("/bank").WithTags("Bank");
        bank.MapGet("/accounts", GetAccountsAsync);
        bank.MapPost("/accounts", OpenAccountAsync);
        bank.MapGet("/accounts/{accountNumber}/statement-lines", GetLinesAsync);
        bank.MapPost("/receipts", AddReceiptAsync);
        bank.MapPost("/charges", AddChargeAsync);
        bank.MapPost("/interest", AddInterestAsync);
        bank.MapPost("/payment-mode", SetPaymentModeAsync);
        bank.MapGet("/payments", GetPaymentsAsync);
        bank.MapPost("/payments/{paymentId}/execute", ExecutePaymentAsync);
        bank.MapPost("/payments/{paymentId}/return", ReturnPaymentAsync);
        bank.MapPost("/lines/{outsideId}/recall", RecallAsync);
        return control;
    }

    private static async Task<IResult> GetAccountsAsync(SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var accounts = await db.BankAccounts.AsNoTracking().OrderBy(account => account.AccountNumber).ToListAsync(cancellationToken);
        var balances = await BalancesAsync(db, cancellationToken);
        var statementBalances = await BankStatementBalance.AtLastPlaceAsync(db, cancellationToken);
        var items = accounts.Select(account => BankAccountItem.From(
            account, balances.GetValueOrDefault(account.Id), statementBalances.GetValueOrDefault(account.Id))).ToList();
        return Results.Ok(new BankAccountList(items));
    }

    private static async Task<IResult> OpenAccountAsync(
        OpenBankAccountRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        if (!BankRules.IsAccountNumber(body.AccountNumber))
        {
            return ControlEndpoints.Refused("AccountNumber",
                "accountNumber must be 1 to 34 letters, digits, spaces and hyphens, with no two spaces in a row.");
        }

        if (!BankRules.IsCurrency(body.Currency))
        {
            return ControlEndpoints.Refused("Currency", "currency must be three upper-case letters.");
        }

        if (!BankRules.IsName(body.Name))
        {
            return ControlEndpoints.Refused("Name", "name must be 1 to 140 characters.");
        }

        var number = body.AccountNumber!.Trim();
        if (await db.BankAccounts.AnyAsync(account => account.AccountNumber == number, http.RequestAborted))
        {
            return ControlEndpoints.Refused("AccountNumber", "An account with this number is already open.");
        }

        var world = await db.Worlds.AsNoTracking().SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var account = BankAccount.Open(number, body.Currency!, body.Name!.Trim(), world.Now(realNow));
        db.BankAccounts.Add(account);
        Log(db, http, world, realNow, ControlActions.BankAccountOpened, body);
        await db.SaveChangesAsync(http.RequestAborted);
        return Results.Created($"/control/bank/accounts/{Uri.EscapeDataString(account.AccountNumber)}", BankAccountItem.From(account, 0m, 0m));
    }

    internal static async Task<IResult> AddReceiptAsync(
        AddReceiptRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        var number = body.AccountNumber?.Trim() ?? "";
        var account = number.Length == 0
            ? null
            : await db.BankAccounts.AsNoTracking().SingleOrDefaultAsync(row => row.AccountNumber == number, http.RequestAborted);
        if (account is null)
        {
            return ControlEndpoints.Refused("AccountNumber", "accountNumber must be an open account.");
        }

        if (!BankRules.IsAmount(body.Amount))
        {
            return ControlEndpoints.Refused("Amount", "amount must be greater than zero, with at most 4 decimal places.");
        }

        if (body.Reference?.Length > BankRules.FreeTextMaxLength)
        {
            return ControlEndpoints.Refused("Reference", "reference must be at most 140 characters.");
        }

        if (body.PayerName?.Length > BankRules.FreeTextMaxLength)
        {
            return ControlEndpoints.Refused("PayerName", "payerName must be at most 140 characters.");
        }

        if (body.PayerAccount?.Length > BankRules.AccountNumberMaxLength)
        {
            return ControlEndpoints.Refused("PayerAccount", "payerAccount must be at most 34 characters.");
        }

        var availableAfter = BankRules.AvailableAfter(body.AvailableAfter);
        if (availableAfter is null)
        {
            return ControlEndpoints.Refused("AvailableAfter", "availableAfter must be an ISO 8601 duration from PT0S to P30D.");
        }

        if (body.OmitFromFeed == true && body.DeliverTwice == true)
        {
            return ControlEndpoints.Refused("OmitFromFeed", "omitFromFeed cannot be set with deliverTwice.");
        }

        var world = await db.Worlds.SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var simulatorNow = world.Now(realNow);
        var today = DateOnly.FromDateTime(simulatorNow.UtcDateTime);
        var valueDate = body.ValueDate ?? today;
        if (valueDate > today)
        {
            return ControlEndpoints.Refused("ValueDate", "valueDate cannot be after the simulator date.");
        }

        var line = BankLine.Receipt(
            world.TakeLineOutsideId(),
            account.Id,
            body.Amount!.Value,
            valueDate,
            BankRules.Text(body.PayerName),
            BankRules.Text(body.PayerAccount),
            BankRules.Text(body.Reference),
            simulatorNow,
            simulatorNow + availableAfter.Value,
            body.DeliverTwice ?? false,
            body.OmitFromFeed ?? false);
        db.BankLines.Add(line);
        Log(db, http, world, realNow, ControlActions.BankReceiptAdded, body);
        try
        {
            await db.SaveChangesAsync(http.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The world was changed by another write. Read it again and retry.");
        }

        return Results.Created($"/control/bank/accounts/{Uri.EscapeDataString(account.AccountNumber)}/statement-lines",
            new AddedReceipt(line.OutsideId));
    }

    /// <summary>
    /// Bank-reconciliation R27, R28: a fee the bank takes from an open account, as a debit line with no payee and no
    /// payment ids. The fields follow a receipt's rules (deposit-matching R41); a 400 writes nothing.
    /// </summary>
    internal static async Task<IResult> AddChargeAsync(
        AddChargeRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        var number = body.AccountNumber?.Trim() ?? "";
        var account = number.Length == 0
            ? null
            : await db.BankAccounts.AsNoTracking().SingleOrDefaultAsync(row => row.AccountNumber == number, http.RequestAborted);
        if (account is null)
        {
            return ControlEndpoints.Refused("AccountNumber", "accountNumber must be an open account.");
        }

        if (!BankRules.IsAmount(body.Amount))
        {
            return ControlEndpoints.Refused("Amount", "amount must be greater than zero, with at most 4 decimal places.");
        }

        if (body.Reference?.Length > BankRules.FreeTextMaxLength)
        {
            return ControlEndpoints.Refused("Reference", "reference must be at most 140 characters.");
        }

        var availableAfter = BankRules.AvailableAfter(body.AvailableAfter);
        if (availableAfter is null)
        {
            return ControlEndpoints.Refused("AvailableAfter", "availableAfter must be an ISO 8601 duration from PT0S to P30D.");
        }

        var world = await db.Worlds.SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var simulatorNow = world.Now(realNow);
        var today = DateOnly.FromDateTime(simulatorNow.UtcDateTime);
        var valueDate = body.ValueDate ?? today;
        if (valueDate > today)
        {
            return ControlEndpoints.Refused("ValueDate", "valueDate cannot be after the simulator date.");
        }

        var line = BankLine.Charge(
            world.TakeLineOutsideId(),
            account.Id,
            body.Amount!.Value,
            valueDate,
            BankRules.Text(body.Reference),
            simulatorNow,
            simulatorNow + availableAfter.Value,
            body.OmitFromFeed ?? false);
        db.BankLines.Add(line);
        Log(db, http, world, realNow, ControlActions.BankChargeAdded, body);
        try
        {
            await db.SaveChangesAsync(http.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The world was changed by another write. Read it again and retry.");
        }

        return Results.Created($"/control/bank/accounts/{Uri.EscapeDataString(account.AccountNumber)}/statement-lines",
            new AddedReceipt(line.OutsideId));
    }

    /// <summary>
    /// Interest-run R43: interest the bank pays on an open account, as a credit line of kind Interest. The operator types
    /// the amount; the fields follow a bank charge's rules (bank-reconciliation R27); a 400 writes nothing.
    /// </summary>
    internal static async Task<IResult> AddInterestAsync(
        AddInterestRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        var number = body.AccountNumber?.Trim() ?? "";
        var account = number.Length == 0
            ? null
            : await db.BankAccounts.AsNoTracking().SingleOrDefaultAsync(row => row.AccountNumber == number, http.RequestAborted);
        if (account is null)
        {
            return ControlEndpoints.Refused("AccountNumber", "accountNumber must be an open account.");
        }

        if (!BankRules.IsAmount(body.Amount))
        {
            return ControlEndpoints.Refused("Amount", "amount must be greater than zero, with at most 4 decimal places.");
        }

        if (body.Reference?.Length > BankRules.FreeTextMaxLength)
        {
            return ControlEndpoints.Refused("Reference", "reference must be at most 140 characters.");
        }

        var availableAfter = BankRules.AvailableAfter(body.AvailableAfter);
        if (availableAfter is null)
        {
            return ControlEndpoints.Refused("AvailableAfter", "availableAfter must be an ISO 8601 duration from PT0S to P30D.");
        }

        var world = await db.Worlds.SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var simulatorNow = world.Now(realNow);
        var today = DateOnly.FromDateTime(simulatorNow.UtcDateTime);
        var valueDate = body.ValueDate ?? today;
        if (valueDate > today)
        {
            return ControlEndpoints.Refused("ValueDate", "valueDate cannot be after the simulator date.");
        }

        var line = BankLine.Interest(
            world.TakeLineOutsideId(),
            account.Id,
            body.Amount!.Value,
            valueDate,
            BankRules.Text(body.Reference) ?? "Interest",
            simulatorNow,
            simulatorNow + availableAfter.Value,
            body.OmitFromFeed ?? false);
        db.BankLines.Add(line);
        Log(db, http, world, realNow, ControlActions.BankInterestPaid, body);
        try
        {
            await db.SaveChangesAsync(http.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The world was changed by another write. Read it again and retry.");
        }

        return Results.Created($"/control/bank/accounts/{Uri.EscapeDataString(account.AccountNumber)}/statement-lines",
            new AddedReceipt(line.OutsideId));
    }

    /// <summary>Withdrawals R52: how the bank answers new payments. A reset sets <c>Execute</c> (R56).</summary>
    private static Task<IResult> SetPaymentModeAsync(
        PaymentModeRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        if (!Enum.TryParse<BankPaymentMode>(body.Mode, ignoreCase: false, out var mode)
            || !Enum.IsDefined(mode)
            || int.TryParse(body.Mode, out _))
        {
            return Task.FromResult(ControlEndpoints.Refused("Mode", "mode must be Execute, Hold or Reject."));
        }

        return ControlEndpoints.WriteAsync(http, db, time, ControlActions.BankPaymentModeChanged, body,
            (world, _) => world.SetPaymentMode(mode, body.Reason));
    }

    /// <summary>Withdrawals R53: a held payment is executed, and its debit line enters the feed at once.</summary>
    private static async Task<IResult> ExecutePaymentAsync(
        string paymentId,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        var payment = await db.BankPayments.SingleOrDefaultAsync(row => row.PaymentId == paymentId, http.RequestAborted);
        if (payment is null)
        {
            return Results.NotFound();
        }

        if (payment.Status != BankPaymentStatus.Held)
        {
            return ControlEndpoints.Refused("Status", $"Only a held payment can be executed; this one is {payment.Status}.");
        }

        var world = await db.Worlds.SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var simulatorNow = world.Now(realNow);
        var valueDate = DateOnly.FromDateTime(simulatorNow.UtcDateTime);
        // Bank-returns R13: a held return pays the receipt's original payer.
        var receipt = payment.ReturnOfLineId is long receiptId
            ? await db.BankLines.AsNoTracking().SingleAsync(row => row.Id == receiptId, http.RequestAborted)
            : null;
        var line = receipt is not null
            ? BankLine.ReceiptReturn(world.TakeLineOutsideId(), payment, receipt, valueDate, simulatorNow)
            : BankLine.Payment(world.TakeLineOutsideId(), payment, valueDate, simulatorNow);
        // Fund-dealing R31: it arrives on the payee's account of this bank.
        var payer = await db.BankAccounts.AsNoTracking().SingleAsync(row => row.Id == payment.BankAccountId, http.RequestAborted);
        var arrival = await BankTransfers.PayeeAccountIdAsync(db, payment, payer, http.RequestAborted) is int payeeId
            ? BankLine.PaymentArrival(world.TakeLineOutsideId(), payment, payer, payeeId, valueDate, simulatorNow)
            : null;
        return await SaveWithLineAsync(db, http, world, realNow, line, ControlActions.BankPaymentExecuted, new { paymentId },
            payment, () => payment.Executed(line.Id), arrival);
    }

    /// <summary>Bank-returns R14: the payer's bank takes back a receipt, as a debit line that names it, available
    /// after <c>availableAfter</c>.</summary>
    internal static async Task<IResult> RecallAsync(
        string outsideId,
        RecallRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        var receipt = await db.BankLines.AsNoTracking().SingleOrDefaultAsync(row => row.OutsideId == outsideId, http.RequestAborted);
        if (receipt is null)
        {
            return Results.NotFound();
        }

        if (!await BankReturns.IsReturnableAsync(db, receipt, http.RequestAborted))
        {
            return ControlEndpoints.Refused(
                "Status", "Only a receipt that was not returned or recalled before can be recalled.");
        }

        var reason = body.Reason?.Trim();
        if (reason is not { Length: >= 1 and <= BankRules.FreeTextMaxLength })
        {
            return ControlEndpoints.Refused("Reason", "reason must be 1 to 140 characters.");
        }

        var availableAfter = BankRules.AvailableAfter(body.AvailableAfter);
        if (availableAfter is null)
        {
            return ControlEndpoints.Refused("AvailableAfter", "availableAfter must be an ISO 8601 duration from PT0S to P30D.");
        }

        var world = await db.Worlds.SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var simulatorNow = world.Now(realNow);
        var line = BankLine.Recall(
            world.TakeLineOutsideId(), receipt, reason, DateOnly.FromDateTime(simulatorNow.UtcDateTime),
            simulatorNow, simulatorNow + availableAfter.Value);
        db.BankLines.Add(line);
        Log(db, http, world, realNow, ControlActions.BankReceiptRecalled, new { outsideId, reason, body.AvailableAfter });
        try
        {
            await db.SaveChangesAsync(http.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The world was changed by another write. Read it again and retry.");
        }

        return Results.Ok(new AddedReceipt(line.OutsideId));
    }

    /// <summary>Withdrawals R54: the payee's bank sends an executed payment back, as a credit line that names its debit
    /// line, available after <c>availableAfter</c>.</summary>
    private static async Task<IResult> ReturnPaymentAsync(
        string paymentId,
        ReturnPaymentRequest body,
        HttpContext http,
        SimulatorDbContext db,
        TimeProvider time)
    {
        var payment = await db.BankPayments.SingleOrDefaultAsync(row => row.PaymentId == paymentId, http.RequestAborted);
        if (payment is null)
        {
            return Results.NotFound();
        }

        if (payment.Status != BankPaymentStatus.Executed || payment.DebitLineId is not long debitLineId)
        {
            return ControlEndpoints.Refused("Status", $"Only an executed payment can be returned; this one is {payment.Status}.");
        }

        var reason = body.Reason?.Trim();
        if (reason is not { Length: >= 1 and <= BankRules.FreeTextMaxLength })
        {
            return ControlEndpoints.Refused("Reason", "reason must be 1 to 140 characters.");
        }

        var availableAfter = BankRules.AvailableAfter(body.AvailableAfter);
        if (availableAfter is null)
        {
            return ControlEndpoints.Refused("AvailableAfter", "availableAfter must be an ISO 8601 duration from PT0S to P30D.");
        }

        var world = await db.Worlds.SingleAsync(http.RequestAborted);
        var realNow = time.GetUtcNow();
        var simulatorNow = world.Now(realNow);
        var valueDate = DateOnly.FromDateTime(simulatorNow.UtcDateTime);
        var line = BankLine.PaymentReturn(
            world.TakeLineOutsideId(), payment, debitLineId, reason, valueDate, simulatorNow, simulatorNow + availableAfter.Value);
        // Fund-dealing R31: the money leaves the payee's account of this bank again.
        var payer = await db.BankAccounts.AsNoTracking().SingleAsync(row => row.Id == payment.BankAccountId, http.RequestAborted);
        var taken = await BankTransfers.ArrivalAsync(db, payment, payer, http.RequestAborted) is { } arrival
            ? BankLine.Recall(world.TakeLineOutsideId(), arrival, reason, valueDate, simulatorNow, simulatorNow + availableAfter.Value)
            : null;
        return await SaveWithLineAsync(db, http, world, realNow, line, ControlActions.BankPaymentReturned,
            new { paymentId, reason, body.AvailableAfter }, payment, () => payment.Returned(line.Id), taken);
    }

    /// <summary>Withdrawals R55: the payments, newest first, with the lines they caused.</summary>
    private static async Task<IResult> GetPaymentsAsync(
        SimulatorDbContext db,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken)
    {
        var size = Math.Clamp(pageSize ?? 50, 1, 200);
        var number = Math.Max(page ?? 1, 1);
        var total = await db.BankPayments.CountAsync(cancellationToken);
        var rows = await (
                from payment in db.BankPayments.AsNoTracking()
                join account in db.BankAccounts.AsNoTracking() on payment.BankAccountId equals account.Id
                orderby payment.Id descending
                select new
                {
                    payment,
                    account.AccountNumber,
                    account.Currency,
                    Debit = db.BankLines.Where(line => line.Id == payment.DebitLineId).Select(line => line.OutsideId).FirstOrDefault(),
                    Return = db.BankLines.Where(line => line.Id == payment.ReturnLineId).Select(line => line.OutsideId).FirstOrDefault()
                })
            .Skip((number - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        var items = rows.Select(row => PaymentItem.From(row.payment, row.Debit, row.Return) with
        {
            AccountNumber = row.AccountNumber,
            Currency = row.Currency.Trim()
        }).ToList();
        return Results.Ok(new PaymentPage(items, number, size, total));
    }

    /// <summary>Adds <paramref name="line"/>, and <paramref name="onOtherAccount"/> when the payment also moves the payee's account
    /// of this bank, links the first with <paramref name="link"/> and logs the action, in one transaction. A concurrent write on
    /// the world row is 409.</summary>
    private static async Task<IResult> SaveWithLineAsync(
        SimulatorDbContext db,
        HttpContext http,
        World world,
        DateTimeOffset realNow,
        BankLine line,
        string action,
        object detail,
        BankPayment payment,
        Action link,
        BankLine? onOtherAccount = null)
    {
        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(http.RequestAborted);
                db.BankLines.Add(line);
                if (onOtherAccount is not null)
                {
                    db.BankLines.Add(onOtherAccount);
                }

                Log(db, http, world, realNow, action, detail);
                await db.SaveChangesAsync(http.RequestAborted);
                link();
                await db.SaveChangesAsync(http.RequestAborted);
                await transaction.CommitAsync(http.RequestAborted);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The world was changed by another write. Read it again and retry.");
        }

        var debit = await db.BankLines.AsNoTracking().Where(row => row.Id == payment.DebitLineId).Select(row => row.OutsideId)
            .FirstOrDefaultAsync(http.RequestAborted);
        var returned = await db.BankLines.AsNoTracking().Where(row => row.Id == payment.ReturnLineId).Select(row => row.OutsideId)
            .FirstOrDefaultAsync(http.RequestAborted);
        return Results.Ok(PaymentItem.From(payment, debit, returned));
    }

    private static async Task<IResult> GetLinesAsync(string accountNumber, SimulatorDbContext db, CancellationToken cancellationToken)
    {
        var account = await db.BankAccounts.AsNoTracking()
            .SingleOrDefaultAsync(row => row.AccountNumber == accountNumber, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        var lines = await db.BankLines.AsNoTracking()
            .Where(line => line.BankAccountId == account.Id)
            .OrderBy(line => line.Id)
            .ToListAsync(cancellationToken);
        var places = (await db.BankFeedPlaces.AsNoTracking()
                .Where(place => place.BankAccountId == account.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(place => place.BankLineId, place => place.Place);
        var items = lines.Select(line => new BankLineItem(
            line.OutsideId,
            line.ValueDate,
            line.Direction == BankLine.CreditDirection ? "Credit" : "Debit",
            line.Amount,
            account.Currency,
            line.PayerName,
            line.PayerAccount,
            line.Reference,
            line.PostedAt,
            line.AvailableAt,
            line.DeliverTwice,
            line.OmitFromFeed,
            places[line.Id].Order().ToList(),
            line.Kind == BankLine.InterestKind ? "Interest" : "Transfer")).ToList();
        return Results.Ok(new BankLineList(items));
    }

    private static async Task<Dictionary<int, decimal>> BalancesAsync(SimulatorDbContext db, CancellationToken cancellationToken) =>
        await db.BankLines.AsNoTracking()
            .GroupBy(line => line.BankAccountId)
            .Select(group => new { group.Key, Balance = group.Sum(line => line.Direction == BankLine.CreditDirection ? line.Amount : -line.Amount) })
            .ToDictionaryAsync(row => row.Key, row => row.Balance, cancellationToken);

    private static void Log(SimulatorDbContext db, HttpContext http, World world, DateTimeOffset realNow, string action, object body) =>
        db.ControlLog.Add(ControlLogEntry.Create(
            realNow,
            world.Now(realNow),
            ControlEndpoints.Actor(http.User),
            action,
            JsonSerializer.Serialize(body, body.GetType(), ControlEndpoints.DetailJson)));
}

public sealed record OpenBankAccountRequest(string? AccountNumber, string? Currency, string? Name);

public sealed record AddReceiptRequest(
    string? AccountNumber,
    decimal? Amount,
    string? Reference,
    string? PayerName,
    string? PayerAccount,
    DateOnly? ValueDate,
    string? AvailableAfter,
    bool? DeliverTwice,
    bool? OmitFromFeed = null);

/// <summary>Bank-reconciliation R27: a bank charge.</summary>
public sealed record AddChargeRequest(
    string? AccountNumber,
    decimal? Amount,
    string? Reference,
    DateOnly? ValueDate,
    string? AvailableAfter,
    bool? OmitFromFeed);

/// <summary>Interest-run R43: interest the bank pays on a trust account.</summary>
public sealed record AddInterestRequest(
    string? AccountNumber,
    decimal? Amount,
    string? Reference,
    DateOnly? ValueDate,
    string? AvailableAfter,
    bool? OmitFromFeed);

public sealed record AddedReceipt(string Id);

/// <summary><c>Balance</c> is every line, placed or not (deposit-matching R46); <c>StatementBalance</c> the balance the
/// feed would answer at the account's last place (bank-reconciliation R29).</summary>
public sealed record BankAccountItem(
    string AccountNumber,
    string Currency,
    string Name,
    DateTimeOffset OpenedAt,
    decimal Balance,
    decimal StatementBalance)
{
    public static BankAccountItem From(BankAccount account, decimal balance, decimal statementBalance) =>
        new(account.AccountNumber, account.Currency.Trim(), account.Name, account.OpenedAt, balance, statementBalance);
}

public sealed record BankAccountList(IReadOnlyList<BankAccountItem> Items);

public sealed record BankLineItem(
    string Id,
    DateOnly ValueDate,
    string Direction,
    decimal Amount,
    string Currency,
    string? PayerName,
    string? PayerAccount,
    string? Reference,
    DateTimeOffset PostedAt,
    DateTimeOffset AvailableAt,
    bool DeliverTwice,
    bool OmitFromFeed,
    IReadOnlyList<long> Places,
    string Kind = "Transfer");

public sealed record BankLineList(IReadOnlyList<BankLineItem> Items);

public sealed record PaymentModeRequest(string? Mode, string? Reason);

public sealed record ReturnPaymentRequest(string? Reason, string? AvailableAfter);

public sealed record RecallRequest(string? Reason, string? AvailableAfter);

/// <summary>Withdrawals R55: a payment in the simulator bank's books.</summary>
public sealed record PaymentItem(
    string PaymentId,
    string AccountNumber,
    string Currency,
    string InstructionId,
    decimal Amount,
    string? Reference,
    string? PayeeAccountNumber,
    string? PayeeName,
    string Status,
    string Mode,
    string? RejectReason,
    DateTimeOffset ReceivedAt,
    string? DebitLineId,
    string? ReturnLineId,
    string? ReturnOfLineId = null)
{
    public static PaymentItem From(BankPayment payment, string? debitLineId, string? returnLineId) => new(
        payment.PaymentId,
        "",
        "",
        payment.InstructionId,
        payment.Amount,
        payment.Reference,
        payment.PayeeAccountNumber,
        payment.PayeeName,
        payment.Status.ToString(),
        payment.Mode.ToString(),
        payment.RejectReason,
        payment.ReceivedAt,
        debitLineId,
        returnLineId,
        payment.ReturnOf);
}

public sealed record PaymentPage(IReadOnlyList<PaymentItem> Items, int Page, int PageSize, int TotalCount);
