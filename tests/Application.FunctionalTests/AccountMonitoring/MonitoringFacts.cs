using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>The facts the monitoring rules read, written the way the platform writes them.</summary>
internal static class MonitoringFacts
{
    /// <summary>A receipt with the deposit reference of a Custodial account, pulled and posted through the fake bank
    /// feed as a deposit; returns the deposit's PublicId.</summary>
    public static async Task<Guid> DepositAsync(
        Guid accountId,
        decimal amount,
        string? payerName = "FIXTURE J",
        string? payerAccount = "12-3456-7890042-00",
        DateOnly? valueDate = null)
    {
        int tenantId;
        string currency;
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
            tenantId = account.TenantId;
            currency = account.Currency.Trim();
        }

        var clientMoney = await BankFeedHttp.ClientMoneyAccountAsync(tenantId, currency);
        var reference = await BankFeedHttp.DepositReferenceAsync(accountId);
        var line = BankFeedHttp.Feed.AddReceipt(
            clientMoney.AccountNumber, amount, currency, reference, payerName, payerAccount, valueDate: valueDate);
        await BankFeedHttp.RunAsync();
        var stored = await BankFeedHttp.LineAsync(line.Id!);
        stored.Status.ShouldBe(BankStatementLineStatus.Matched, $"{stored.UnmatchedReason}");
        return (await BankFeedHttp.TransactionsOfLineAsync(stored.PublicId)).Single().PublicId;
    }

    /// <summary>The masked payer account the platform kept for a deposit.</summary>
    public static async Task<string?> PayerAccountOfAsync(Guid depositId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.PublicId == depositId)
            .Select(row => row.BankReceiptDetail!.PayerAccount)
            .SingleAsync();
    }

    /// <summary>An electronic verification in force of the Customer party of the record of a Customer, with a link by
    /// first payment that is still open (due-diligence-identity-checks R28).</summary>
    public static async Task AddOpenFirstPaymentLinkAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerPublicId);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [DueDiligenceVerifications]
                ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
                 [FirstName], [FamilyName], [VerifiedOn], [Source], [VerifiedByUserId], [VerifiedByName], [RecordedAt],
                 [LinkMechanism], [Created], [CreatedBy])
            SELECT TOP 1 NEWID(), r.[TenantId], p.[Id], s.[Id], 2, 1, 0, N'Jordan', N'Fixture', '2026-12-16',
                   N'Sample register', {customer.AdviserId ?? customer.Id}, N'Adviser', SYSDATETIMEOFFSET(),
                   {(int)LinkMechanism.FirstPayment}, SYSDATETIMEOFFSET(), N'test'
            FROM [DueDiligenceRecords] r
            JOIN [DueDiligenceParties] p ON p.[RecordId] = r.[Id] AND p.[Role] = 0
            JOIN [DueDiligenceSubmissions] s ON s.[RecordId] = r.[Id]
            WHERE r.[CustomerId] = {customer.Id}
            ORDER BY s.[Number] DESC
            """);
    }

    /// <summary>The payer's bank recalls the receipt of a deposit: a debit line that names it, pulled and processed, which
    /// reverses the deposit (deposit-matching, bank-returns).</summary>
    public static async Task RecallAsync(Guid depositId)
    {
        string outsideId;
        int tenantId;
        string currency;
        decimal amount;
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var deposit = await db.Transactions.IgnoreQueryFilters().AsNoTracking().Include(row => row.CashLegs)
                .SingleAsync(row => row.PublicId == depositId);
            var line = await db.BankStatementLines.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.MatchedTransactionId == deposit.Id);
            (outsideId, tenantId, currency, amount) = (line.OutsideId, deposit.TenantId, line.Currency.Trim(), line.Amount);
        }

        var clientMoney = await BankFeedHttp.ClientMoneyAccountAsync(tenantId, currency);
        BankFeedHttp.Feed.Add(clientMoney.AccountNumber, new MyWealthV2.Application.BankFeed.BankFeedLine(
            "recall-" + Guid.NewGuid().ToString("N"), DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit,
            amount, currency, "J SMITH", "12-3456-7890042-00", null, ReturnOf: outsideId, ReturnReason: "Payer's bank recalled the payment"));
        await BankFeedHttp.RunAsync();
        using var check = FunctionalTestSetup.ScopeFactory.CreateScope();
        var reversed = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters()
            .AnyAsync(row => row.PublicId == depositId && row.ReversedByTransactionId != null);
        reversed.ShouldBeTrue();
    }
}
