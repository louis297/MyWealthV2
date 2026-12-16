extern alias WebHost;

using MyWealthV2.Application.CorporateActions;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Hosting;
using MyWealthV2.Application.FunctionalTests.MarketData;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.MarketData;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Application.FunctionalTests.Infrastructure;

public class WebApiFactory(
    string connectionString,
    string? identityAuthority = null,
    HttpMessageHandler? identityBackchannel = null,
    string environment = "Development",
    IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<WebHost::Program>
{
    /// <summary>Due-diligence-evidence §10: the document store of this host, a temporary folder of its own, with the
    /// upload on. A test that needs other values passes them in <c>settings</c>.</summary>
    public string DocumentStoreRoot { get; } =
        Directory.CreateTempSubdirectory("mywealth-identity-documents-functional-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"ConnectionStrings:{MyWealthV2.Shared.Services.Database}", connectionString);
        builder.UseSetting("Reports:StorageRoot", ReportStoragePaths.Root);
        builder.UseSetting(IdentityDocumentStorageOptions.UploadEnabledKey, "true");
        builder.UseSetting(IdentityDocumentStorageOptions.StorageRootKey, DocumentStoreRoot);
        builder.UseEnvironment(environment);
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        if (!string.IsNullOrWhiteSpace(identityAuthority))
        {
            builder.UseSetting("Identity:Authority", identityAuthority);
        }

        builder.ConfigureTestServices(services =>
        {
            // Every test reseeds Identity users. One PBKDF2 iteration keeps hashing cheap.
            // The count is stored in each hash, so IdentityHost still verifies these hashes.
            services.Configure<PasswordHasherOptions>(o => o.IterationCount = 1);
            services.AddTransient<IStartupFilter, TestConnection>();
            services.AddSingleton<CapturedWebApiLogs>();
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(sp => sp.GetRequiredService<CapturedWebApiLogs>());

            services.RemoveAll<IReportScheduler>();
            services.AddSingleton<RecordingReportScheduler>();
            services.AddSingleton<IReportScheduler>(sp => sp.GetRequiredService<RecordingReportScheduler>());
            services.RemoveAll<IRebalanceScheduler>();
            services.AddSingleton<RecordingRebalanceScheduler>();
            services.AddSingleton<IRebalanceScheduler>(sp => sp.GetRequiredService<RecordingRebalanceScheduler>());
            services.RemoveAll<IDepositReferenceSource>();
            services.AddSingleton<ScriptedDepositReferenceSource>();
            services.AddSingleton<IDepositReferenceSource>(sp => sp.GetRequiredService<ScriptedDepositReferenceSource>());
            services.RemoveAll<IBankConnections>();
            services.AddSingleton<IBankConnections, FakeBankConnections>();
            services.RemoveAll<MyWealthV2.Application.Custodian.ICustodianConnections>();
            services.AddSingleton<InKindTransfers.FakeCustodianConnections>();
            services.AddSingleton<MyWealthV2.Application.Custodian.ICustodianConnections>(sp => sp.GetRequiredService<InKindTransfers.FakeCustodianConnections>());
            services.RemoveAll<MyWealthV2.Application.Custodian.ICustodianTransfers>();
            services.AddSingleton<InKindTransfers.InMemoryCustodianTransfers>();
            services.AddSingleton<MyWealthV2.Application.Custodian.ICustodianTransfers>(sp => sp.GetRequiredService<InKindTransfers.InMemoryCustodianTransfers>());
            services.RemoveAll<MyWealthV2.Application.Custodian.ICustodianElections>();
            services.AddSingleton<CorporateActions.InMemoryCustodianElections>();
            services.AddSingleton<MyWealthV2.Application.Custodian.ICustodianElections>(sp => sp.GetRequiredService<CorporateActions.InMemoryCustodianElections>());
            services.RemoveAll<MyWealthV2.Application.Custodian.ICustodianFeed>();
            services.AddSingleton<InKindTransfers.InMemoryCustodianFeed>();
            services.AddSingleton<MyWealthV2.Application.Custodian.ICustodianFeed>(sp => sp.GetRequiredService<InKindTransfers.InMemoryCustodianFeed>());
            services.RemoveAll<MyWealthV2.Application.DueDiligence.IScreeningChecks>();
            services.AddSingleton<DueDiligence.InMemoryScreeningChecks>();
            services.AddSingleton<MyWealthV2.Application.DueDiligence.IScreeningChecks>(sp => sp.GetRequiredService<DueDiligence.InMemoryScreeningChecks>());
            services.RemoveAll<MyWealthV2.Application.DueDiligence.IScreeningConnections>();
            services.AddSingleton<DueDiligence.FakeScreeningConnections>();
            services.AddSingleton<MyWealthV2.Application.DueDiligence.IScreeningConnections>(sp => sp.GetRequiredService<DueDiligence.FakeScreeningConnections>());
            services.RemoveAll<MyWealthV2.Application.DueDiligence.IIdentityCheckConnections>();
            services.AddSingleton<DueDiligence.FakeIdentityCheckConnections>();
            services.AddSingleton<MyWealthV2.Application.DueDiligence.IIdentityCheckConnections>(sp => sp.GetRequiredService<DueDiligence.FakeIdentityCheckConnections>());
            services.RemoveAll<MyWealthV2.Application.DueDiligence.IIdentityChecks>();
            services.AddSingleton<DueDiligence.InMemoryIdentityChecks>();
            services.AddSingleton<MyWealthV2.Application.DueDiligence.IIdentityChecks>(sp => sp.GetRequiredService<DueDiligence.InMemoryIdentityChecks>());
            services.RemoveAll<MyWealthV2.Application.Broker.IBrokerConnections>();
            services.AddSingleton<Broker.FakeBrokerConnections>();
            services.AddSingleton<MyWealthV2.Application.Broker.IBrokerConnections>(sp => sp.GetRequiredService<Broker.FakeBrokerConnections>());
            services.RemoveAll<MyWealthV2.Application.Broker.IBrokerOrders>();
            services.AddSingleton<Broker.InMemoryBrokerOrders>();
            services.AddSingleton<MyWealthV2.Application.Broker.IBrokerOrders>(sp => sp.GetRequiredService<Broker.InMemoryBrokerOrders>());
            services.RemoveAll<MyWealthV2.Application.Broker.IBrokerFeed>();
            services.AddSingleton<Broker.InMemoryBrokerFeed>();
            services.AddSingleton<MyWealthV2.Application.Broker.IBrokerFeed>(sp => sp.GetRequiredService<Broker.InMemoryBrokerFeed>());
            services.RemoveAll<IBankFeed>();
            services.AddSingleton<InMemoryBankFeed>();
            services.AddSingleton<IBankFeed>(sp => sp.GetRequiredService<InMemoryBankFeed>());
            services.RemoveAll<IBankPayments>();
            services.AddSingleton<InMemoryBankPayments>();
            services.AddSingleton<IBankPayments>(sp => sp.GetRequiredService<InMemoryBankPayments>());
            services.RemoveAll<MarketDataConnections>();
            services.AddSingleton(MarketDataHttp.Connections);
            services.RemoveAll<IMarketPrices>();
            services.AddSingleton<InMemoryMarketPrices>();
            services.AddSingleton<IMarketPrices>(sp => sp.GetRequiredService<InMemoryMarketPrices>());
            services.RemoveAll<ICorporateActionFeed>();
            services.AddSingleton<InMemoryCorporateActionFeed>();
            services.AddSingleton<ICorporateActionFeed>(sp => sp.GetRequiredService<InMemoryCorporateActionFeed>());
            services.AddSingleton<CollidingAccountSaveInterceptor>();
            services.AddScoped<ISaveChangesInterceptor>(sp => sp.GetRequiredService<CollidingAccountSaveInterceptor>());

            if (identityBackchannel is not null && !string.IsNullOrWhiteSpace(identityAuthority))
            {
                var authority = identityAuthority.TrimEnd('/');
                var handler = identityBackchannel;
                services.AddSingleton<IPostConfigureOptions<JwtBearerOptions>>(
                    new JwtBearerBackchannelPostConfigure(authority, handler));
            }
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        DeleteDocumentStore();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        DeleteDocumentStore();
    }

    private void DeleteDocumentStore()
    {
        if (Directory.Exists(DocumentStoreRoot))
        {
            Directory.Delete(DocumentStoreRoot, recursive: true);
        }
    }
}

internal sealed class JwtBearerBackchannelPostConfigure(string authority, HttpMessageHandler handler)
    : IPostConfigureOptions<JwtBearerOptions>
{
    public void PostConfigure(string? name, JwtBearerOptions options)
    {
        options.Authority = authority;
        options.MetadataAddress = authority + "/.well-known/openid-configuration";
        options.RequireHttpsMetadata = false;
        options.BackchannelHttpHandler = handler;
        options.Backchannel = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = options.BackchannelTimeout,
            MaxResponseContentBufferSize = 1024 * 1024 * 10
        };
        options.Backchannel.DefaultRequestHeaders.UserAgent.ParseAdd("Microsoft ASP.NET Core JwtBearer handler");
        options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            options.MetadataAddress,
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever(options.Backchannel) { RequireHttps = false })
        {
            RefreshInterval = options.RefreshInterval,
            AutomaticRefreshInterval = options.AutomaticRefreshInterval
        };
    }
}
