using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdjustmentRequests;
using MyWealthV2.Application.InKindTransfers;
using MyWealthV2.Application.NominatedBankAccounts.Commands;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Withdrawals.Commands;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R24, R25: the requests on Custodial accounts, each moved by the person its flow names into every
/// status a person can set: an Adviser requests, the demo TenantAdmin decides, and the second demo TenantAdmin decides
/// an adjustment the first requested. Approved requests go on through the worker.
/// </summary>
public static class RichSeedRequests
{
    public static async Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        IReadOnlyList<RichSeedCustodial.OpenedAccount> accounts,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var keys = new IdempotencyKeys(settings);
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var secondAdmin = directory[DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail];
        var account = accounts[0];
        var adviser = directory[account.AdviserEmail];
        var customer = directory[account.CustomerEmail];
        var customerName = await NameAsync(services, customer, cancellationToken);
        var other = accounts.Count > 1 ? accounts[1] : account;

        // Bank account checks: verified (used by the withdrawals), pending, rejected and removed.
        async Task<Guid> AddBankAccountAsync(string bank, string name, string number) =>
            await actor.SendAsync(adviser, new AddNominatedBankAccountCommand
            {
                CustomerId = customer,
                Currency = account.Currency,
                BankName = bank,
                AccountName = name,
                AccountNumber = number
            }, cancellationToken);

        var verified = await AddBankAccountAsync("Westpac", customerName, "SIM-RICH-0001");
        await actor.SendAsync(tenantAdmin, new VerifyNominatedBankAccountCommand
        {
            Id = verified,
            Note = "Checked against a bank statement.",
            RowVersion = await RowVersionAsync(services, db => db.NominatedBankAccounts.Where(row => row.PublicId == verified).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);
        await AddBankAccountAsync("ANZ", customerName, "SIM-RICH-0002");
        var rejected = await AddBankAccountAsync("ASB", "J Smith Family Trust", "SIM-RICH-0003");
        await actor.SendAsync(tenantAdmin, new RejectNominatedBankAccountCommand
        {
            Id = rejected,
            Note = "The name on the account is not the customer's.",
            RowVersion = await RowVersionAsync(services, db => db.NominatedBankAccounts.Where(row => row.PublicId == rejected).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);
        var removed = await AddBankAccountAsync("Kiwibank", customerName, "SIM-RICH-0004");
        await actor.SendAsync(adviser, new RemoveNominatedBankAccountCommand
        {
            Id = removed,
            Note = "The customer closed this account.",
            RowVersion = await RowVersionAsync(services, db => db.NominatedBankAccounts.Where(row => row.PublicId == removed).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);

        // Withdrawals: requested, approved, rejected and cancelled.
        var withdrawals = new List<Guid>();
        foreach (var (amount, index) in new[] { 1_000m, 2_500m, 750m, 1_200m }.Select((amount, index) => (amount, index)))
        {
            withdrawals.Add(CreatedId(await actor.SendAsync(adviser, new RequestWithdrawalCommand
            {
                AccountId = account.Id,
                NominatedBankAccountId = verified,
                Amount = amount,
                Reference = $"RICH-W{index + 1}",
                Memo = "Withdrawal to the customer's bank",
                IdempotencyKey = keys.For("withdrawal", index)
            }, cancellationToken)));
        }

        Task<string> WithdrawalVersion(Guid id) =>
            RowVersionAsync(services, db => db.Withdrawals.Where(row => row.PublicId == id).Select(row => row.RowVersion), cancellationToken);
        await actor.SendAsync(tenantAdmin, new ApproveWithdrawalCommand { Id = withdrawals[1], RowVersion = await WithdrawalVersion(withdrawals[1]) }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new RejectWithdrawalCommand
        {
            Id = withdrawals[2], Note = "Cash is held for a trade that has not settled.", RowVersion = await WithdrawalVersion(withdrawals[2])
        }, cancellationToken);
        await actor.SendAsync(adviser, new CancelWithdrawalCommand
        {
            Id = withdrawals[3], Note = "The customer changed their mind.", RowVersion = await WithdrawalVersion(withdrawals[3])
        }, cancellationToken);

        // Adjustments: requested by the demo TenantAdmin, decided by the second.
        var adjustments = new List<Guid>();
        foreach (var (reason, amount, memo, index) in new[]
                 {
                     ("EntryError", 12.34m, "Interest credited short in March", 0),
                     ("ReconciliationBreak", 250m, "Bank statement shows a receipt the ledger lacks", 1),
                     ("Other", 5m, "Rounding on a closed fee period", 2),
                     ("EntryError", 40m, "Duplicate of an earlier request", 3)
                 })
        {
            adjustments.Add(CreatedId(await actor.SendAsync(tenantAdmin, new RequestAdjustmentCommand
            {
                AccountId = other.Id,
                Reason = reason,
                Memo = memo,
                Amount = amount,
                IdempotencyKey = keys.For("adjustment", index)
            }, cancellationToken)));
        }

        Task<string> AdjustmentVersion(Guid id) =>
            RowVersionAsync(services, db => db.AdjustmentRequests.Where(row => row.PublicId == id).Select(row => row.RowVersion), cancellationToken);
        await actor.SendAsync(secondAdmin, new ApproveAdjustmentRequestCommand { Id = adjustments[1], RowVersion = await AdjustmentVersion(adjustments[1]) }, cancellationToken);
        await actor.SendAsync(secondAdmin, new RejectAdjustmentRequestCommand
        {
            Id = adjustments[2], Note = "Below the amount we adjust for.", RowVersion = await AdjustmentVersion(adjustments[2])
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new CancelAdjustmentRequestCommand
        {
            Id = adjustments[3], Note = "Raised twice.", RowVersion = await AdjustmentVersion(adjustments[3])
        }, cancellationToken);

        // In-kind transfers in: requested, approved, rejected and cancelled.
        var instrument = await InstrumentAsync(services, account.Currency == "USD" ? "VTI" : "AIA", cancellationToken);
        var transfers = new List<Guid>();
        foreach (var (quantity, index) in new[] { 10m, 25m, 40m, 5m }.Select((quantity, index) => (quantity, index)))
        {
            transfers.Add(CreatedId(await actor.SendAsync(adviser, new RequestInKindTransferCommand
            {
                AccountId = account.Id,
                Direction = "In",
                InstrumentId = instrument,
                Quantity = quantity,
                Cost = quantity * 200m,
                AcquiredOn = new DateOnly(2024, 5, 1).AddDays(index * 30),
                ChangesBeneficialOwner = false,
                Counterparty = new CounterpartyBody
                {
                    Name = "Sharesies",
                    Account = $"SHR-{100200 + index}",
                    HolderName = customerName
                },
                Memo = "Shares moved from the customer's previous broker",
                IdempotencyKey = keys.For("in-kind-transfer", index)
            }, cancellationToken)));
        }

        Task<string> TransferVersion(Guid id) =>
            RowVersionAsync(services, db => db.InKindTransfers.Where(row => row.PublicId == id).Select(row => row.RowVersion), cancellationToken);
        await actor.SendAsync(tenantAdmin, new ApproveInKindTransferCommand { Id = transfers[1], RowVersion = await TransferVersion(transfers[1]) }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new RejectInKindTransferCommand
        {
            Id = transfers[2], Note = "The holder name does not match the customer.", RowVersion = await TransferVersion(transfers[2])
        }, cancellationToken);
        await actor.SendAsync(adviser, new CancelInKindTransferCommand
        {
            Id = transfers[3], Note = "Sent to the wrong account.", RowVersion = await TransferVersion(transfers[3])
        }, cancellationToken);
    }

    private static Guid CreatedId(IdempotentResult result)
    {
        using var document = JsonDocument.Parse(result.Body);
        return document.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<string> RowVersionAsync(
        IServiceProvider services, Func<ApplicationDbContext, IQueryable<byte[]>> query, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return Convert.ToBase64String(await query(db).AsNoTracking().SingleAsync(cancellationToken));
    }

    private static async Task<string> NameAsync(IServiceProvider services, Guid person, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.AsNoTracking().Where(row => row.PublicId == person).Select(row => row.Name).SingleAsync(cancellationToken);
    }

    private static async Task<Guid> InstrumentAsync(IServiceProvider services, string symbol, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Instruments.AsNoTracking()
            .Where(row => row.Symbol == symbol
                && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(row => row.PublicId)
            .SingleAsync(cancellationToken);
    }
}
