using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Infrastructure.IdentityChecks;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.IdentityChecks;

/// <summary>Due-diligence-identity-checks R5: identity check connections in configuration, checked before the host listens.</summary>
public class IdentityCheckConnectionsConfigurationTests
{
    private const string Key = "test-party-api-key-0123456789abcdef";

    [TestCase(IdentityCheckConnectionHost.WebApi)]
    [TestCase(IdentityCheckConnectionHost.Worker)]
    public void NoConnections_IsValid_AndRegistersNone(IdentityCheckConnectionHost host)
    {
        var builder = TestHost.CreateBuilder();

        builder.AddIdentityCheckConnections(host);

        using var built = builder.Build();
        built.Services.GetRequiredService<IIdentityCheckConnections>().All.ShouldBeEmpty();
    }

    [Test]
    public void WebApi_NeedsTheAdapterAndTheCountry_AndListsThem()
    {
        var builder = Builder(WebApi("simulator"));

        builder.AddIdentityCheckConnections(IdentityCheckConnectionHost.WebApi);

        using var host = builder.Build();
        var connections = host.Services.GetRequiredService<IIdentityCheckConnections>();
        connections.All.ShouldBe([new IdentityCheckConnectionInfo("simulator", "Simulator", "NZ")]);
        connections.Find("simulator").ShouldBe(new IdentityCheckConnectionInfo("simulator", "Simulator", "NZ"));
        connections.IsConfigured("simulator").ShouldBeTrue();
        connections.IsConfigured("other").ShouldBeFalse();
        connections.IsConfigured(null).ShouldBeFalse();
        connections.Find(null).ShouldBeNull();
    }

    [Test]
    public void Worker_ReadsUrlKeyAndDefaults()
    {
        var builder = Builder(Worker("simulator"));

        builder.AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker);

        using var host = builder.Build();
        var settings = host.Services.GetRequiredService<ConfiguredIdentityCheckConnections>().Settings.ShouldHaveSingleItem();
        settings.Name.ShouldBe("simulator");
        settings.Adapter.ShouldBe("Simulator");
        settings.Country.ShouldBe("NZ");
        settings.BaseUrl.ShouldBe(new Uri("http://simulator:8082"));
        settings.ApiKey.ShouldBe(Key);
        settings.TimeoutSeconds.ShouldBe(10);
        settings.PollMinutes.ShouldBe(1);
    }

    [Test]
    public void Worker_ReadsTimeoutAndPollMinutes_AndSortsByName()
    {
        var values = Worker("zeta");
        foreach (var (key, value) in Worker("alpha"))
        {
            values[key] = value;
        }

        values["IdentityCheckConnections:alpha:TimeoutSeconds"] = "60";
        values["IdentityCheckConnections:alpha:PollMinutes"] = "15";
        var builder = Builder(values);

        builder.AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker);

        using var host = builder.Build();
        host.Services.GetRequiredService<IIdentityCheckConnections>().All.Select(entry => entry.Name).ShouldBe(["alpha", "zeta"]);
        var alpha = host.Services.GetRequiredService<ConfiguredIdentityCheckConnections>().Settings.Single(entry => entry.Name == "alpha");
        alpha.TimeoutSeconds.ShouldBe(60);
        alpha.PollMinutes.ShouldBe(15);
    }

    [TestCase("Simulator")]
    [TestCase("1provider")]
    [TestCase("-provider")]
    [TestCase("provider_one")]
    [TestCase("providernameprovidernameprovidernameprovidername123")]
    public void BadName_StopsTheHost(string name)
    {
        var builder = Builder(WebApi(name));

        Should.Throw<InvalidOperationException>(() => builder.AddIdentityCheckConnections(IdentityCheckConnectionHost.WebApi))
            .Message.ShouldContain("IdentityCheckConnections");
    }

    [TestCase(IdentityCheckConnectionHost.WebApi)]
    [TestCase(IdentityCheckConnectionHost.Worker)]
    public void UnknownOrMissingAdapter_StopsTheHost(IdentityCheckConnectionHost host)
    {
        var unknown = Worker("simulator");
        unknown["IdentityCheckConnections:simulator:Adapter"] = "RealProvider";
        var missing = Worker("simulator");
        missing.Remove("IdentityCheckConnections:simulator:Adapter");

        Should.Throw<InvalidOperationException>(() => Builder(unknown).AddIdentityCheckConnections(host))
            .Message.ShouldContain("Adapter");
        Should.Throw<InvalidOperationException>(() => Builder(missing).AddIdentityCheckConnections(host))
            .Message.ShouldContain("Adapter");
    }

    [TestCase(IdentityCheckConnectionHost.WebApi, null)]
    [TestCase(IdentityCheckConnectionHost.WebApi, "XX")]
    [TestCase(IdentityCheckConnectionHost.WebApi, "nz")]
    [TestCase(IdentityCheckConnectionHost.Worker, null)]
    [TestCase(IdentityCheckConnectionHost.Worker, "NZL")]
    public void MissingOrUnknownCountry_StopsTheHost(IdentityCheckConnectionHost host, string? country)
    {
        var values = Worker("simulator");
        values["IdentityCheckConnections:simulator:Country"] = country;

        Should.Throw<InvalidOperationException>(() => Builder(values).AddIdentityCheckConnections(host))
            .Message.ShouldContain("Country");
    }

    [TestCase("BaseUrl")]
    [TestCase("ApiKey")]
    public void Worker_MissingUrlOrKey_StopsTheHost(string setting)
    {
        var values = Worker("simulator");
        values.Remove($"IdentityCheckConnections:simulator:{setting}");

        Should.Throw<InvalidOperationException>(() => Builder(values).AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker))
            .Message.ShouldContain(setting);
    }

    [Test]
    public void WebApi_DoesNotNeedUrlOrKey_AndKeepsNone()
    {
        var builder = Builder(WebApi("simulator"));

        builder.AddIdentityCheckConnections(IdentityCheckConnectionHost.WebApi);

        using var host = builder.Build();
        var settings = host.Services.GetRequiredService<ConfiguredIdentityCheckConnections>().Settings.ShouldHaveSingleItem();
        settings.BaseUrl.ShouldBeNull();
        settings.ApiKey.ShouldBeNull();
    }

    [TestCase("0")]
    [TestCase("61")]
    [TestCase("ten")]
    public void Worker_TimeoutOutsideItsRange_StopsTheHost(string value)
    {
        var values = Worker("simulator");
        values["IdentityCheckConnections:simulator:TimeoutSeconds"] = value;

        Should.Throw<InvalidOperationException>(() => Builder(values).AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker))
            .Message.ShouldContain("TimeoutSeconds");
    }

    [TestCase("0")]
    [TestCase("7")]
    [TestCase("90")]
    [TestCase("one")]
    public void Worker_PollMinutesOutsideItsValues_StopsTheHost(string value)
    {
        var values = Worker("simulator");
        values["IdentityCheckConnections:simulator:PollMinutes"] = value;

        Should.Throw<InvalidOperationException>(() => Builder(values).AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker))
            .Message.ShouldContain("PollMinutes");
    }

    [Test]
    public void Worker_BaseUrlThatIsNotAbsoluteHttp_StopsTheHost()
    {
        var values = Worker("simulator");
        values["IdentityCheckConnections:simulator:BaseUrl"] = "simulator:8082";

        Should.Throw<InvalidOperationException>(() => Builder(values).AddIdentityCheckConnections(IdentityCheckConnectionHost.Worker))
            .Message.ShouldContain("BaseUrl");
    }

    private static Dictionary<string, string?> WebApi(string name) => new()
    {
        [$"IdentityCheckConnections:{name}:Adapter"] = "Simulator",
        [$"IdentityCheckConnections:{name}:Country"] = "NZ"
    };

    private static Dictionary<string, string?> Worker(string name) => new(WebApi(name))
    {
        [$"IdentityCheckConnections:{name}:BaseUrl"] = "http://simulator:8082",
        [$"IdentityCheckConnections:{name}:ApiKey"] = Key
    };

    private static HostApplicationBuilder Builder(Dictionary<string, string?> values)
    {
        var builder = TestHost.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(values);
        return builder;
    }
}
