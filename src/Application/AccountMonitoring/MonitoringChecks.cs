using System.Text.Json;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>What one monitoring check of a Tenant did: the Customers it read, the alerts it wrote, the Customers that
/// failed.</summary>
public sealed record MonitoringCheckOutcome(int Customers, int Written, int Failed);

/// <summary>
/// Account-monitoring R5, R8, R10 to R14, R16, R17, R19, R20, R32: the monitoring check of one Tenant. It reads every
/// deposit posted, every withdrawal requested and every in-kind transfer requested on a Custodial account at or after
/// <c>checkedThrough</c> minus one hour, works out the rules the Tenant's settings name with the numbers they give at
/// that moment, and writes each alert that is new by its fact key, the alerts of one Customer in one transaction. When
/// every Customer was written, <c>checkedThrough</c> becomes the time the check started. It reads local tables only,
/// changes no row of another aggregate, and closes nothing.
/// </summary>
public class MonitoringChecks(IApplicationDbContext db, ICurrencyCatalog currencies, IFxRate fxRates, ILogger<MonitoringChecks> logger)
{
    /// <summary>R17: the overlap with the last run.</summary>
    public static readonly TimeSpan Overlap = TimeSpan.FromHours(1);

    private static readonly JsonSerializerOptions DetailOptions = new(JsonSerializerDefaults.Web);

    private NewFacts? _facts;

    /// <summary>Checks the Tenant <paramref name="tenantId"/>, started at <paramref name="now"/>.</summary>
    public virtual async Task<MonitoringCheckOutcome> CheckAsync(int tenantId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
        var settings = tenant.Monitoring;

        // R19: a Tenant created after the script has no row yet; it is checked through the time it was created.
        var checkedThrough = await db.MonitoringCheckStates.IgnoreQueryFilters().AsNoTracking()
                                 .Where(state => state.TenantId == tenantId)
                                 .Select(state => (DateTimeOffset?)state.CheckedThrough)
                                 .SingleOrDefaultAsync(cancellationToken)
                             ?? tenant.Created;
        var facts = await NewFactsAsync(tenantId, checkedThrough - Overlap, cancellationToken);
        _facts = facts;

        var written = 0;
        var failed = 0;
        foreach (var customer in facts.Customers)
        {
            try
            {
                written += await CheckCustomerAsync(tenantId, settings, customer.Id, now, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // R17, R40: a failure for one Customer does not stop the next; ids and the type only.
                failed++;
                logger.LogError(
                    "The monitoring check of customer {CustomerId} failed with {FailureType}; the run goes on.",
                    customer.PublicId, exception.GetType().Name);
            }
            finally
            {
                db.ClearTrackedChanges();
            }
        }

        if (failed == 0)
        {
            var state = await db.MonitoringCheckStates.IgnoreQueryFilters()
                .SingleOrDefaultAsync(row => row.TenantId == tenantId, cancellationToken);
            if (state is null)
            {
                db.MonitoringCheckStates.Add(MonitoringCheckState.Create(tenantId, now));
            }
            else
            {
                state.Advance(now);
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ClearTrackedChanges();
        }

        logger.LogInformation(
            "The monitoring check of tenant {TenantId} read {Customers} customer(s), wrote {Written} alert(s) and failed for {Failed}.",
            tenant.PublicId, facts.Customers.Count, written, failed);
        return new MonitoringCheckOutcome(facts.Customers.Count, written, failed);
    }

    /// <summary>Writes the alerts of the new facts of one Customer and returns how many, retried once when another check
    /// wrote one of the same facts first (R5).</summary>
    protected virtual async Task<int> CheckCustomerAsync(
        int tenantId, MonitoringSettings settings, int customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var facts = _facts ?? throw new InvalidOperationException("A customer is checked within a check of its Tenant.");
        try
        {
            return await TryCheckCustomerAsync(tenantId, settings, customerId, facts, now, cancellationToken);
        }
        catch (Common.Exceptions.ValidationException exception) when (IsUniqueConstraint(exception))
        {
            db.ClearTrackedChanges();
            return await TryCheckCustomerAsync(tenantId, settings, customerId, facts, now, cancellationToken);
        }
    }

    private static bool IsUniqueConstraint(Common.Exceptions.ValidationException exception) =>
        exception.Errors.Values.Any(messages => messages.Contains("A unique constraint was violated."));

    private async Task<int> TryCheckCustomerAsync(
        int tenantId, MonitoringSettings settings, int customerId, NewFacts facts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var context = await CustomerContextAsync(customerId, cancellationToken);
        var keys = (await db.MonitoringAlerts.IgnoreQueryFilters().AsNoTracking()
                .Where(alert => alert.CustomerId == customerId && alert.FactKey != null)
                .Select(alert => new { alert.Rule, alert.FactKey })
                .ToListAsync(cancellationToken))
            .Select(alert => (alert.Rule, alert.FactKey!))
            .ToHashSet();
        var alerts = new List<MonitoringAlert>();

        void Raise(MonitoringRule rule, int accountId, int subjectId, object detail)
        {
            // R5: once per rule and fact, open or closed, for the life of the Customer.
            if (!keys.Add((rule, MonitoringAlert.FactKeyOf(subjectId))))
            {
                return;
            }

            var alert = MonitoringAlert.Raise(
                tenantId, customerId, accountId, rule, subjectId, context.Band, JsonSerializer.Serialize(detail, DetailOptions), now);
            alert.CreatedBy = SystemActor.Name;
            alerts.Add(alert);
        }

        var withdrawals = facts.Withdrawals.Where(row => row.CustomerId == customerId).ToList();
        var fold = new Fold(fxRates, currencies);
        var newDeposits = facts.Deposits.Where(row => row.CustomerId == customerId).Select(row => row.Id).ToHashSet();
        var deposits = await DepositsOfAsync(customerId, cancellationToken);

        // R11: ExpectedDeposits, for a Customer whose approved submission states expected deposits, each new deposit
        // after which the deposits of the 365 days that end on its value date pass the band's share of them.
        if (settings.Runs(MonitoringRule.ExpectedDeposits)
            && context.Approved?.Relationship.ExpectedDeposits is { } expected
            && newDeposits.Count > 0)
        {
            var percent = settings.ExpectedDepositsPercent.For(context.Band);
            foreach (var deposit in deposits.Where(row => newDeposits.Contains(row.Id)).OrderBy(row => row.Id))
            {
                var to = deposit.ValueDate;
                var from = to.AddDays(-364);
                var sum = await fold.SumAsync(
                    // The sum this deposit leaves: the deposits posted up to it, so a later read of it finds the same.
                    deposits.Where(row => row.Id <= deposit.Id && !row.Reversed && row.ValueDate >= from && row.ValueDate <= to)
                        .Select(row => (row.Amount, row.Currency, row.ValueDate)),
                    expected.Currency,
                    cancellationToken);
                if (MonitoringRules.DepositsExceed(sum.Amount, expected.Amount, percent))
                {
                    Raise(MonitoringRule.ExpectedDeposits, deposit.AccountId, deposit.Id, new
                    {
                        expected = new { amount = expected.Amount, currency = expected.Currency },
                        submission = context.Approved.Number,
                        percent,
                        received = sum.Amount,
                        deposits = sum.Count,
                        from,
                        to,
                        complete = sum.Complete
                    });
                }
            }
        }

        // R10: PayerName, for a Customer with an approved submission, each new deposit whose payer does not hold the name.
        if (settings.Runs(MonitoringRule.PayerName) && context is { Record: { } record, Approved: { } approved } && newDeposits.Count > 0)
        {
            var names = record.AccountNamesOf(approved);
            var partyIds = record.PartiesIn(approved).Select(party => party.Id).ToList();
            var linkOpen = await db.IdentityVerifications.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(verification => partyIds.Contains(verification.PartyId)
                                          && verification.WithdrawnAt == null
                                          && verification.LinkMechanism == LinkMechanism.FirstPayment
                                          && verification.LinkCompletedAt == null,
                    cancellationToken);
            foreach (var deposit in deposits.Where(row => newDeposits.Contains(row.Id)).OrderBy(row => row.Id))
            {
                if (!MonitoringRules.PayerDiffers(deposit.PayerName, names))
                {
                    continue;
                }

                var earlierDeposits = deposits.Count(row => row.Id < deposit.Id
                    && MonitoringRules.SamePayer(row.PayerName, row.PayerAccount, deposit.PayerName, deposit.PayerAccount));
                Raise(MonitoringRule.PayerName, deposit.AccountId, deposit.Id, new
                {
                    payerName = deposit.PayerName,
                    payerAccount = deposit.PayerAccount,
                    amount = InCurrency(deposit.Amount, deposit.Currency),
                    currency = deposit.Currency,
                    valueDate = deposit.ValueDate,
                    earlierDeposits,
                    firstPaymentLinkOpen = linkOpen
                });
            }
        }

        // R13: NewPayee, a withdrawal to a nominated bank account verified fewer days before its request than the band's.
        if (settings.Runs(MonitoringRule.NewPayee) && withdrawals.Count > 0)
        {
            var payeeIds = withdrawals.Select(row => row.NominatedBankAccountId).Distinct().ToList();
            var payees = await db.NominatedBankAccounts.IgnoreQueryFilters().AsNoTracking()
                .Where(payee => payeeIds.Contains(payee.Id))
                .Select(payee => new { payee.Id, payee.PublicId, payee.ReviewedAt })
                .ToDictionaryAsync(payee => payee.Id, cancellationToken);
            var days = settings.NewPayeeDays.For(context.Band);
            foreach (var withdrawal in withdrawals)
            {
                if (payees[withdrawal.NominatedBankAccountId] is not { ReviewedAt: { } verifiedAt } payee)
                {
                    continue;
                }

                var requestedOn = UtcDay(withdrawal.RequestedAt);
                var verifiedOn = UtcDay(verifiedAt);
                if (MonitoringRules.NewPayee(requestedOn, verifiedOn, days))
                {
                    Raise(MonitoringRule.NewPayee, withdrawal.AccountId, withdrawal.Id,
                        new { nominatedBankAccount = payee.PublicId, verifiedOn, requestedOn, days });
                }
            }
        }

        // R12: InAndOut, what came in within the window that ends on the day of the request against what is asked out.
        if (settings.Runs(MonitoringRule.InAndOut) && withdrawals.Count > 0)
        {
            var days = settings.InAndOutDays.For(context.Band);
            var percent = settings.InAndOutPercent;
            var asked = await WithdrawalsOfAsync(customerId, cancellationToken);
            foreach (var withdrawal in withdrawals.OrderBy(row => row.Id))
            {
                var to = UtcDay(withdrawal.RequestedAt);
                var from = to.AddDays(-days);
                var paidIn = await fold.SumAsync(
                    deposits.Where(row => !row.Reversed && row.ValueDate >= from && row.ValueDate <= to)
                        .Select(row => (row.Amount, row.Currency, row.ValueDate)),
                    withdrawal.Currency,
                    cancellationToken);

                // This withdrawal, and every other one asked for in the window before it that is still asked for.
                var others = asked.Where(row => row.Id < withdrawal.Id
                                                && UtcDay(row.RequestedAt) >= from
                                                && UtcDay(row.RequestedAt) <= to
                                                && !Withdrawn.Contains(row.Status))
                    .Select(row => (row.Amount, row.Currency, UtcDay(row.RequestedAt)));
                var paidOut = await fold.SumAsync(
                    others.Prepend((withdrawal.Amount, withdrawal.Currency, to)), withdrawal.Currency, cancellationToken);
                if (MonitoringRules.InAndOut(paidIn.Amount, paidOut.Amount, percent))
                {
                    Raise(MonitoringRule.InAndOut, withdrawal.AccountId, withdrawal.Id, new
                    {
                        amount = InCurrency(withdrawal.Amount, withdrawal.Currency),
                        currency = withdrawal.Currency,
                        paidIn = paidIn.Amount,
                        paidOut = paidOut.Amount,
                        deposits = paidIn.Count,
                        withdrawals = paidOut.Count,
                        days,
                        percent,
                        from,
                        to,
                        complete = paidIn.Complete && paidOut.Complete
                    });
                }
            }
        }

        // R14: OwnerChange, the flag of the transfer, in either direction.
        if (settings.Runs(MonitoringRule.OwnerChange))
        {
            foreach (var transfer in facts.Transfers.Where(row => row.CustomerId == customerId && row.ChangesBeneficialOwner))
            {
                Raise(MonitoringRule.OwnerChange, transfer.AccountId, transfer.Id, new { direction = transfer.Direction.ToString() });
            }
        }

        if (alerts.Count == 0)
        {
            return 0;
        }

        db.MonitoringAlerts.AddRange(alerts);
        await db.SaveChangesAsync(cancellationToken);
        return alerts.Count;
    }

    /// <summary>§4.3: the deposits of the Customer on Custodial accounts, posted from a bank statement line, reversed or
    /// not; a Reversal is none.</summary>
    private async Task<List<CustomerDeposit>> DepositsOfAsync(int customerId, CancellationToken cancellationToken)
    {
        var rows = await (
                from transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking()
                where transaction.Type != TransactionType.Reversal && transaction.BankReceiptDetail != null
                from leg in transaction.CashLegs
                join account in db.Accounts.IgnoreQueryFilters().CustodialOfCustomers() on leg.AccountId equals account.Id
                where account.CustomerId == customerId
                select new
                {
                    transaction.Id,
                    AccountId = account.Id,
                    transaction.BankReceiptDetail!.ValueDate,
                    transaction.BankReceiptDetail.PayerName,
                    transaction.BankReceiptDetail.PayerAccount,
                    leg.Amount,
                    leg.Currency,
                    Reversed = transaction.ReversedByTransactionId != null
                })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row => new CustomerDeposit(
                row.Id, row.AccountId, row.ValueDate, row.PayerName, row.PayerAccount, row.Amount, row.Currency.Trim(), row.Reversed))
            .OrderBy(row => row.Id)
            .ToList();
    }

    /// <summary>R12: the withdrawals that are no longer asked for.</summary>
    private static readonly WithdrawalStatus[] Withdrawn =
        [WithdrawalStatus.Rejected, WithdrawalStatus.Cancelled, WithdrawalStatus.Failed, WithdrawalStatus.Returned];

    /// <summary>R12: the withdrawals of the Customer from Custodial accounts.</summary>
    private async Task<List<NewWithdrawal>> WithdrawalsOfAsync(int customerId, CancellationToken cancellationToken)
    {
        var rows = await (
                from withdrawal in db.Withdrawals.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters().CustodialOfCustomers() on withdrawal.AccountId equals account.Id
                where account.CustomerId == customerId
                select new NewWithdrawal(
                    withdrawal.Id, account.Id, account.CustomerId!.Value, withdrawal.RequestedAt, withdrawal.NominatedBankAccountId,
                    withdrawal.Amount, withdrawal.Currency, withdrawal.Status))
            .ToListAsync(cancellationToken);
        return rows.Select(row => row with { Currency = row.Currency.Trim() }).ToList();
    }

    /// <summary>An amount with the decimal places of its currency, as the routes show amounts.</summary>
    private decimal InCurrency(decimal amount, string currency) =>
        currencies.TryGet(currency) is { } known ? decimal.Round(amount, known.DecimalPlaces) : amount;

    /// <summary>The UTC day of a time (§11, "Every time is UTC").</summary>
    private static DateOnly UtcDay(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    /// <summary>R32: the band of the approval of the approved submission, or <c>High</c> when there is none.</summary>
    private async Task<CustomerContext> CustomerContextAsync(int customerId, CancellationToken cancellationToken)
    {
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .SingleOrDefaultAsync(row => row.CustomerId == customerId, cancellationToken);
        var approved = record?.Status == DueDiligenceSubmissionStatus.Approved ? record.ApprovedSubmission : null;
        return new CustomerContext(record, approved, approved?.RiskRatingBand ?? RiskBand.High);
    }

    /// <summary>R16, R17: the new facts of Custodial accounts of Customers of the Tenant, recorded at or after
    /// <paramref name="since"/>. A fund account is not monitored (managed-funds R35).</summary>
    private async Task<NewFacts> NewFactsAsync(int tenantId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var custodial = db.Accounts.IgnoreQueryFilters().AsNoTracking().CustodialOfCustomers()
            .Where(account => account.TenantId == tenantId);

        var deposits = await (
                from transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking()
                where transaction.TenantId == tenantId
                      && transaction.Created >= since
                      && transaction.Type != TransactionType.Reversal
                      && transaction.BankReceiptDetail != null
                from leg in transaction.CashLegs
                join account in custodial on leg.AccountId equals account.Id
                select new NewDeposit(transaction.Id, account.Id, account.CustomerId!.Value))
            .Distinct()
            .ToListAsync(cancellationToken);
        var withdrawals = await (
                from withdrawal in db.Withdrawals.IgnoreQueryFilters().AsNoTracking()
                where withdrawal.TenantId == tenantId && withdrawal.RequestedAt >= since
                join account in custodial on withdrawal.AccountId equals account.Id
                select new NewWithdrawal(
                    withdrawal.Id, account.Id, account.CustomerId!.Value, withdrawal.RequestedAt, withdrawal.NominatedBankAccountId,
                    withdrawal.Amount, withdrawal.Currency, withdrawal.Status))
            .ToListAsync(cancellationToken);
        var transfers = await (
                from transfer in db.InKindTransfers.IgnoreQueryFilters().AsNoTracking()
                where transfer.TenantId == tenantId && transfer.RequestedAt >= since
                join account in custodial on transfer.AccountId equals account.Id
                select new NewTransfer(transfer.Id, account.Id, account.CustomerId!.Value, transfer.Direction, transfer.ChangesBeneficialOwner))
            .ToListAsync(cancellationToken);

        var customerIds = deposits.Select(row => row.CustomerId)
            .Concat(withdrawals.Select(row => row.CustomerId))
            .Concat(transfers.Select(row => row.CustomerId))
            .Distinct().ToList();
        var customers = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => customerIds.Contains(user.Id))
            .OrderBy(user => user.Id)
            .Select(user => new FactCustomer(user.Id, user.PublicId))
            .ToListAsync(cancellationToken);
        return new NewFacts(customers, deposits, withdrawals.Select(row => row with { Currency = row.Currency.Trim() }).ToList(), transfers);
    }

    private sealed record FactCustomer(int Id, Guid PublicId);

    private sealed record NewDeposit(int Id, int AccountId, int CustomerId);

    /// <summary>§4.3: an amount folded into another currency at the stored rate of its own day, the row of the directed
    /// pair with the latest date on or before that day and none more than 4 days older; an amount with no such row is
    /// left out of a sum, never counted at a rate of 1 (customer-performance R12; valuation-history R10).</summary>
    private sealed class Fold(IFxRate fxRates, ICurrencyCatalog currencies)
    {
        private readonly Dictionary<(string From, string To, DateOnly Day), decimal?> _rates = [];

        public async Task<(decimal Amount, int Count, bool Complete)> SumAsync(
            IEnumerable<(decimal Amount, string Currency, DateOnly Day)> amounts, string currency, CancellationToken cancellationToken)
        {
            var places = currencies.TryGet(currency)?.DecimalPlaces ?? 2;
            var total = 0m;
            var count = 0;
            var complete = true;
            foreach (var (amount, from, day) in amounts)
            {
                if (from == currency)
                {
                    total += amount;
                    count++;
                    continue;
                }

                if (await RateAsync(from, currency, day, cancellationToken) is { } rate)
                {
                    total += decimal.Round(amount * rate, places, MidpointRounding.AwayFromZero);
                    count++;
                }
                else
                {
                    complete = false;
                }
            }

            return (decimal.Round(total, places), count, complete);
        }

        private async Task<decimal?> RateAsync(string from, string to, DateOnly day, CancellationToken cancellationToken)
        {
            if (_rates.TryGetValue((from, to, day), out var known))
            {
                return known;
            }

            decimal? rate = null;
            try
            {
                var reading = await fxRates.GetRateDetailAsync(
                    from, to, new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), cancellationToken);
                if (ValuationRules.IsFresh(reading.AsOfDate, day))
                {
                    rate = reading.Rate;
                }
            }
            catch (FxRateNotFoundException)
            {
            }

            _rates[(from, to, day)] = rate;
            return rate;
        }
    }

    private sealed record CustomerDeposit(
        int Id,
        int AccountId,
        DateOnly ValueDate,
        string? PayerName,
        string? PayerAccount,
        decimal Amount,
        string Currency,
        bool Reversed);

    private sealed record NewWithdrawal(
        int Id,
        int AccountId,
        int CustomerId,
        DateTimeOffset RequestedAt,
        int NominatedBankAccountId,
        decimal Amount,
        string Currency,
        WithdrawalStatus Status);

    private sealed record NewTransfer(int Id, int AccountId, int CustomerId, TransferDirection Direction, bool ChangesBeneficialOwner);

    private sealed record NewFacts(
        IReadOnlyList<FactCustomer> Customers,
        IReadOnlyList<NewDeposit> Deposits,
        IReadOnlyList<NewWithdrawal> Withdrawals,
        IReadOnlyList<NewTransfer> Transfers);

    private sealed record CustomerContext(DueDiligenceRecord? Record, DueDiligenceSubmission? Approved, RiskBand Band);
}
