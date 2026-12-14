extern alias BffHost;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using BffHost::MyWealthV2.BffAdviserPortal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.FunctionalTests.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace MyWealthV2.Application.FunctionalTests.Bff;

public sealed class BffFactory : WebApplicationFactory<BffHost::Program>
{
    private readonly string _authority;
    private readonly HttpMessageHandler _identityHandler;
    private readonly string _environment;
    private readonly IWebApiTransport? _api;
    private readonly string? _apiBaseAddress;
    private readonly string? _spaDevServerUrl;
    private readonly string? _publicOrigin;
    private readonly ILoggerProvider? _logs;
    private readonly string? _webRoot;
    private readonly TimeProvider? _time;
    private readonly Action<IServiceCollection>? _services;

    public BffFactory(
        string authority,
        HttpMessageHandler identityHandler,
        string environment = "Development",
        IWebApiTransport? api = null,
        string? apiBaseAddress = null,
        string? spaDevServerUrl = null,
        string? publicOrigin = null,
        ILoggerProvider? logs = null,
        string? webRoot = null,
        TimeProvider? time = null,
        Action<IServiceCollection>? services = null)
    {
        _authority = authority.TrimEnd('/');
        _identityHandler = identityHandler;
        _environment = environment;
        Settings = string.Equals(environment, "Development", StringComparison.Ordinal)
            ? new Dictionary<string, string>()
            : ProductionSettings.PublicHost();
        _api = api;
        _apiBaseAddress = apiBaseAddress;
        _spaDevServerUrl = spaDevServerUrl;
        _publicOrigin = publicOrigin;
        _logs = logs;
        _webRoot = webRoot;
        _time = time;
        _services = services;
    }

    // Extra configuration applied when the host starts. Outside Development it starts with the
    // production-hosting keys; tests may change or remove entries before the first request.
    public Dictionary<string, string> Settings { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
        builder.UseSetting("Authentication:Authority", _authority);
        builder.UseSetting("Authentication:ClientSecret", AdviserPortalTestSecret.Value);
        if (!string.IsNullOrWhiteSpace(_apiBaseAddress))
        {
            builder.UseSetting("Api:BaseAddress", _apiBaseAddress);
        }

        if (!string.IsNullOrWhiteSpace(_spaDevServerUrl))
        {
            builder.UseSetting("Spa:DevServerUrl", _spaDevServerUrl);
        }

        if (!string.IsNullOrWhiteSpace(_webRoot))
        {
            builder.UseSetting(WebHostDefaults.WebRootKey, _webRoot);
        }

        if (!string.IsNullOrWhiteSpace(_publicOrigin))
        {
            builder.UseSetting("Authentication:PublicOrigin", _publicOrigin);
        }

        if (_logs is not null)
        {
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddTransient<IStartupFilter, TestConnection>();
            services.AddSingleton<IPostConfigureOptions<OpenIdConnectOptions>>(
                new OidcBackchannelPostConfigure(_authority, _identityHandler));
            if (_api is not null)
            {
                services.AddSingleton(_api);
            }

            if (_time is not null)
            {
                services.AddSingleton(_time);
            }

            services.AddTransient<IStartupFilter, KestrelBodyRules>();
            _services?.Invoke(services);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _identityHandler.Dispose();
        }

        base.Dispose(disposing);
    }
}

internal sealed class OidcBackchannelPostConfigure(string authority, HttpMessageHandler handler)
    : IPostConfigureOptions<OpenIdConnectOptions>
{
    public void PostConfigure(string? name, OpenIdConnectOptions options)
    {
        if (!string.IsNullOrEmpty(name) &&
            !string.Equals(name, OpenIdConnectDefaults.AuthenticationScheme, StringComparison.Ordinal))
        {
            return;
        }

        options.Authority = authority;
        options.MetadataAddress = authority + "/.well-known/openid-configuration";
        options.RequireHttpsMetadata = false;
        options.BackchannelHttpHandler = handler;
        options.Backchannel = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = options.BackchannelTimeout,
            MaxResponseContentBufferSize = 1024 * 1024 * 10
        };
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
