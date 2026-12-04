using MyWealthV2.Infrastructure.Data;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-seed-outside-development R11, §5.1: each instrument of the demo catalog has an opening price, the value TestSeed
// writes for it on 2026-01-01. The demo catalog is its one definition.
public class DemoCatalogOpeningPriceTests
{
    private static readonly Dictionary<string, decimal> Expected = new(StringComparer.Ordinal)
    {
        ["VTI"] = 250.00m,
        ["AAPL"] = 180.00m,
        ["MSFT"] = 400.00m,
        ["AIA"] = 8.50m,
        ["FPH"] = 30.00m,
        ["MEL"] = 5.50m,
        ["BHP"] = 45.00m,
        ["CBA"] = 130.00m,
        ["WOW"] = 35.00m,
        ["SAP"] = 180.00m,
        ["AIR"] = 150.00m,
        ["OR"] = 400.00m,
        ["SHEL"] = 28.00m,
        ["HSBA"] = 7.00m,
        ["ULVR"] = 45.00m,
        ["7203"] = 3000m,
        ["6758"] = 13000m,
        ["9984"] = 8000m
    };

    [Test]
    public void EveryCatalogInstrument_HasTheOpeningPriceOfSection51()
    {
        DemoCatalog.Instruments.Select(instrument => instrument.Symbol).ShouldBe(Expected.Keys, ignoreOrder: true);
        foreach (var instrument in DemoCatalog.Instruments)
        {
            instrument.OpeningPrice.ShouldBe(Expected[instrument.Symbol], instrument.Symbol);
        }
    }
}
