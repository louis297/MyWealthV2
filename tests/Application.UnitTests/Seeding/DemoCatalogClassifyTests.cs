using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Seeding;

// demo-catalog-tax-years R1 to R8: the choice a seed makes on one instrument of its list, on an Instrument in memory.
public class DemoCatalogClassifyTests
{
    private const int LatestTaxYear = 2027;

    private const string CheckedNote =
        "Checked on 2026-11-27 in Inland Revenue's FIF Australian listed share exemption tool: exempt for 1 April 2025 to 31 March 2026.";

    private const string AssumedNote =
        "Assumed from tax year 2026: on 2026-11-27 Inland Revenue's FIF Australian listed share exemption tool showed the exemption for 1 April 2025 to 31 March 2026 only.";

    // R4: an instrument with no tax attribute gets the country and the rows of tax years 2026 and 2027.
    [Test]
    public void NoTaxAttribute_GetsTheCountryAndBothRows()
    {
        var instrument = NewInstrument("AAPL", "USD");

        var outcome = Classify(instrument, "US", FifTreatment.Attributing, null, null);

        outcome.ShouldBe(DemoClassification.Classified);
        Describe(instrument).ShouldBe("US|2026 Attributing |2027 Attributing ");
        instrument.FifTreatments.ShouldAllBe(row => row.CreatedBy == "system");
    }

    // R1, R2, §5.1: every catalog instrument gets both rows with its treatment; only the three ASX ones have notes.
    [Test]
    public void EveryCatalogInstrument_GetsTheRowsOfSection51()
    {
        foreach (var item in DemoCatalog.Instruments)
        {
            var instrument = NewInstrument(item.Symbol, item.QuoteCurrency);

            var outcome = DemoCatalog.Classify(
                instrument, item.IssuerCountry, item.Treatment, item.FirstYearNote, item.Note, LatestTaxYear, "system");

            outcome.ShouldBe(DemoClassification.Classified, item.Symbol);
            var asx = item.Symbol is "BHP" or "CBA" or "WOW";
            Describe(instrument).ShouldBe(
                $"{item.IssuerCountry}|2026 {item.Treatment} {(asx ? CheckedNote : "")}|2027 {item.Treatment} {(asx ? AssumedNote : "")}",
                item.Symbol);
        }
    }

    // R1: the simulated instruments of the seed base get both rows too.
    [Test]
    public void EverySimulatedInstrument_GetsBothRows()
    {
        foreach (var item in SeedBase.SimulatedInstruments)
        {
            var instrument = NewInstrument(item.Symbol, item.QuoteCurrency);

            DemoCatalog.Classify(instrument, item.IssuerCountry, item.Treatment, null, null, LatestTaxYear, "system")
                .ShouldBe(DemoClassification.Classified, item.Symbol);

            Describe(instrument).ShouldBe($"{item.IssuerCountry}|2026 {item.Treatment} |2027 {item.Treatment} ", item.Symbol);
        }
    }

    private static DemoClassification Classify(
        Instrument instrument, string country, FifTreatment treatment, string? firstYearNote, string? note) =>
        DemoCatalog.Classify(instrument, country, treatment, firstYearNote, note, LatestTaxYear, "system");

    private static Instrument NewInstrument(string symbol, string quoteCurrency) =>
        Instrument.Create(1, symbol, symbol + " name", Currency.Create(quoteCurrency, quoteCurrency, 2));

    /// <summary>The country, then one "year treatment note" per row, sorted by tax year.</summary>
    private static string Describe(Instrument instrument) =>
        string.Join("|", new[] { instrument.IssuerCountry ?? "" }
            .Concat(instrument.FifTreatments.OrderBy(row => row.TaxYear).Select(row => $"{row.TaxYear} {row.Treatment} {row.Note}")));
}
