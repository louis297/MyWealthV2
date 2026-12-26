using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AccountClosures.Commands;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.BankReconciliations;
using MyWealthV2.Application.CorporateActions;
using MyWealthV2.Application.CustodianReconciliations;
using MyWealthV2.Application.MigrationBatches.Commands;
using MyWealthV2.Application.Reports.Commands.CreateReportSchedule;
using MyWealthV2.Application.Reports.Commands.RequestReport;
using MyWealthV2.Application.Reports.Commands.SetCustomerAutomaticReport;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R24, R25, §9: the firm's own work, by the demo TenantAdmin unless a flow names an Adviser:
/// migration batches, corporate actions entered by hand, reports, an account closure and a reconciliation of each
/// client money and safekeeping account. The migration and the closure each get a new, empty Custodial account,
/// since a batch fills empty accounts only and the other Custodial accounts hold open requests.
/// </summary>
public static class RichSeedFirmWork
{
    public static async Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        IReadOnlyList<RichSeedCustodial.OpenedAccount> custodial,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var keys = new IdempotencyKeys(settings);
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var active = people.Customers.Where(customer => !customer.Disabled).ToList();

        // Migration batches: a draft, a submitted batch of one empty account, and a cancelled one. The submitted batch
        // moves holdings only: its cash would need bank receipts that match it before it could be submitted.
        var migrated = active[3 % active.Count];
        var migratedAccount = await actor.SendAsync(directory[migrated.AdviserEmail], new CreateAccountCommand
        {
            CustomerId = directory[migrated.Email],
            Name = "Moved from Jarden",
            Type = nameof(AccountType.Brokerage),
            CustodyMode = nameof(CustodyMode.Custodial),
            Currency = "USD"
        }, cancellationToken);
        var vti = await InstrumentAsync(services, "VTI", cancellationToken);
        await actor.SendAsync(tenantAdmin, new CreateMigrationBatchCommand
        {
            Name = "Craigs Investment Partners, wave 2",
            PreviousProvider = "Craigs Investment Partners",
            AsOfDate = window.To,
            ControlTotals = new MigrationControlTotalsBody { AccountCount = 0, Cash = [], Quantity = [], Cost = [] },
            Entries = []
        }, cancellationToken);
        var submitted = await actor.SendAsync(tenantAdmin, new CreateMigrationBatchCommand
        {
            Name = "Jarden, wave 1",
            PreviousProvider = "Jarden",
            AsOfDate = window.To,
            ControlTotals = new MigrationControlTotalsBody
            {
                AccountCount = 1,
                Cash = [],
                Quantity = [new MigrationQuantityBody { InstrumentId = vti, Quantity = 40m }],
                Cost = [new MigrationMoneyBody { Currency = "USD", Amount = 9_000m }]
            },
            Entries =
            [
                new MigrationEntryBody
                {
                    AccountId = migratedAccount,
                    ExternalReference = "JDN-1001",
                    Holdings = [new MigrationHoldingBody { InstrumentId = vti, Quantity = 40m, Cost = 9_000m }]
                }
            ]
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new SubmitMigrationBatchCommand
        {
            Id = submitted.Id,
            RowVersion = await RowVersionAsync(services, db => db.MigrationBatches.Where(row => row.PublicId == submitted.Id).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);
        var cancelled = await actor.SendAsync(tenantAdmin, new CreateMigrationBatchCommand
        {
            Name = "Hatch, entered twice",
            PreviousProvider = "Hatch",
            AsOfDate = window.To,
            ControlTotals = new MigrationControlTotalsBody { AccountCount = 0, Cash = [], Quantity = [], Cost = [] },
            Entries = []
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new CancelMigrationBatchCommand
        {
            Id = cancelled.Id,
            Note = "Entered twice.",
            RowVersion = await RowVersionAsync(services, db => db.MigrationBatches.Where(row => row.PublicId == cancelled.Id).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);

        // Corporate actions entered by hand: one announced, one cancelled.
        await actor.SendAsync(tenantAdmin, new CreateCorporateActionCommand
        {
            InstrumentId = await InstrumentAsync(services, "MSFT", cancellationToken),
            Kind = nameof(CorporateActionKind.Split),
            RatioNew = 2,
            RatioHeld = 1,
            ExDate = window.RunDay.AddDays(21),
            RecordDate = window.RunDay.AddDays(22),
            Memo = "Two-for-one split announced by the company"
        }, cancellationToken);
        var withdrawn = await actor.SendAsync(tenantAdmin, new CreateCorporateActionCommand
        {
            InstrumentId = await InstrumentAsync(services, "MEL", cancellationToken),
            Kind = nameof(CorporateActionKind.Bonus),
            RatioNew = 1,
            RatioHeld = 10,
            ExDate = window.RunDay.AddDays(30),
            RecordDate = window.RunDay.AddDays(31),
            Memo = "Bonus issue"
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new CancelCorporateActionCommand
        {
            Id = withdrawn,
            Note = "The company withdrew the bonus issue.",
            RowVersion = await RowVersionAsync(services, db => db.CorporateActions.Where(row => row.PublicId == withdrawn).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);

        // Reports: three requested, one scheduled.
        var transactionsReport = await ReportAsync(services, DemoCatalog.CustomerTransactionsReportCode, cancellationToken);
        var balancesReport = await ReportAsync(services, DemoCatalog.AdviserBalancesReportCode, cancellationToken);
        foreach (var customer in active.Take(2))
        {
            await actor.SendAsync(tenantAdmin, new RequestReportCommand
            {
                ReportId = transactionsReport,
                Parameters = JsonSerializer.SerializeToElement(new
                {
                    customerId = directory[customer.Email],
                    from = Date(window.From),
                    to = Date(window.To)
                })
            }, cancellationToken);
        }

        var adviser = directory[DevelopmentIdentitySeeder.AdviserEmail];
        await actor.SendAsync(tenantAdmin, new RequestReportCommand
        {
            ReportId = balancesReport,
            Parameters = JsonSerializer.SerializeToElement(new { adviserId = adviser })
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new CreateReportScheduleCommand
        {
            ReportId = balancesReport,
            Parameters = JsonSerializer.SerializeToElement(new { adviserId = adviser }),
            Cron = "0 18 * * 5",
            IsActive = true
        }, cancellationToken);

        // R31 (report-batches R36): the statement turned on for the Customer of the first Custodial account, and one
        // schedule of it for every Customer, so that a new demo database makes one statement after each quarter.
        var statementReport = await ReportAsync(services, DemoCatalog.CustomerStatementReportCode, cancellationToken);
        await actor.SendAsync(tenantAdmin, new SetCustomerAutomaticReportCommand
        {
            CustomerId = directory[custodial[0].CustomerEmail],
            ReportId = statementReport,
            Enabled = JsonSerializer.SerializeToElement(true)
        }, cancellationToken);
        // Trade-confirmation R35: the Trade Confirmation turned on for the same Customer, whose account holds the orders
        // the seed places by hand, so the worker confirms each of their fills and nobody else's.
        var confirmationReport = await ReportAsync(services, DemoCatalog.CustomerTradeConfirmationReportCode, cancellationToken);
        await actor.SendAsync(tenantAdmin, new SetCustomerAutomaticReportCommand
        {
            CustomerId = directory[custodial[0].CustomerEmail],
            ReportId = confirmationReport,
            Enabled = JsonSerializer.SerializeToElement(true)
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new CreateReportScheduleCommand
        {
            ReportId = statementReport,
            EveryCustomer = true,
            Parameters = JsonSerializer.SerializeToElement(new { period = "LastQuarter" }),
            Cron = "0 9 3 1,4,7,10 *",
            IsActive = true
        }, cancellationToken);

        // An account closure of a new, empty Custodial account.
        var closing = active[4 % active.Count];
        var closingAccount = await actor.SendAsync(directory[closing.AdviserEmail], new CreateAccountCommand
        {
            CustomerId = directory[closing.Email],
            Name = "Kids savings",
            Type = nameof(AccountType.Brokerage),
            CustodyMode = nameof(CustodyMode.Custodial),
            Currency = "NZD"
        }, cancellationToken);
        await actor.SendAsync(directory[closing.AdviserEmail], new RequestAccountClosureCommand
        {
            PathAccountId = closingAccount,
            Memo = "The customer moved these savings to another provider.",
            IdempotencyKey = keys.For("account-closure", 0)
        }, cancellationToken);

        // A reconciliation of each client money and safekeeping account, and of those of the managed fund, which a caller names
        // by fields of their own (managed-funds R33).
        var (bank, custodian) = await ReconciledAccountsAsync(services, cancellationToken);
        foreach (var account in bank)
        {
            await actor.SendAsync(
                tenantAdmin,
                account.OfFund
                    ? new RunBankReconciliationCommand { FundBankAccountId = account.Id }
                    : new RunBankReconciliationCommand { ClientMoneyAccountId = account.Id },
                cancellationToken);
        }

        foreach (var account in custodian)
        {
            await actor.SendAsync(
                tenantAdmin,
                account.OfFund
                    ? new RunCustodianReconciliationCommand { FundSafekeepingAccountId = account.Id }
                    : new RunCustodianReconciliationCommand { SafekeepingAccountId = account.Id },
                cancellationToken);
        }
    }

    private static string Date(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed record ReconciledAccount(Guid Id, bool OfFund);

    private static async Task<(List<ReconciledAccount> Bank, List<ReconciledAccount> Custodian)> ReconciledAccountsAsync(
        IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = db.Tenants.Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode).Select(tenant => tenant.Id);
        return (
            await db.ClientMoneyAccounts.AsNoTracking().Where(row => row.IsActive && demo.Contains(row.TenantId))
                .Select(row => new ReconciledAccount(row.PublicId, row.ManagedFundId != null)).ToListAsync(cancellationToken),
            await db.SafekeepingAccounts.AsNoTracking().Where(row => row.IsActive && demo.Contains(row.TenantId))
                .Select(row => new ReconciledAccount(row.PublicId, row.ManagedFundId != null)).ToListAsync(cancellationToken));
    }

    private static async Task<Guid> ReportAsync(IServiceProvider services, string code, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Reports.AsNoTracking().Where(row => row.Code == code).Select(row => row.PublicId).SingleAsync(cancellationToken);
    }

    private static async Task<string> RowVersionAsync(
        IServiceProvider services, Func<ApplicationDbContext, IQueryable<byte[]>> query, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return Convert.ToBase64String(await query(db).AsNoTracking().SingleAsync(cancellationToken));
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
