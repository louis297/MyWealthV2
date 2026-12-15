using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.BankFeed;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using MyWealthV2.Infrastructure.Screening;
using MyWealthV2.Shared;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-screening R17 to R19: the recurring job <c>screening-sync:{connection}</c>. The runs write
/// screenings and hits, so they use a database of their own.</summary>
public class ScreeningSyncJobTests
{
    private static ScratchSchemaDatabase _database = null!;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        _database = await ScratchSchemaDatabase.CreateAsync("ScreeningJob");
        await _database.ApplyAllAsync();
    }

    [OneTimeTearDown]
    public async Task DropDatabase() => await _database.DisposeAsync();

    [TestCase(1, "*/1 * * * *")]
    [TestCase(5, "*/5 * * * *")]
    [TestCase(60, "0 * * * *")]
    public void Cron_StartsOnTheSameMinutesOfEachHour(int pollMinutes, string cron) =>
        ScreeningSyncRecurringJob.Cron(pollMinutes).ShouldBe(cron);

    [Test]
    public void Register_AddsOneUtcJobPerConnection_OnQueueScreening_AtItsPollMinutes()
    {
        using var host = HangfireHost();
        var connections = new ConfiguredScreeningConnections([Settings("simulator", 1), Settings("other-provider", 5)]);

        ScreeningSyncRecurringJob.Register(
            host.Services.GetRequiredService<IRecurringJobManager>(), host.Services.GetRequiredService<JobStorage>(), connections);

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").OrderBy(id => id)
            .ShouldBe(["screening-sync:other-provider", "screening-sync:simulator"]);
        var simulator = storage.GetAllEntriesFromHash("recurring-job:screening-sync:simulator");
        simulator["Cron"].ShouldBe("*/1 * * * *");
        simulator["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(simulator["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("screening");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("ScreeningSyncJob");
        payload.RootElement.GetProperty("Method").GetString().ShouldBe("Run");
        using var arguments = JsonDocument.Parse(payload.RootElement.GetProperty("Arguments").GetString()!);
        JsonSerializer.Deserialize<string>(arguments.RootElement[0].GetString()!).ShouldBe("simulator");
        storage.GetAllEntriesFromHash("recurring-job:screening-sync:other-provider")["Cron"].ShouldBe("*/5 * * * *");
    }

    [Test]
    public void Register_RemovesTheJobOfAConnectionNoLongerConfigured_AndLeavesOtherJobsAlone()
    {
        using var host = HangfireHost();
        var recurring = host.Services.GetRequiredService<IRecurringJobManager>();
        var storage = host.Services.GetRequiredService<JobStorage>();
        BankStatementRecurringJob.Register(recurring, storage, new ConfiguredBankConnections([
            new BankConnectionSettings("simulator", "Simulator", new Uri("http://simulator:8082"), "key", 10, 1)
        ]));
        ScreeningSyncRecurringJob.Register(recurring, storage, new ConfiguredScreeningConnections([Settings("simulator", 1), Settings("old", 1)]));

        ScreeningSyncRecurringJob.Register(recurring, storage, new ConfiguredScreeningConnections([Settings("simulator", 1)]));

        using var connection = storage.GetConnection();
        connection.GetAllItemsFromSet("recurring-jobs").OrderBy(id => id)
            .ShouldBe(["bank-statement-sync:simulator", "screening-sync:simulator"]);
    }

    [Test]
    public void TheRepeat_IsRegisteredOnce_DailyAt1500Utc_OnQueueScreening_WithNoAutomaticRetry()
    {
        using var host = HangfireHost();
        var recurring = host.Services.GetRequiredService<IRecurringJobManager>();

        ScreeningRepeatRecurringJob.Register(recurring);
        ScreeningRepeatRecurringJob.Register(recurring);

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").ShouldBe(["screening-repeat"]);
        var repeat = storage.GetAllEntriesFromHash("recurring-job:screening-repeat");
        repeat["Cron"].ShouldBe("0 15 * * *");
        repeat["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(repeat["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("screening");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("ScreeningRepeatJob");
        typeof(ScreeningRepeatJob).GetMethod(nameof(ScreeningRepeatJob.Run))!
            .GetCustomAttributesData()
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute))
            .NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public void Run_HasNoAutomaticRetry()
    {
        var retry = typeof(ScreeningSyncJob).GetMethod(nameof(ScreeningSyncJob.Run))!
            .GetCustomAttributesData()
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute));

        retry.NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public async Task Run_SendsAScreeningThatWaits_AndStoresItsAnswerAndHits_AsTheWorker()
    {
        var connection = "job-" + Guid.NewGuid().ToString("N")[..12];
        var screening = await InsertPendingAsync(connection);
        var provider = new ScriptedProvider(ScreeningCheckResult.Answered(new ScreeningAnswer("w-SC1",
            [new ScreeningAnswerHit("w-SE1", "Sanctions", "Sam Rivers", null, null, "Sample consolidated list", null, 70)], false)));
        using var host = WorkerHost(provider, connection);

        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ScreeningSyncJob>().Run(connection, CancellationToken.None);
        }

        provider.Checks.ShouldHaveSingleItem().CheckId.ShouldBe(screening);
        await using var db = OpenDb();
        var stored = await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == screening);
        (stored.Status, stored.Reference, stored.Attempts, stored.LastModifiedBy)
            .ShouldBe((ScreeningStatus.Answered, "w-SC1", 1, SystemUser.Name));
        var hit = await db.ScreeningHits.IgnoreQueryFilters().AsNoTracking().Include(row => row.Results)
            .SingleAsync(row => row.LatestScreeningId == stored.Id);
        (hit.Kind, hit.OutsideId, hit.Connection, hit.Status, hit.CreatedBy)
            .ShouldBe((ScreeningHitKind.Sanctions, "w-SE1", connection, ScreeningHitStatus.Open, SystemUser.Name));
        hit.Results.ShouldHaveSingleItem().Score.ShouldBe(70);
        (await db.ScreeningConnectionStates.AsNoTracking().SingleAsync(row => row.Connection == connection))
            .LastSucceededAt.ShouldNotBeNull();
    }

    [Test]
    public async Task Run_WithAFailedSend_LeavesTheScreeningWaiting_AndFails()
    {
        var connection = "job-" + Guid.NewGuid().ToString("N")[..12];
        var screening = await InsertPendingAsync(connection);
        using var host = WorkerHost(new ScriptedProvider(ScreeningCheckResult.Failed(ScreeningFailure.Unavailable)), connection);

        ScreeningSyncFailedException failure;
        using (var scope = host.Services.CreateScope())
        {
            failure = await Should.ThrowAsync<ScreeningSyncFailedException>(() =>
                scope.ServiceProvider.GetRequiredService<ScreeningSyncJob>().Run(connection, CancellationToken.None));
        }

        failure.Message.ShouldContain(connection);
        await using var db = OpenDb();
        var stored = await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == screening);
        (stored.Status, stored.LastFailure, stored.Attempts).ShouldBe((ScreeningStatus.Pending, (ScreeningFailure?)ScreeningFailure.Unavailable, 1));
    }

    [Test]
    public async Task Run_WhileAnotherRunOfTheConnectionHoldsTheLock_EndsAtOnce_AndDoesNothing()
    {
        var connection = "job-" + Guid.NewGuid().ToString("N")[..12];
        var screening = await InsertPendingAsync(connection);
        var provider = new ScriptedProvider(ScreeningCheckResult.Answered(new ScreeningAnswer("w-SC1", [], false)));
        using var host = WorkerHost(provider, connection);
        var runLock = host.Services.GetRequiredService<SqlRunLock>();
        await using (var held = await runLock.TryAcquireAsync(ScreeningSyncJob.JobId(connection), CancellationToken.None))
        {
            held.ShouldNotBeNull();

            using var scope = host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ScreeningSyncJob>().Run(connection, CancellationToken.None);

            provider.Checks.ShouldBeEmpty();
        }

        await using var db = OpenDb();
        (await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == screening))
            .Status.ShouldBe(ScreeningStatus.Pending);
    }

    private static ScreeningConnectionSettings Settings(string name, int pollMinutes) =>
        new(name, "Simulator", "NZ", new Uri("http://simulator:8082"), "key", 10, pollMinutes);

    private static IHost HangfireHost()
    {
        var builder = TestHost.CreateBuilder();
        builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
        return builder.Build();
    }

    private static IHost WorkerHost(ScriptedProvider provider, string connection)
    {
        var builder = TestHost.CreateBuilder();
        builder.Configuration[$"ConnectionStrings:{Services.Database}"] = _database.ConnectionString;
        builder.AddInfrastructureServices();
        builder.AddScreeningConnections(ScreeningConnectionHost.Worker);
        builder.Services.AddScoped<IUser, SystemUser>();
        builder.Services.RemoveAll<ConfiguredScreeningConnections>();
        builder.Services.AddSingleton(new ConfiguredScreeningConnections([Settings(connection, 1)]));
        builder.Services.RemoveAll<IScreeningChecks>();
        builder.Services.AddSingleton<IScreeningChecks>(provider);
        return builder.Build();
    }

    /// <summary>A tenant with a record of its Customer and a screening of the Customer party that waits on
    /// <paramref name="connection"/>, so a run meets no screening of another test.</summary>
    private static async Task<Guid> InsertPendingAsync(string connection)
    {
        var publicId = Guid.NewGuid();
        await _database.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + $"""
            INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_customer, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @record int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_tenant, @record, 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @submission int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @record, 0, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @party int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId]) VALUES (@submission, @party, @a_tenant);
            INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FirstName], [FamilyName], [DateOfBirth])
            VALUES (@submission, @party, @a_tenant, N'Sam', N'Rivers', '1990-08-12');
            INSERT INTO [DueDiligenceScreenings]
                ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [FirstName], [FamilyName], [DateOfBirth],
                 [SubmissionId], [Trigger], [Connection], [RequestedAt], [Created], [CreatedBy], [LastModified])
            VALUES ('{publicId}', @a_tenant, @record, @party, 0, 0, N'Sam', N'Rivers', '1990-08-12',
                    @submission, 0, N'{connection}', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
            """);
        return publicId;
    }

    private static ApplicationDbContext OpenDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_database.ConnectionString).Options);

    /// <summary>A provider that gives every check the same result, and notes what it was sent.</summary>
    private sealed class ScriptedProvider(ScreeningCheckResult result) : IScreeningChecks
    {
        public List<ScreeningCheck> Checks { get; } = [];

        public Task<ScreeningCheckResult> ScreenAsync(string connection, ScreeningCheck check, CancellationToken cancellationToken)
        {
            Checks.Add(check);
            return Task.FromResult(result);
        }
    }
}
