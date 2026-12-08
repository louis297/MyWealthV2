using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Accounts;
using MyWealthV2.Infrastructure.BankFeed;
using MyWealthV2.Infrastructure.Identity;
using MyWealthV2.Infrastructure.Reports;
using MyWealthV2.Shared;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Report-batches R10, R12: the job of a batch on a worker host, in the batch's Tenant, one at a time.</summary>
public class ReportBatchJobTests
{
    [Test]
    public void Run_HasNoAutomaticRetry()
    {
        var retry = typeof(ReportBatchJob).GetMethod(nameof(ReportBatchJob.Run))!
            .GetCustomAttributesData()
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute));

        retry.NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    // The Customer of tenant a has the statement turned on and a Custodial account opened before the period; so has the
    // Customer of tenant b, whose report the batch of tenant a never makes.
    [Test]
    public async Task Run_StartsTheBatchInItsTenant_AndASecondJobWhileOneHoldsTheLock_DoesNothing()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("ReportBatchJob");
        await db.ApplyAllAsync();
        var references = Enumerable.Range(0, 2).Select(_ => DepositReference.Generate(CryptoRandomSymbols.Instance).Value).ToList();
        var batchId = (Guid)(await db.ReadAsync($$"""
            {{ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])}}
            {{ScratchSchemaDatabase.TenantRows("b", Guid.NewGuid().ToString("N")[..12])}}
            DECLARE @report int = (SELECT [Id] FROM [Reports] WHERE [Code] = N'customer-statement');
            UPDATE [Accounts] SET [CustodyMode] = 1, [DepositReference] = '{{references[0]}}', [Created] = '2026-01-10' WHERE [Id] = @a_brokerage;
            UPDATE [Accounts] SET [CustodyMode] = 1, [DepositReference] = '{{references[1]}}', [Created] = '2026-01-10' WHERE [Id] = @b_brokerage;
            INSERT INTO [CustomerAutomaticReports] ([TenantId], [CustomerId], [ReportId], [Enabled], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_customer, @report, 1, SYSDATETIMEOFFSET(), N'test'), (@b_tenant, @b_customer, @report, 1, SYSDATETIMEOFFSET(), N'test');
            UPDATE [Users] SET [LastModified] = SYSDATETIMEOFFSET() WHERE [LastModified] IS NULL;
            DECLARE @batch uniqueidentifier = NEWID();
            INSERT INTO [ReportBatches]
                ([PublicId], [TenantId], [ReportId], [TriggerKind], [ParametersJson], [TriggeredByUserId], [Created], [CreatedBy], [LastModified])
            VALUES (@batch, @a_tenant, @report, N'Manual', N'{"from":"2026-10-01","to":"2026-12-31"}', @a_adviser, SYSDATETIMEOFFSET(), N'test',
                    SYSDATETIMEOFFSET());
            SELECT @batch;
            """)).Single()[0];
        using var host = WorkerHost(db.ConnectionString);
        var runLock = host.Services.GetRequiredService<SqlRunLock>();

        await using (var held = await runLock.TryAcquireAsync(ReportBatchJob.LockName(batchId), CancellationToken.None))
        {
            held.ShouldNotBeNull();
            using var scope = host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ReportBatchJob>().Run(batchId, CancellationToken.None);

            (await db.ReadAsync($"SELECT [StartedAt] FROM [ReportBatches] WHERE [PublicId] = '{batchId}'")).Single()[0].ShouldBe(DBNull.Value);
        }

        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReportBatchJob>().Run(batchId, CancellationToken.None);
        }

        (await db.ReadAsync($"SELECT [StartedAt] FROM [ReportBatches] WHERE [PublicId] = '{batchId}'")).Single()[0].ShouldNotBe(DBNull.Value);
        var executions = await db.ReadAsync("""
            SELECT e.[TenantId], u.[Email], e.[Status] FROM [ReportBatchItems] i
            JOIN [ReportExecutions] e ON e.[Id] = i.[ExecutionId] JOIN [Users] u ON u.[Id] = i.[CustomerId]
            """);
        executions.Count.ShouldBe(1);
        ((string)executions.Single()[1]).ShouldStartWith("customer@");
        ((string)executions.Single()[2]).ShouldBe("Failed");
        (await db.ReadAsync("SELECT COUNT(*) FROM [ReportExecutions]")).Single()[0].ShouldBe(1);
    }

    private static IHost WorkerHost(string connectionString)
    {
        var builder = TestHost.CreateBuilder();
        builder.Configuration[$"ConnectionStrings:{Services.Database}"] = connectionString;
        builder.AddInfrastructureServices();
        builder.Services.AddScoped<IUser, SystemUser>();

        // The job queues nothing here. Resolving the Hangfire scheduler would set Hangfire's global storage to this
        // database for the tests that run after it.
        builder.Services.RemoveAll<IReportScheduler>();
        builder.Services.AddSingleton<IReportScheduler, NoScheduler>();
        return builder.Build();
    }

    private sealed class NoScheduler : IReportScheduler
    {
        public void Enqueue(Guid executionId)
        {
        }

        public void EnqueueBatch(Guid batchId)
        {
        }

        public void AddOrUpdateRecurring(Guid scheduleId, string cron)
        {
        }

        public void RemoveRecurring(Guid scheduleId)
        {
        }
    }
}
