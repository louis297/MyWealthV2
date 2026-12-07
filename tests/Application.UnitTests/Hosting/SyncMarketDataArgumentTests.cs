using MyWealthV2.Infrastructure.MarketData;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Hosting;

// market-data-on-demand R9: worker runs the market data sync only when its first argument is exactly --sync-market-data.
public class SyncMarketDataArgumentTests
{
    [Test]
    public void FirstArgument_IsDetected()
    {
        MarketDataSyncCommand.IsRequested(["--sync-market-data"]).ShouldBeTrue();
        MarketDataSyncCommand.IsRequested(["--sync-market-data", "--urls", "http://localhost:5000"]).ShouldBeTrue();
    }

    [TestCase]
    [TestCase("--healthcheck")]
    [TestCase("--seed-rich")]
    [TestCase("--urls", "--sync-market-data")]
    [TestCase("--SYNC-MARKET-DATA")]
    [TestCase("--sync-market-data=true")]
    [TestCase("sync-market-data")]
    public void AnythingElse_IsNotDetected(params string[] args)
    {
        MarketDataSyncCommand.IsRequested(args).ShouldBeFalse();
    }
}
