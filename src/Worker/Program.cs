using MyWealthV2.Infrastructure.CorporateActions;
using Hangfire;
using MyWealthV2.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Fx;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.MarketData;
using MyWealthV2.Infrastructure.BankFeed;
using MyWealthV2.Infrastructure.Broker;
using MyWealthV2.Infrastructure.BankReconciliations;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Schema;
using MyWealthV2.Infrastructure.Identity;
using MyWealthV2.Infrastructure.Interest;
using MyWealthV2.Infrastructure.MarketData;

if (HealthCheckCommand.IsRequested(args))
{
    Environment.ExitCode = await HealthCheckCommand.RunAsync(args);
    return;
}

// Market-data-on-demand R9: the market data sync command runs the jobs' code once and exits.
var syncMarketData = MarketDataSyncCommand.IsRequested(args);

var builder = WebApplication.CreateBuilder(syncMarketData ? args[1..] : args);

builder.AddServiceDefaults();
builder.AddInfrastructureServices();
builder.AddBankConnections(BankConnectionHost.Worker);
builder.AddBrokerConnections(BrokerConnectionHost.Worker);
builder.AddCustodianConnections(MyWealthV2.Infrastructure.Custodian.CustodianConnectionHost.Worker);
builder.AddScreeningConnections(MyWealthV2.Infrastructure.Screening.ScreeningConnectionHost.Worker);
builder.AddIdentityCheckConnections(MyWealthV2.Infrastructure.IdentityChecks.IdentityCheckConnectionHost.Worker);
builder.AddMarketDataConnections(MarketDataHost.Worker);
builder.AddMarketDataHistory();
builder.Services.AddScoped<IUser, SystemUser>();
builder.Services.AddScoped<OutboxProcessor>();
builder.Services.AddOutboxEventHandlers();
builder.Services.AddScoped<FxRateSyncJob>();
builder.Services.AddScoped<FxRateHistorySyncJob>();
builder.Services.AddScoped<FxRateHistoryHangfireJob>();
builder.Services.AddScoped(sp => new InstrumentPriceSyncJob(
    sp.GetRequiredService<IActiveInstrumentCatalog>(),
    sp.GetRequiredService<IInstrumentPriceSource>(),
    sp.GetRequiredService<IInstrumentPriceStore>(),
    sp.GetRequiredService<MarketDataConnections>(),
    sp.GetRequiredService<MarketDataHistorySettings>(),
    sp.GetRequiredService<TimeProvider>(),
    TimeSpan.FromSeconds(8),
    sp.GetRequiredService<ILogger<InstrumentPriceSyncJob>>()));
builder.Services.AddScoped<SyncMarketDataNow>();

// R9: the command starts no Hangfire server.
if (!syncMarketData)
{
    builder.Services.AddHangfireServer(options =>
    {
        options.Queues = ["reports", "rebalance", "outbox", "fx", "prices", BankStatementRecurringJob.Queue, InterestRunJob.Queue, MyWealthV2.Infrastructure.Valuations.ValuationRunJob.Queue, MyWealthV2.Infrastructure.AdvisoryFees.AdvisoryFeeRunJob.Queue, MarketDataRecurringJob.Queue, BrokerSyncRecurringJob.Queue, MyWealthV2.Infrastructure.Custodian.CustodianSyncRecurringJob.Queue, MyWealthV2.Infrastructure.Screening.ScreeningSyncRecurringJob.Queue, MyWealthV2.Infrastructure.IdentityChecks.IdentityCheckSyncRecurringJob.Queue, MyWealthV2.Infrastructure.DueDiligence.DueDiligenceReviewRecurringJob.Queue, MyWealthV2.Infrastructure.AdviceReviews.AdviceReviewRecurringJob.Queue];
    });
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var applicator = scope.ServiceProvider.GetRequiredService<SchemaApplicator>();
    await applicator.ApplyAsync(CancellationToken.None);

    var catalog = scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>();
    await catalog.ReloadAsync(CancellationToken.None);
}

// R9, R13: no port, no recurring job registered or changed; the result line and the exit code, then the process ends.
if (syncMarketData)
{
    Environment.ExitCode = await MarketDataSyncCommand.RunAsync(app.Services, CancellationToken.None);
    return;
}

OutboxRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
FxRateRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
FxRateHistoryRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
BankReconciliationRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.Custodian.CustodianReconciliationRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.Custodian.CustodianSyncRecurringJob.Register(
    app.Services.GetRequiredService<IRecurringJobManager>(),
    app.Services.GetRequiredService<JobStorage>(),
    app.Services.GetRequiredService<MyWealthV2.Infrastructure.Custodian.ConfiguredCustodianConnections>());
InterestRunRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.Valuations.ValuationRunRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.AdvisoryFees.AdvisoryFeeRunRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
InstrumentPriceRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
CorporateActionApplyRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
BankStatementRecurringJob.Register(
    app.Services.GetRequiredService<IRecurringJobManager>(),
    app.Services.GetRequiredService<JobStorage>(),
    app.Services.GetRequiredService<ConfiguredBankConnections>());
BrokerSyncRecurringJob.Register(
    app.Services.GetRequiredService<IRecurringJobManager>(),
    app.Services.GetRequiredService<JobStorage>(),
    app.Services.GetRequiredService<ConfiguredBrokerConnections>());
MarketDataRecurringJob.Register(
    app.Services.GetRequiredService<IRecurringJobManager>(),
    app.Services.GetRequiredService<JobStorage>(),
    app.Services.GetRequiredService<ConfiguredMarketDataConnections>());
MyWealthV2.Infrastructure.Screening.ScreeningRepeatRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.DueDiligence.DueDiligenceReviewRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.AdviceReviews.AdviceReviewRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.AccountMonitoring.AccountMonitoringRecurringJob.Register(app.Services.GetRequiredService<IRecurringJobManager>());
MyWealthV2.Infrastructure.Screening.ScreeningSyncRecurringJob.Register(
    app.Services.GetRequiredService<IRecurringJobManager>(),
    app.Services.GetRequiredService<JobStorage>(),
    app.Services.GetRequiredService<MyWealthV2.Infrastructure.Screening.ConfiguredScreeningConnections>());
MyWealthV2.Infrastructure.IdentityChecks.IdentityCheckSyncRecurringJob.Register(
    app.Services.GetRequiredService<IRecurringJobManager>(),
    app.Services.GetRequiredService<JobStorage>(),
    app.Services.GetRequiredService<MyWealthV2.Infrastructure.IdentityChecks.ConfiguredIdentityCheckConnections>());

if (app.Environment.IsDevelopment())
{
    app.UseHangfireDashboard("/hangfire");
}

app.MapDefaultEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    var catalog = scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>();
    await catalog.ReloadAsync(CancellationToken.None);
}

app.Run();
