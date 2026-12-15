using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyWealthV2.Schema;
using MyWealthV2.Shared;
using MyWealthV2.Simulator.Bank;
using MyWealthV2.Simulator.Control;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Hosting;
using MyWealthV2.Simulator.Market;
using MyWealthV2.Simulator.Party;
using MyWealthV2.Simulator.Seeding;
using MyWealthV2.Simulator.Worlds;
using Scalar.AspNetCore;

if (HealthCheckCommand.IsRequested(args))
{
    Environment.ExitCode = await HealthCheckCommand.RunAsync(args);
    return;
}

// Rich-demo-seed R1, R3: an explicit command in any environment (rich-seed-outside-development R1), never part of a
// normal start.
var seedRich = SimulatorRichSeed.IsRequested(args);

var builder = WebApplication.CreateBuilder(seedRich ? args[1..] : args);

builder.AddServiceDefaults();
builder.AddPublicHostForwardedHeaders();
builder.AddPublicHostDataProtection("mywealth-simulator");
builder.AddSimulatorAuthentication();
builder.Services.AddOpenApi();

// Simulator spec R14: the simulator's own database, and no other.
var connectionString = builder.Configuration.GetConnectionString(Services.SimulatorDatabase);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException($"Connection string '{Services.SimulatorDatabase}' not found.");
}

builder.Services.AddDbContext<SimulatorDbContext>(options => options.UseSqlServer(connectionString));
builder.EnrichSqlServerDbContext<SimulatorDbContext>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new UtcInstantJsonConverter()));

// Simulator spec R31: checked before the host listens, from the configuration, in every environment.
var partyApiKey = PartyEndpoints.ReadPartyApiKey(builder.Configuration);

// Deposit matching R39: a bad standing account stops the host before it listens.
builder.Services.AddSingleton(BankStandingAccounts.Read(builder.Configuration));

// Trade-settlement R37: a bad broker bank account stops the host before it listens.
builder.Services.AddSingleton(MyWealthV2.Simulator.Broker.BrokerBankAccounts.Read(builder.Configuration));

// Simulated instruments R20: a bad standing instrument stops the host before it listens.
builder.Services.AddSingleton(MarketStandingInstruments.Read(builder.Configuration));
builder.Services.AddSingleton(MyWealthV2.Simulator.Custodian.CustodianStandingAccounts.Read(builder.Configuration));

// Due-diligence-screening R48: a bad standing entry stops the host before it listens.
builder.Services.AddSingleton(MyWealthV2.Simulator.Screening.ScreeningStandingEntries.Read(builder.Configuration));
builder.Services.AddSingleton(MyWealthV2.Simulator.IdentityChecks.IdentityCheckStandingRecords.Read(builder.Configuration));

var app = builder.Build();

// Simulator spec R15: apply database/simulator/ scripts before the host listens.
await SchemaApplicator.ForDatabase(
        connectionString,
        Path.Combine(AppContext.BaseDirectory, "simulator-schema"),
        app.Services.GetRequiredService<ILogger<SchemaApplicator>>())
    .ApplyAsync(CancellationToken.None);
await WorldStartup.EnsureWorldAsync(app.Services, CancellationToken.None);
await BankStandingAccounts.EnsureAsync(app.Services, CancellationToken.None);
await MarketStandingInstruments.EnsureAsync(app.Services, CancellationToken.None);
await MyWealthV2.Simulator.Custodian.CustodianStandingAccounts.EnsureAsync(app.Services, CancellationToken.None);
await MyWealthV2.Simulator.Screening.ScreeningStandingEntries.EnsureAsync(app.Services, CancellationToken.None);
await MyWealthV2.Simulator.IdentityChecks.IdentityCheckStandingRecords.EnsureAsync(app.Services, CancellationToken.None);

// Rich-demo-seed R1, R27: after the world and the standing accounts exist; it never listens.
if (seedRich)
{
    var result = await SimulatorRichSeed.RunAsync(app.Services, app.Environment.IsDevelopment(), CancellationToken.None);
    Environment.ExitCode = SimulatorRichSeed.ExitCode(result);
    return;
}

app.UsePublicHostForwardedHeaders(trustAnyProxyInDevelopment: true);
app.UseSurfacePorts();
app.UseAuthentication();
app.UseAuthorization();

app.MapSimulatorSession();
app.MapOpenApi().RequireAuthorization(SimulatorAuthentication.OperatorPolicy);
app.MapScalarApiReference().RequireAuthorization(SimulatorAuthentication.OperatorPolicy);

app.MapControlEndpoints();
app.MapPartyEndpoints(partyApiKey);
app.MapDefaultEndpoints();

app.Run();

public partial class Program;
