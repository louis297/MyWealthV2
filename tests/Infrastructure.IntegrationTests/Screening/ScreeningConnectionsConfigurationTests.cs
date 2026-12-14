using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Infrastructure.Screening;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.Screening;

/// <summary>Due-diligence-screening R5: screening connections in configuration, checked before the host listens.</summary>
public class ScreeningConnectionsConfigurationTests
{
    private const string Key = "test-party-api-key-0123456789abcdef";

    [TestCase(ScreeningConnectionHost.WebApi)]
    [TestCase(ScreeningConnectionHost.Worker)]
    public void NoConnections_IsValid_AndRegistersNone(ScreeningConnectionHost host)
    {
        var builder = TestHost.CreateBuilder();

        builder.AddScreeningConnections(host);

        using var built = builder.Build();
        built.Services.GetRequiredService<IScreeningConnections>().All.ShouldBeEmpty();
    }

    [Test]
    public void WebApi_NeedsTheAdapterAndTheCountry_AndListsThem()
    {
        var builder = Builder(WebApi("simulator"));

        builder.AddScreeningConnections(ScreeningConnectionHost.WebApi);

        using var host = builder.Build();
        var connections = host.Services.GetRequiredService<IScreeningConnections>();
        connections.All.ShouldBe([new ScreeningConnectionInfo("simulator", "Simulator", "NZ")]);
        connections.Find("simulator").ShouldBe(new ScreeningConnectionInfo("simulator", "Simulator", "NZ"));
        connections.IsConfigured("simulator").ShouldBeTrue();
        connections.IsConfigured("other").ShouldBeFalse();
        connections.IsConfigured(null).ShouldBeFalse();
        connections.Find(null).ShouldBeNull();
    }

    [Test]
    public void Worker_ReadsUrlKeyAndDefaults()
    {
        var builder = Builder(Worker("simulator"));

        builder.AddScreeningConnections(ScreeningConnectionHost.Worker);

        using var host = builder.Build();
        var settings = host.Services.GetRequiredService<ConfiguredScreeningConnections>().Settings.ShouldHaveSingleItem();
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

        values["ScreeningConnections:alpha:TimeoutSeconds"] = "60";
        values["ScreeningConnections:alpha:PollMinutes"] = "15";
        var builder = Builder(values);

        builder.AddScreeningConnections(ScreeningConnectionHost.Worker);

        using var host = builder.Build();
        host.Services.GetRequiredService<IScreeningConnections>().All.Select(entry => entry.Name).ShouldBe(["alpha", "zeta"]);
        var alpha = host.Services.GetRequiredService<ConfiguredScreeningConnections>().Settings.Single(entry => entry.Name == "alpha");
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

        Should.Throw<InvalidOperationException>(() => builder.AddScreeningConnections(ScreeningConnectionHost.WebApi))
            .Message.ShouldContain("ScreeningConnections");
    }

    [TestCase(ScreeningConnectionHost.WebApi)]
    [TestCase(ScreeningConnectionHost.Worker)]
    public void UnknownOrMissingAdapter_StopsTheHost(ScreeningConnectionHost host)
    {
        var unknown = Worker("simulator");
        unknown["ScreeningConnections:simulator:Adapter"] = "RealProvider";
        var missing = Worker("simulator");
        missing.Remove("ScreeningConnections:simulator:Adapter");

        Should.Throw<InvalidOperationException>(() => Builder(unknown).AddScreeningConnections(host))
            .Message.ShouldContain("Adapter");
        Should.Throw<InvalidOperationException>(() => Builder(missing).AddScreeningConnections(host))
            .Message.ShouldContain("Adapter");
    }

    [TestCase(ScreeningConnectionHost.WebApi, null)]
    [TestCase(ScreeningConnectionHost.WebApi, "XX")]
    [TestCase(ScreeningConnectionHost.WebApi, "nz")]
    [TestCase(ScreeningConnectionHost.Worker, null)]
    [TestCase(ScreeningConnectionHost.Worker, "NZL")]
    public void MissingOrUnknownCountry_StopsTheHost(ScreeningConnectionHost host, string? country)
    {
        var values = Worker("simulator");
        values["ScreeningConnections:simulator:Country"] = country;

        Should.Throw<InvalidOperationException>(() => Builder(values).AddScreeningConnections(host))
            .Message.ShouldContain("Country");
    }

    [TestCase("BaseUrl")]
    [TestCase("ApiKey")]
    public void Worker_MissingUrlOrKey_StopsTheHost(string setting)
    {
        var values = Worker("simulator");
        values.Remove($"ScreeningConnections:simulator:{setting}");

        Should.Throw<InvalidOperationException>(() => Builder(values).AddScreeningConnections(ScreeningConnectionHost.Worker))
            .Message.ShouldContain(setting);
    }

    [Test]
    public void WebApi_DoesNotNeedUrlOrKey_AndKeepsNone()
    {
        var builder = Builder(WebApi("simulator"));

        builder.AddScreeningConnections(ScreeningConnectionHost.WebApi);

        using var host = builder.Build();
        var settings = host.Services.GetRequiredService<ConfiguredScreeningConnections>().Settings.ShouldHaveSingleItem();
        settings.BaseUrl.ShouldBeNull();
        settings.ApiKey.ShouldBeNull();
    }

    [TestCase("0")]
    [TestCase("61")]
    [TestCase("ten")]
    public void Worker_TimeoutOutsideItsRange_StopsTheHost(string value)
    {
        var values = Worker("simulator");
        values["ScreeningConnections:simulator:TimeoutSeconds"] = value;

        Should.Throw<InvalidOperationException>(() => Builder(values).AddScreeningConnections(ScreeningConnectionHost.Worker))
            .Message.ShouldContain("TimeoutSeconds");
    }

    [TestCase("0")]
    [TestCase("7")]
    [TestCase("90")]
    [TestCase("one")]
    public void Worker_PollMinutesOutsideItsValues_StopsTheHost(string value)
    {
        var values = Worker("simulator");
        values["ScreeningConnections:simulator:PollMinutes"] = value;

        Should.Throw<InvalidOperationException>(() => Builder(values).AddScreeningConnections(ScreeningConnectionHost.Worker))
            .Message.ShouldContain("PollMinutes");
    }

    [Test]
    public void Worker_BaseUrlThatIsNotAbsoluteHttp_StopsTheHost()
    {
        var values = Worker("simulator");
        values["ScreeningConnections:simulator:BaseUrl"] = "simulator:8082";

        Should.Throw<InvalidOperationException>(() => Builder(values).AddScreeningConnections(ScreeningConnectionHost.Worker))
            .Message.ShouldContain("BaseUrl");
    }

    private static Dictionary<string, string?> WebApi(string name) => new()
    {
        [$"ScreeningConnections:{name}:Adapter"] = "Simulator",
        [$"ScreeningConnections:{name}:Country"] = "NZ"
    };

    private static Dictionary<string, string?> Worker(string name) => new(WebApi(name))
    {
        [$"ScreeningConnections:{name}:BaseUrl"] = "http://simulator:8082",
        [$"ScreeningConnections:{name}:ApiKey"] = Key
    };

    private static HostApplicationBuilder Builder(Dictionary<string, string?> values)
    {
        var builder = TestHost.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(values);
        return builder;
    }
}
