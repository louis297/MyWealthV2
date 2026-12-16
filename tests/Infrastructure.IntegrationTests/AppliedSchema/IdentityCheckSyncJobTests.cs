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
using MyWealthV2.Infrastructure.IdentityChecks;
using MyWealthV2.Shared;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-identity-checks R17 to R19: the recurring job <c>identity-check-sync:{connection}</c>. The
/// runs write checks, so they use a database of their own.</summary>
public class IdentityCheckSyncJobTests
{
    private static ScratchSchemaDatabase _database = null!;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        _database = await ScratchSchemaDatabase.CreateAsync("IdentityCheckJob");
        await _database.ApplyAllAsync();
    }

    [OneTimeTearDown]
    public async Task DropDatabase() => await _database.DisposeAsync();

    [TestCase(1, "*/1 * * * *")]
    [TestCase(5, "*/5 * * * *")]
    [TestCase(60, "0 * * * *")]
    public void Cron_StartsOnTheSameMinutesOfEachHour(int pollMinutes, string cron) =>
        IdentityCheckSyncRecurringJob.Cron(pollMinutes).ShouldBe(cron);

    [Test]
    public void Register_AddsOneUtcJobPerConnection_OnQueueIdentityChecks_AtItsPollMinutes()
    {
        using var host = HangfireHost();
        var connections = new ConfiguredIdentityCheckConnections([Settings("simulator", 1), Settings("other-provider", 5)]);

        IdentityCheckSyncRecurringJob.Register(
            host.Services.GetRequiredService<IRecurringJobManager>(), host.Services.GetRequiredService<JobStorage>(), connections);

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").OrderBy(id => id)
            .ShouldBe(["identity-check-sync:other-provider", "identity-check-sync:simulator"]);
        var simulator = storage.GetAllEntriesFromHash("recurring-job:identity-check-sync:simulator");
        simulator["Cron"].ShouldBe("*/1 * * * *");
        simulator["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(simulator["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("identity-checks");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("IdentityCheckSyncJob");
        payload.RootElement.GetProperty("Method").GetString().ShouldBe("Run");
        using var arguments = JsonDocument.Parse(payload.RootElement.GetProperty("Arguments").GetString()!);
        JsonSerializer.Deserialize<string>(arguments.RootElement[0].GetString()!).ShouldBe("simulator");
        storage.GetAllEntriesFromHash("recurring-job:identity-check-sync:other-provider")["Cron"].ShouldBe("*/5 * * * *");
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
        IdentityCheckSyncRecurringJob.Register(recurring, storage, new ConfiguredIdentityCheckConnections([Settings("simulator", 1), Settings("old", 1)]));

        IdentityCheckSyncRecurringJob.Register(recurring, storage, new ConfiguredIdentityCheckConnections([Settings("simulator", 1)]));

        using var connection = storage.GetConnection();
        connection.GetAllItemsFromSet("recurring-jobs").OrderBy(id => id)
            .ShouldBe(["bank-statement-sync:simulator", "identity-check-sync:simulator"]);
    }

    [Test]
    public void Run_HasNoAutomaticRetry()
    {
        var retry = typeof(IdentityCheckSyncJob).GetMethod(nameof(IdentityCheckSyncJob.Run))!
            .GetCustomAttributesData()
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute));

        retry.NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public async Task Run_SendsACheckThatWaits_AndStoresItsAnswer_AsTheWorker()
    {
        var connection = "job-" + Guid.NewGuid().ToString("N")[..12];
        var check = await InsertPendingAsync(connection);
        var provider = new ScriptedProvider(IdentityCheckCallResult.Answered(new IdentityCheckAnswer("w-IC1",
            [new IdentityCheckAnswerResult("Sample passport register", "Matched", "Matched", "Matched", null)])));
        using var host = WorkerHost(provider, connection);

        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IdentityCheckSyncJob>().Run(connection, CancellationToken.None);
        }

        var sent = provider.Checks.ShouldHaveSingleItem();
        sent.CheckId.ShouldBe(check);
        sent.Document.ShouldBe(new IdentityCheckQuestionDocument("Passport", "NZ", "LN112233", new DateOnly(2031, 6, 30)));
        await using var db = OpenDb();
        var stored = await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().AsNoTracking().Include(row => row.Results)
            .SingleAsync(row => row.PublicId == check);
        (stored.Status, stored.Reference, stored.Attempts, stored.LastModifiedBy)
            .ShouldBe((IdentityCheckStatus.Answered, "w-IC1", 1, SystemUser.Name));
        stored.Results.ShouldHaveSingleItem().Source.ShouldBe("Sample passport register");
        (await db.IdentityCheckConnectionStates.AsNoTracking().SingleAsync(row => row.Connection == connection))
            .LastSucceededAt.ShouldNotBeNull();
    }

    [Test]
    public async Task Run_WithAFailedSend_LeavesTheCheckWaiting_AndFails()
    {
        var connection = "job-" + Guid.NewGuid().ToString("N")[..12];
        var check = await InsertPendingAsync(connection);
        using var host = WorkerHost(new ScriptedProvider(IdentityCheckCallResult.Failed(IdentityCheckFailure.Unavailable)), connection);

        IdentityCheckSyncFailedException failure;
        using (var scope = host.Services.CreateScope())
        {
            failure = await Should.ThrowAsync<IdentityCheckSyncFailedException>(() =>
                scope.ServiceProvider.GetRequiredService<IdentityCheckSyncJob>().Run(connection, CancellationToken.None));
        }

        failure.Message.ShouldContain(connection);
        await using var db = OpenDb();
        var stored = await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == check);
        (stored.Status, stored.LastFailure, stored.Attempts)
            .ShouldBe((IdentityCheckStatus.Pending, (IdentityCheckFailure?)IdentityCheckFailure.Unavailable, 1));
    }

    [Test]
    public async Task Run_WhileAnotherRunOfTheConnectionHoldsTheLock_EndsAtOnce_AndDoesNothing()
    {
        var connection = "job-" + Guid.NewGuid().ToString("N")[..12];
        var check = await InsertPendingAsync(connection);
        var provider = new ScriptedProvider(IdentityCheckCallResult.Answered(new IdentityCheckAnswer("w-IC1", [])));
        using var host = WorkerHost(provider, connection);
        var runLock = host.Services.GetRequiredService<SqlRunLock>();
        await using (var held = await runLock.TryAcquireAsync(IdentityCheckSyncJob.JobId(connection), CancellationToken.None))
        {
            held.ShouldNotBeNull();

            using var scope = host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IdentityCheckSyncJob>().Run(connection, CancellationToken.None);

            provider.Checks.ShouldBeEmpty();
        }

        await using var db = OpenDb();
        (await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == check))
            .Status.ShouldBe(IdentityCheckStatus.Pending);
    }

    private static IdentityCheckConnectionSettings Settings(string name, int pollMinutes) =>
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
        builder.AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker);
        builder.Services.AddScoped<IUser, SystemUser>();
        builder.Services.RemoveAll<ConfiguredIdentityCheckConnections>();
        builder.Services.AddSingleton(new ConfiguredIdentityCheckConnections([Settings(connection, 1)]));
        builder.Services.RemoveAll<IIdentityChecks>();
        builder.Services.AddSingleton<IIdentityChecks>(provider);
        return builder.Build();
    }

    /// <summary>A tenant with a record of its Customer, a passport of the Customer party and a check of it that waits
    /// on <paramref name="connection"/>, so a run meets no check of another test.</summary>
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
            VALUES (@submission, @party, @a_tenant, N'Casey', N'Ngata', '1992-11-03');
            INSERT INTO [DueDiligenceDocuments]
                ([PublicId], [TenantId], [PartyId], [Type], [IssuingCountry], [Number], [NumberNormalized], [ExpiryDate],
                 [RecordedByUserId], [RecordedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @party, 0, 'NZ', N'LN112233', N'LN112233', '2031-06-30',
                    @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @document int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceIdentityChecks]
                ([PublicId], [TenantId], [RecordId], [PartyId], [SubmissionId], [Status], [FirstName], [FamilyName], [DateOfBirth],
                 [DocumentId], [ConsentGivenOn], [ConsentHow], [Connection], [ProviderCountry], [RequestedByUserId],
                 [RequestedByName], [RequestedAt], [Created], [CreatedBy], [LastModified])
            VALUES ('{publicId}', @a_tenant, @record, @party, @submission, 0, N'Casey', N'Ngata', '1992-11-03',
                    @document, '2026-12-16', N'Signed form.', N'{connection}', 'NZ', @a_adviser,
                    N'Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET());
            """);
        return publicId;
    }

    private static ApplicationDbContext OpenDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_database.ConnectionString).Options);

    /// <summary>A provider that gives every check the same result, and notes what it was sent.</summary>
    private sealed class ScriptedProvider(IdentityCheckCallResult result) : IIdentityChecks
    {
        public List<IdentityCheckQuestion> Checks { get; } = [];

        public Task<IdentityCheckCallResult> CheckAsync(string connection, IdentityCheckQuestion check, CancellationToken cancellationToken)
        {
            Checks.Add(check);
            return Task.FromResult(result);
        }
    }
}
