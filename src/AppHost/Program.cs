using Aspire.Hosting.Dotnet;
using MyWealthV2.Shared;

var builder = DistributedApplication.CreateBuilder(args);

builder.AddAzureContainerAppEnvironment("aca-env");

var sqlServer = builder
    .AddAzureSqlServer(Services.DatabaseServer)
    .RunAsContainer(container => 
        container.WithLifetime(ContainerLifetime.Persistent));

var databaseServer = sqlServer.AddDatabase(Services.Database);

// Simulator spec R14: the simulator's own database on the same server. No platform host references it.
var simulatorDatabase = sqlServer.AddDatabase(Services.SimulatorDatabase);

var solutionRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
var reportsPath = Path.Combine(solutionRoot, "artifacts", "reports");
Directory.CreateDirectory(reportsPath);

// Due-diligence-evidence §9.1: the copies of identity documents, beside the reports and not inside them. webapi only.
var identityDocumentsPath = Path.Combine(solutionRoot, "artifacts", "due-diligence-documents");
Directory.CreateDirectory(identityDocumentsPath);

var web = builder.AddDotnetProject(Services.WebApi, "../Web/Web.csproj")
    .WithReference(databaseServer)
    .WaitFor(databaseServer)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithAspNetCoreEnvironment()
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayText = "Scalar API Reference";
        url.Url = "/scalar";
    })
    //.WithBindMount(reportsPath, "/data/reports")
    .WithEnvironment("Reports__StorageRoot", reportsPath)
    // Due-diligence-evidence R18, §9.1: Development takes copies of identity documents.
    .WithEnvironment("DueDiligence__Documents__UploadEnabled", "true")
    .WithEnvironment("DueDiligence__Documents__StorageRoot", identityDocumentsPath)
    // Interest run R32, §9.1: a SystemAdmin may run interest for a day that has not ended, in Development only.
    .WithEnvironment("Interest__AllowFutureAsOfDates", "true");
    //.WithVolume("reports", "/data/reports", env: "Reports__StorageRoot");

// Smoke tenant passwords (docs/smoke-test.md §5). Set in user secrets as Smoke:AdviserPassword and
// Smoke:CustomerPassword; tests/Smoke.Tests reads the same store. Missing → webapi skips the smoke seed.
if (!string.IsNullOrWhiteSpace(builder.Configuration["Smoke:AdviserPassword"])
    && !string.IsNullOrWhiteSpace(builder.Configuration["Smoke:CustomerPassword"]))
{
    var smokeAdviserPassword = builder.AddParameterFromConfiguration(
        "smoke-adviser-password", "Smoke:AdviserPassword", secret: true);
    var smokeCustomerPassword = builder.AddParameterFromConfiguration(
        "smoke-customer-password", "Smoke:CustomerPassword", secret: true);
    web.WithEnvironment("Smoke__AdviserPassword", smokeAdviserPassword)
        .WithEnvironment("Smoke__CustomerPassword", smokeCustomerPassword);
}

var identity = builder.AddDotnetProject(Services.Identity, "../IdentityHost/IdentityHost.csproj")
    .WithReference(databaseServer)
    .WaitFor(web)
    .WithExternalHttpEndpoints()
    .WithAspNetCoreEnvironment();

web.WithReference(identity)
    .WithEnvironment("Identity__Authority", identity.GetEndpoint("https"));

var adviserPortalClientSecret = builder.AddParameter("adviser-portal-client-secret", secret: true);

identity.WithEnvironment("Identity__AdviserPortalClientSecret", adviserPortalClientSecret);

var bff = builder.AddDotnetProject(Services.BffAdviserPortal, "../BffAdviserPortal/BffAdviserPortal.csproj")
    .WithReference(web)
    .WithReference(identity)
    .WaitFor(web)
    .WaitFor(identity)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithAspNetCoreEnvironment()
    .WithEnvironment("Authentication__Authority", identity.GetEndpoint("https"))
    .WithEnvironment("Authentication__ClientSecret", adviserPortalClientSecret)
    .WithEnvironment("Api__BaseAddress", "https+http://webapi")
    .WithUrlForEndpoint("https", url =>
    {
        url.DisplayText = "Adviser Portal";
        url.Url = "/";
    })
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayLocation = UrlDisplayLocation.DetailsOnly;
    });

var portal = builder.AddViteApp(Services.AdviserPortal, "../AdviserPortal")
    .WithExternalHttpEndpoints()
    .WithEnvironment("BROWSER", "none")
    .WithEnvironment("VITE_BFF_HTTP", bff.GetEndpoint("https"))
    .WithUrls(context =>
    {
        foreach (var url in context.Urls)
        {
            url.DisplayLocation = UrlDisplayLocation.DetailsOnly;
        }
    });

bff.WithEnvironment("Spa__DevServerUrl", portal.GetEndpoint("http"));
bff.WithEnvironment("Authentication__PublicOrigin", bff.GetEndpoint("https"));

identity.WithPortalOrigins(bff);

var customerPortalClientSecret = builder.AddParameter("customer-portal-client-secret", secret: true);

identity.WithEnvironment("Identity__CustomerPortalClientSecret", customerPortalClientSecret);

var customerBff = builder.AddDotnetProject(Services.BffCustomerPortal, "../BffCustomerPortal/BffCustomerPortal.csproj")
    .WithReference(web)
    .WithReference(identity)
    .WaitFor(web)
    .WaitFor(identity)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithAspNetCoreEnvironment()
    .WithEnvironment("Authentication__Authority", identity.GetEndpoint("https"))
    .WithEnvironment("Authentication__ClientSecret", customerPortalClientSecret)
    .WithEnvironment("Api__BaseAddress", "https+http://webapi")
    .WithUrlForEndpoint("https", url =>
    {
        url.DisplayText = "Customer Portal";
        url.Url = "/";
    })
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayLocation = UrlDisplayLocation.DetailsOnly;
    });

customerBff.WithEnvironment("Authentication__PublicOrigin", customerBff.GetEndpoint("https"));
identity.WithEnvironment("Identity__CustomerPortalOrigins__0", customerBff.GetEndpoint("https"));

var customerPortal = builder.AddViteApp(Services.CustomerPortal, "../CustomerPortal")
    .WithExternalHttpEndpoints()
    .WithEnvironment("BROWSER", "none")
    .WithEnvironment("VITE_BFF_HTTP", customerBff.GetEndpoint("https"))
    .WithUrls(context =>
    {
        foreach (var url in context.Urls)
        {
            url.DisplayLocation = UrlDisplayLocation.DetailsOnly;
        }
    });

customerBff.WithEnvironment("Spa__DevServerUrl", customerPortal.GetEndpoint("http"));

var backOfficeClientSecret = builder.AddParameter("back-office-client-secret", secret: true);

identity.WithEnvironment("Identity__BackOfficeClientSecret", backOfficeClientSecret);

var backOffice = builder.AddDotnetProject(Services.BackOffice, "../BackOffice/BackOffice.csproj")
    .WithReference(web)
    .WithReference(identity)
    .WaitFor(web)
    .WaitFor(identity)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithAspNetCoreEnvironment()
    .WithEnvironment("Authentication__Authority", identity.GetEndpoint("https"))
    .WithEnvironment("Authentication__ClientSecret", backOfficeClientSecret)
    .WithEnvironment("Api__BaseAddress", "https+http://webapi")
    .WithUrlForEndpoint("https", url =>
    {
        url.DisplayText = "Back Office";
        url.Url = "/";
    });

backOffice.WithEnvironment("Authentication__PublicOrigin", backOffice.GetEndpoint("https"));
identity.WithEnvironment("Identity__BackOfficeOrigin", backOffice.GetEndpoint("https"));

// Simulator spec R6: identity seeds the fourth client from this secret. The simulator resource uses it too.
var simulatorClientSecret = builder.AddParameter("simulator-client-secret", secret: true);

identity.WithEnvironment("Identity__SimulatorClientSecret", simulatorClientSecret);

// Simulator spec §9.2. The party endpoint is for the platform (roadmap B3) and is not external. Only worker
// receives the party key: it reads the simulator bank through bank connection "simulator" (deposit-matching §9.1).
var simulatorPartyApiKey = builder.AddParameter("simulator-party-api-key", secret: true);

var simulator = builder.AddDotnetProject(Services.Simulator, "../Simulator/Simulator.csproj")
    .WithReference(simulatorDatabase)
    .WithReference(identity)
    .WaitFor(simulatorDatabase)
    .WaitFor(identity)
    .WithHttpEndpoint(name: "party")
    .WithExternalHttpEndpoints()
    .WithEndpoint("party", endpoint => endpoint.IsExternal = false)
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithAspNetCoreEnvironment()
    .WithEnvironment("Authentication__Authority", identity.GetEndpoint("https"))
    .WithEnvironment("Authentication__ClientSecret", simulatorClientSecret)
    .WithEnvironment("Simulator__PartyApiKey", simulatorPartyApiKey)
    .WithUrlForEndpoint("https", url =>
    {
        url.DisplayText = "Simulator";
        url.Url = "/scalar";
    })
    .WithUrlForEndpoint("party", url =>
    {
        url.DisplayLocation = UrlDisplayLocation.DetailsOnly;
    });

// Rich-demo-seed R1–R3, §8.1: the simulator side of the rich seed. The simulator with --seed-rich, the same database
// and settings, started only by hand (dashboard or `aspire resource simulator-seed-rich start`) before seed-rich; it
// never listens and exits when done.
var simulatorSeedRich = builder.AddDotnetProject("simulator-seed-rich", "../Simulator/Simulator.csproj", o => o.ExcludeLaunchProfile = true)
    .WithArgs("--seed-rich")
    .WithReference(simulatorDatabase)
    .WithReference(identity)
    .WaitFor(simulator)
    .WithAspNetCoreEnvironment()
    .WithEnvironment("Authentication__Authority", identity.GetEndpoint("https"))
    .WithEnvironment("Authentication__ClientSecret", simulatorClientSecret)
    .WithEnvironment("Simulator__PartyApiKey", simulatorPartyApiKey)
    .WithEnvironment("Authentication__PublicOrigin", simulator.GetEndpoint("https"))
    .WithExplicitStart();

// Both simulator hosts read the same standing accounts and instruments.
IResourceBuilder<DotnetProjectResource>[] simulatorHosts = [simulator, simulatorSeedRich];

// Deposit matching R39, §9.1: the simulator bank opens the trust accounts TestSeed gives its client money accounts.
string[][] standingAccounts =
[
    ["SIM-DEMO-USD", "USD", "Demo Advisory Client Funds Trust Account"],
    ["SIM-DEMO-NZD", "NZD", "Demo Advisory Client Funds Trust Account"],
    ["SIM-DEMO2-USD", "USD", "Demo Advisory 2 Client Funds Trust Account"],
    ["SIM-DEMO2-NZD", "NZD", "Demo Advisory 2 Client Funds Trust Account"],
    // Rich-demo-seed R43: the bank accounts of the seeded managed fund.
    ["SIM-DEMO-FUND-USD", "USD", "Example Balanced Fund"],
    ["SIM-DEMO-FUND-NZD", "NZD", "Example Balanced Fund"]
];
for (var i = 0; i < standingAccounts.Length; i++)
{
    foreach (var host in simulatorHosts) host.WithEnvironment($"Simulator__Bank__StandingAccounts__{i}__AccountNumber", standingAccounts[i][0])
        .WithEnvironment($"Simulator__Bank__StandingAccounts__{i}__Currency", standingAccounts[i][1])
        .WithEnvironment($"Simulator__Bank__StandingAccounts__{i}__Name", standingAccounts[i][2]);
}

// In-kind transfers R61, §9.1: the simulator custodian opens the safekeeping accounts TestSeed gives each firm, with
// the holdings TestSeed gives the firm's Custodial accounts as their positions, so the first reconciliation agrees.
// Dividends R57, §9.1: each pays its income into the firm's client money account in its currency.
// Rich-demo-seed R43: the seeded managed fund's accounts pay into the fund's bank accounts, and open empty.
string[][] standingCustody =
[
    ["SIM-DEMO-CUSTODY-USD", "USD", "Demo Advisory Nominees", "SIM-DEMO-USD"],
    ["SIM-DEMO-CUSTODY-NZD", "NZD", "Demo Advisory Nominees", "SIM-DEMO-NZD"],
    ["SIM-DEMO2-CUSTODY-USD", "USD", "Demo Advisory 2 Nominees", "SIM-DEMO2-USD"],
    ["SIM-DEMO2-CUSTODY-NZD", "NZD", "Demo Advisory 2 Nominees", "SIM-DEMO2-NZD"],
    ["SIM-DEMO-FUND-CUSTODY-USD", "USD", "Example Balanced Fund", "SIM-DEMO-FUND-USD"],
    ["SIM-DEMO-FUND-CUSTODY-NZD", "NZD", "Example Balanced Fund", "SIM-DEMO-FUND-NZD"]
];
string[] openedEmpty = ["SIM-DEMO-FUND-CUSTODY-USD"];
var seededUsdPositions = SeededCustodialHoldings.Usd;
for (var i = 0; i < standingCustody.Length; i++)
{
    foreach (var host in simulatorHosts) host.WithEnvironment($"Simulator__Custodian__StandingAccounts__{i}__AccountNumber", standingCustody[i][0])
        .WithEnvironment($"Simulator__Custodian__StandingAccounts__{i}__Currency", standingCustody[i][1])
        .WithEnvironment($"Simulator__Custodian__StandingAccounts__{i}__Name", standingCustody[i][2])
        .WithEnvironment($"Simulator__Custodian__StandingAccounts__{i}__IncomeAccountNumber", standingCustody[i][3]);
    if (standingCustody[i][1] != "USD" || openedEmpty.Contains(standingCustody[i][0]))
    {
        continue;
    }

    for (var j = 0; j < seededUsdPositions.Count; j++)
    {
        foreach (var host in simulatorHosts) host.WithEnvironment($"Simulator__Custodian__StandingAccounts__{i}__Positions__{j}__Symbol", seededUsdPositions[j].Symbol)
            .WithEnvironment($"Simulator__Custodian__StandingAccounts__{i}__Positions__{j}__Quantity",
                seededUsdPositions[j].Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}

// Trade-settlement R2, R37, §9.1: the broker's own bank accounts, the payee of the firm's settlement payments and the
// payer of the broker's receipts. webapi and worker read them on the broker connection; the simulator broker pays
// from them.
string[][] brokerBankAccounts =
[
    ["USD", "BRK-SIM-USD", "Simulator Broker USD Settlement Account"],
    ["NZD", "BRK-SIM-NZD", "Simulator Broker NZD Settlement Account"]
];
for (var i = 0; i < brokerBankAccounts.Length; i++)
{
    foreach (var host in simulatorHosts) host.WithEnvironment($"Simulator__Broker__BankAccounts__{i}__Currency", brokerBankAccounts[i][0])
        .WithEnvironment($"Simulator__Broker__BankAccounts__{i}__AccountNumber", brokerBankAccounts[i][1])
        .WithEnvironment($"Simulator__Broker__BankAccounts__{i}__Name", brokerBankAccounts[i][2]);
}

// Simulated instruments R20, §9.1: the simulator market's standing instruments, the symbols TestSeed adds to the
// catalog of each firm.
string[][] standingInstruments =
[
    ["ACME.SIM", "Acme Simulated Holdings", "USD", "100.00"],
    ["KIWI.SIM", "Kiwi Simulated Fund", "NZD", "5.00"]
];
for (var i = 0; i < standingInstruments.Length; i++)
{
    foreach (var host in simulatorHosts) host.WithEnvironment($"Simulator__Market__StandingInstruments__{i}__Symbol", standingInstruments[i][0])
        .WithEnvironment($"Simulator__Market__StandingInstruments__{i}__Name", standingInstruments[i][1])
        .WithEnvironment($"Simulator__Market__StandingInstruments__{i}__Currency", standingInstruments[i][2])
        .WithEnvironment($"Simulator__Market__StandingInstruments__{i}__Price", standingInstruments[i][3]);
}

// Due-diligence-screening R48, §9.1: two standing list entries of the simulator's screening provider, one of each kind,
// both invented, with a family name no seeded Customer has.
string[][] standingScreeningEntries =
[
    ["PoliticallyExposedPerson", "Pat", "Exampleton", "1958-02-11", "Sample list of prominent public functions",
        "Sample entry: an invented former minister of an invented country."],
    ["Sanctions", "Morgan", "Samplestone", "1971-09-30", "Sample consolidated sanctions list",
        "Sample entry: an invented designation of an invented person."]
];
for (var i = 0; i < standingScreeningEntries.Length; i++)
{
    foreach (var host in simulatorHosts) host.WithEnvironment($"Simulator__Screening__StandingEntries__{i}__Kind", standingScreeningEntries[i][0])
        .WithEnvironment($"Simulator__Screening__StandingEntries__{i}__FirstName", standingScreeningEntries[i][1])
        .WithEnvironment($"Simulator__Screening__StandingEntries__{i}__FamilyName", standingScreeningEntries[i][2])
        .WithEnvironment($"Simulator__Screening__StandingEntries__{i}__DateOfBirth", standingScreeningEntries[i][3])
        .WithEnvironment($"Simulator__Screening__StandingEntries__{i}__ListName", standingScreeningEntries[i][4])
        .WithEnvironment($"Simulator__Screening__StandingEntries__{i}__Detail", standingScreeningEntries[i][5]);
}

// Due-diligence-identity-checks R37, §9.1: two standing records of the simulator's identity check provider, one invented
// person in a sample passport register and in a sample credit file, with a family name no seeded Customer has.
string[][] standingIdentityRecords =
[
    ["Sample passport register", "Robin", "Exampleby", "1975-04-09", "Passport", "NZ", "EX750409", ""],
    ["Sample credit file", "Robin", "Exampleby", "1975-04-09", "", "", "", "Sample entry: an invented credit file."]
];
for (var i = 0; i < standingIdentityRecords.Length; i++)
{
    var record = standingIdentityRecords[i];
    foreach (var host in simulatorHosts)
    {
        host.WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__Source", record[0])
            .WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__FirstName", record[1])
            .WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__FamilyName", record[2])
            .WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__DateOfBirth", record[3]);
        if (record[4].Length > 0)
        {
            host.WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__DocumentType", record[4])
                .WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__IssuingCountry", record[5])
                .WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__DocumentNumber", record[6]);
        }

        if (record[7].Length > 0)
        {
            host.WithEnvironment($"Simulator__IdentityChecks__StandingRecords__{i}__Detail", record[7]);
        }
    }
}

// Simulator spec R12: the host tells the party port from the control ports by the port Kestrel listens on.
simulator.WithEnvironment("Simulator__PartyPort", simulator.GetEndpoint("party").Property(EndpointProperty.TargetPort));
simulator.WithEnvironment("Authentication__PublicOrigin", simulator.GetEndpoint("https"));
identity.WithEnvironment("Identity__SimulatorOrigin", simulator.GetEndpoint("https"));

var eodhdApiKey = builder.AddParameter("eodhd-api-key", secret: true);

// Deposit matching R1, §9.1: webapi knows only the connection name and adapter; worker also gets the URL and the
// key. worker does not wait for the simulator: a missing party is a normal state (ADR 0021 rule 15).
web.WithEnvironment("BankConnections__simulator__Adapter", "Simulator");

// Orders R2, §9.1: the same pattern for the broker connection. worker sends the orders and reads the reports.
web.WithEnvironment("BrokerConnections__simulator__Adapter", "Simulator");

// In-kind transfers R1, §9.1: the same pattern for the custodian connection. worker sends the transfers and reads the
// custody feed.
web.WithEnvironment("CustodianConnections__simulator__Adapter", "Simulator");

// Due-diligence-screening R5, §9.1: the same pattern for the screening connection, with the country of its provider.
// worker sends the checks.
web.WithEnvironment("ScreeningConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("ScreeningConnections__simulator__Country", "NZ");

// Due-diligence-identity-checks R5, §9.1: the same pattern for the identity check connection. worker sends the checks.
web.WithEnvironment("IdentityCheckConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("IdentityCheckConnections__simulator__Country", "NZ");
foreach (var account in brokerBankAccounts)
{
    web.WithEnvironment($"BrokerConnections__simulator__BankAccounts__{account[0]}__AccountNumber", account[1])
        .WithEnvironment($"BrokerConnections__simulator__BankAccounts__{account[0]}__AccountName", account[2]);
}

// Simulated instruments R1, §9.1: the same pattern for the market data connection; its suffix decides which
// instruments the simulator prices.
web.WithEnvironment("MarketDataConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("MarketDataConnections__simulator__SymbolSuffix", ".SIM");

// Rich-demo-seed R1–R3, §8.1: the platform side of the rich seed. webapi with --seed-rich, the same database and
// connections, started only by hand (dashboard or `aspire resource seed-rich start`); it never listens and exits when
// done. It waits for webapi, which has applied the schema scripts and the Development seed by then.
var seedRich = builder.AddDotnetProject("seed-rich", "../Web/Web.csproj", o => o.ExcludeLaunchProfile = true)
    .WithArgs("--seed-rich")
    .WithReference(databaseServer)
    .WithReference(identity)
    .WithEnvironment("Identity__Authority", identity.GetEndpoint("https"))
    .WaitFor(web)
    .WithAspNetCoreEnvironment()
    .WithEnvironment("BankConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("BrokerConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("CustodianConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("ScreeningConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("ScreeningConnections__simulator__Country", "NZ")
    .WithEnvironment("IdentityCheckConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("IdentityCheckConnections__simulator__Country", "NZ")
    .WithEnvironment("MarketDataConnections__simulator__Adapter", "Simulator")
    .WithEnvironment("MarketDataConnections__simulator__SymbolSuffix", ".SIM")
    .WithExplicitStart();
foreach (var account in brokerBankAccounts)
{
    seedRich.WithEnvironment($"BrokerConnections__simulator__BankAccounts__{account[0]}__AccountNumber", account[1])
        .WithEnvironment($"BrokerConnections__simulator__BankAccounts__{account[0]}__AccountName", account[2]);
}

// The database, connections and settings of worker; the running worker and the market data sync command share them.
IResourceBuilder<DotnetProjectResource> WithWorkerSettings(IResourceBuilder<DotnetProjectResource> resource)
{
    resource
        .WithReference(databaseServer)
        .WaitFor(databaseServer)
        .WithEnvironment("BankConnections__simulator__Adapter", "Simulator")
        .WithEnvironment("BankConnections__simulator__BaseUrl", simulator.GetEndpoint("party"))
        .WithEnvironment("BankConnections__simulator__ApiKey", simulatorPartyApiKey)
        .WithEnvironment("BrokerConnections__simulator__Adapter", "Simulator")
        .WithEnvironment("BrokerConnections__simulator__BaseUrl", simulator.GetEndpoint("party"))
        .WithEnvironment("BrokerConnections__simulator__ApiKey", simulatorPartyApiKey)
        .WithEnvironment("CustodianConnections__simulator__Adapter", "Simulator")
        .WithEnvironment("CustodianConnections__simulator__BaseUrl", simulator.GetEndpoint("party"))
        .WithEnvironment("CustodianConnections__simulator__ApiKey", simulatorPartyApiKey)
        .WithEnvironment("ScreeningConnections__simulator__Adapter", "Simulator")
        .WithEnvironment("ScreeningConnections__simulator__Country", "NZ")
        .WithEnvironment("ScreeningConnections__simulator__BaseUrl", simulator.GetEndpoint("party"))
        .WithEnvironment("ScreeningConnections__simulator__ApiKey", simulatorPartyApiKey)
        .WithEnvironment("IdentityCheckConnections__simulator__Adapter", "Simulator")
        .WithEnvironment("IdentityCheckConnections__simulator__Country", "NZ")
        .WithEnvironment("IdentityCheckConnections__simulator__BaseUrl", simulator.GetEndpoint("party"))
        .WithEnvironment("IdentityCheckConnections__simulator__ApiKey", simulatorPartyApiKey)
        .WithEnvironment("MarketDataConnections__simulator__Adapter", "Simulator")
        .WithEnvironment("MarketDataConnections__simulator__SymbolSuffix", ".SIM")
        .WithEnvironment("MarketDataConnections__simulator__BaseUrl", simulator.GetEndpoint("party"))
        .WithEnvironment("MarketDataConnections__simulator__ApiKey", simulatorPartyApiKey)
        .WithAspNetCoreEnvironment()
        .WithEnvironment("Reports__StorageRoot", reportsPath)
        .WithEnvironment("Eodhd__ApiKey", eodhdApiKey)
        // Market data history R1, §9.1: prices and rates are stored for every date from the floor date.
        .WithEnvironment("MarketDataHistory__FloorDate", "2026-01-01");

    // Trade-settlement R2, §9.1: worker creates and sends the settlement payments to the broker's bank accounts.
    foreach (var account in brokerBankAccounts)
    {
        resource.WithEnvironment($"BrokerConnections__simulator__BankAccounts__{account[0]}__AccountNumber", account[1])
            .WithEnvironment($"BrokerConnections__simulator__BankAccounts__{account[0]}__AccountName", account[2]);
    }

    return resource;
}

WithWorkerSettings(builder.AddDotnetProject(Services.Worker, "../Worker/Worker.csproj"))
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health", endpointName: "http")
    //.WithVolume("reports", "/data/reports", env: "Reports__StorageRoot")
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayText = "Hangfire";
        url.Url = "/hangfire";
    });

// Market-data-on-demand R14, §8.1: the market data sync command. worker with --sync-market-data and the settings of the
// running worker, started only by hand (dashboard or `aspire resource sync-market-data start`); it never listens and
// exits when done.
WithWorkerSettings(builder.AddDotnetProject("sync-market-data", "../Worker/Worker.csproj", o => o.ExcludeLaunchProfile = true))
    .WithArgs("--sync-market-data")
    .WithExplicitStart();

builder.Build().Run();
