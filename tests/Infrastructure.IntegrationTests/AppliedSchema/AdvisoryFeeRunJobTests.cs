using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.AdvisoryFees.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Accounts;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using MyWealthV2.Infrastructure.AdvisoryFees;
using MyWealthV2.Shared;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>
/// Advisory-fee-accrual R22: the daily recurring job <c>advisory-fee-run</c>. The schema test database is shared, so the
/// run of a Tenant that is not part of a test's world is recorded and not executed.
/// </summary>
public class AdvisoryFeeRunJobTests
{
    private static DateOnly LastFinalDay => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);

    [Test]
    public void Register_AddsADailyUtcJob_At1330_OnQueueAdvisoryFee()
    {
        using var host = HangfireHost();

        AdvisoryFeeRunRecurringJob.Register(host.Services.GetRequiredService<IRecurringJobManager>());

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").ShouldBe(["advisory-fee-run"]);
        var job = storage.GetAllEntriesFromHash("recurring-job:advisory-fee-run");
        job["Cron"].ShouldBe("30 13 * * *");
        job["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(job["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("advisory-fee");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("AdvisoryFeeRunJob");
        payload.RootElement.GetProperty("Method").GetString().ShouldBe("Run");
    }

    [Test]
    public void Run_HasNoAutomaticRetry()
    {
        var retry = typeof(AdvisoryFeeRunJob).GetMethod(nameof(AdvisoryFeeRunJob.Run))!
            .CustomAttributes
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute));

        retry.NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public async Task Run_RunsEveryTenantWithASchedule_ThroughTheLastFinalDay_ADisabledOneIncluded()
    {
        var world = await InsertWorldAsync();
        var calls = new List<int>();
        using var host = WorkerHost(world, calls);

        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AdvisoryFeeRunJob>().Run(CancellationToken.None);
        }

        calls.Where(world.All.Contains).ShouldBe([world.Scheduled, world.Disabled, world.PendingOnly]);
        await using var db = OpenDb();
        var runs = await db.AdvisoryFeeRuns.AsNoTracking().Where(row => world.All.Contains(row.TenantId)).ToListAsync();
        runs.Select(row => row.TenantId).OrderBy(id => id).ShouldBe([world.Scheduled, world.Disabled, world.PendingOnly]);
        runs.ShouldAllBe(row => row.Trigger == AdvisoryFeeRunTrigger.Scheduled && row.RanByUserId == null
                                && row.ThroughDate == LastFinalDay && row.CompletedAt != null
                                && row.CreatedBy == SystemActor.Name);
    }

    [Test]
    public async Task Run_WithOneTenantFailing_RunsTheNext_AndThenFails()
    {
        var world = await InsertWorldAsync();
        using var host = WorkerHost(world, [], failTenant: world.Scheduled);

        using (var scope = host.Services.CreateScope())
        {
            var exception = await Should.ThrowAsync<AdvisoryFeeRunFailedException>(() =>
                scope.ServiceProvider.GetRequiredService<AdvisoryFeeRunJob>().Run(CancellationToken.None));
            exception.Message.ShouldContain(world.ScheduledPublicId.ToString());
        }

        await using var db = OpenDb();
        (await db.AdvisoryFeeRuns.AsNoTracking().Where(row => world.All.Contains(row.TenantId)).Select(row => row.TenantId).OrderBy(id => id).ToListAsync())
            .ShouldBe([world.Disabled, world.PendingOnly]);
    }

    [Test]
    public async Task Run_WithAnAccountFailing_IsReportedAsFailed_AfterEveryTenantWasTried()
    {
        var world = await InsertWorldAsync();
        using var host = WorkerHost(world, [], accountFailureTenant: world.Scheduled);

        using (var scope = host.Services.CreateScope())
        {
            var exception = await Should.ThrowAsync<AdvisoryFeeRunFailedException>(() =>
                scope.ServiceProvider.GetRequiredService<AdvisoryFeeRunJob>().Run(CancellationToken.None));
            exception.Message.ShouldContain(world.ScheduledPublicId.ToString());
        }

        await using var db = OpenDb();
        (await db.AdvisoryFeeRuns.AsNoTracking().Where(row => world.All.Contains(row.TenantId)).Select(row => row.TenantId).OrderBy(id => id).ToListAsync())
            .ShouldBe([world.Disabled, world.PendingOnly]);
    }

    private sealed record World(int Scheduled, Guid ScheduledPublicId, int Disabled, int NoSchedule, int PendingOnly)
    {
        public int[] All => [Scheduled, Disabled, NoSchedule, PendingOnly];
    }

    /// <summary>Tenant A with an NZD schedule in effect, disabled tenant B with one, tenant C with a Custodial account and
    /// no schedule, and tenant D with only a pending schedule. A has the lowest Id.</summary>
    private static async Task<World> InsertWorldAsync()
    {
        await using var db = OpenDb();
        var (a, b) = await TwoTenantFixture.InsertAsync(db);
        var (c, d) = await TwoTenantFixture.InsertAsync(db);
        var (adviserC, adviserD) = await TwoTenantFixture.InsertAdvisersAsync(db, c, d);
        var (customerC, _) = await TwoTenantFixture.InsertCustomersAsync(db, c, d, adviserC, adviserD);
        var nzd = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == "NZD");
        var account = Account.Create(c.Id, customerC.Id, "Managed", AccountType.Brokerage, CustodyMode.Custodial, nzd,
            DepositReference.Generate(CryptoRandomSymbols.Instance));
        account.Created = DateTimeOffset.UtcNow;
        account.CreatedBy = "test";
        db.Accounts.Add(account);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var (tenant, from) in new[] { (a, new DateOnly(2026, 1, 1)), (b, new DateOnly(2026, 1, 1)), (d, today.AddDays(30)) })
        {
            var schedule = AdvisoryFeeSchedule.Create(tenant.Id, nzd, from, [new FeeBand(0m, 1m)], from.AddDays(-1));
            schedule.Created = DateTimeOffset.UtcNow;
            schedule.CreatedBy = "test";
            db.AdvisoryFeeSchedules.Add(schedule);
        }

        (await db.Tenants.SingleAsync(row => row.Id == b.Id)).Disable();
        await db.SaveChangesAsync();
        return new World(a.Id, a.PublicId, b.Id, c.Id, d.Id);
    }

    private static IHost HangfireHost()
    {
        var builder = TestHost.CreateBuilder();
        builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
        return builder.Build();
    }

    private static IHost WorkerHost(World world, List<int> calls, int? failTenant = null, int? accountFailureTenant = null)
    {
        var builder = TestHost.CreateBuilder();
        builder.Configuration[$"ConnectionStrings:{Services.Database}"] = SchemaDatabaseSetup.ConnectionString;
        builder.AddInfrastructureServices();
        builder.Services.AddScoped<IUser, SystemUser>();
        builder.Services.RemoveAll<IRunAdvisoryFees>();
        builder.Services.AddScoped<RunAdvisoryFees>();
        builder.Services.AddScoped<IRunAdvisoryFees>(services => new WorldOnly(
            world.All.ToHashSet(), calls, failTenant, accountFailureTenant, services.GetRequiredService<RunAdvisoryFees>()));
        return builder.Build();
    }

    private static ApplicationDbContext OpenDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(SchemaDatabaseSetup.ConnectionString).Options);

    /// <summary>Runs the Tenants of the world and records every call; throws for one Tenant, or answers an unsaved run
    /// with a failed account for another. The run of any other Tenant is answered unsaved and not executed.</summary>
    private sealed class WorldOnly(
        HashSet<int> world, List<int> calls, int? failTenant, int? accountFailureTenant, IRunAdvisoryFees inner) : IRunAdvisoryFees
    {
        public Task<AdvisoryFeeRun> RunAsync(
            int tenantId,
            DateOnly throughDate,
            AdvisoryFeeRunTrigger trigger,
            int? ranByUserId,
            CancellationToken cancellationToken)
        {
            lock (calls)
            {
                calls.Add(tenantId);
            }

            if (tenantId == failTenant)
            {
                throw new InvalidOperationException("Run failed.");
            }

            if (tenantId == accountFailureTenant || !world.Contains(tenantId))
            {
                var run = AdvisoryFeeRun.Start(tenantId, throughDate, trigger, ranByUserId, DateTimeOffset.UtcNow);
                var failed = tenantId == accountFailureTenant ? 1 : 0;
                run.Complete(failed, failed, 0, 0, DateTimeOffset.UtcNow);
                return Task.FromResult(run);
            }

            return inner.RunAsync(tenantId, throughDate, trigger, ranByUserId, cancellationToken);
        }
    }
}
