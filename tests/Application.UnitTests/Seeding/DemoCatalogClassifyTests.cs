using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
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

    // R5: exactly what a seed wrote before this slice → the row of 2026 added, the row of 2027 unchanged.
    [Test]
    public void AsAnEarlierSeedWroteIt_GetsTheRowOf2026()
    {
        var instrument = NewInstrument("AAPL", "USD");
        instrument.SetTaxAttributes("US", [new FifTreatmentInput(2027, FifTreatment.Attributing, null)], LatestTaxYear);
        var row2027 = instrument.FifTreatments.Single();
        row2027.CreatedBy = "earlier seed";

        var outcome = Classify(instrument, "US", FifTreatment.Attributing, null, null);

        outcome.ShouldBe(DemoClassification.TaxYear2026Added);
        Describe(instrument).ShouldBe("US|2026 Attributing |2027 Attributing ");
        instrument.FifTreatments.Single(row => row.TaxYear == 2027).ShouldBeSameAs(row2027);
        row2027.CreatedBy.ShouldBe("earlier seed");
        instrument.FifTreatments.Single(row => row.TaxYear == 2026).CreatedBy.ShouldBe("system");
    }

    // R5, R2: an ASX instrument as an earlier seed wrote it keeps its assumed note on 2027 and gets the checked note on 2026.
    [Test]
    public void AsxAsAnEarlierSeedWroteIt_GetsTheCheckedRowOf2026()
    {
        var instrument = NewInstrument("BHP", "AUD");
        instrument.SetTaxAttributes("AU", [new FifTreatmentInput(2027, FifTreatment.ExemptAsxListed, AssumedNote)], LatestTaxYear);

        var outcome = Classify(instrument, "AU", FifTreatment.ExemptAsxListed, CheckedNote, AssumedNote);

        outcome.ShouldBe(DemoClassification.TaxYear2026Added);
        Describe(instrument).ShouldBe($"AU|2026 ExemptAsxListed {CheckedNote}|2027 ExemptAsxListed {AssumedNote}");
    }

    // R6: anything R4 and R5 do not describe is left unchanged; a person made that statement.
    [TestCase("US", null, FifTreatment.Attributing, "US", TestName = "A country and no row")]
    [TestCase("GB", 2027, FifTreatment.Attributing, "GB|2027 Attributing ", TestName = "Another country")]
    [TestCase("US", 2027, FifTreatment.AttributingNoFdr, "US|2027 AttributingNoFdr ", TestName = "Another treatment")]
    [TestCase("US", 2026, FifTreatment.Attributing, "US|2026 Attributing ", TestName = "A row of another year")]
    public void AnyOtherStatement_IsLeftUnchanged(string country, int? taxYear, FifTreatment treatment, string expected)
    {
        var instrument = NewInstrument("AAPL", "USD");
        instrument.SetTaxAttributes(
            country, taxYear is int year ? [new FifTreatmentInput(year, treatment, null)] : [], LatestTaxYear);

        Classify(instrument, "US", FifTreatment.Attributing, null, null).ShouldBe(DemoClassification.AlreadyClassified);

        Describe(instrument).ShouldBe(expected);
    }

    // R6: a note a person wrote on the row of 2027 is not the note of R2.
    [Test]
    public void AnotherNote_IsLeftUnchanged()
    {
        var instrument = NewInstrument("BHP", "AUD");
        instrument.SetTaxAttributes("AU", [new FifTreatmentInput(2027, FifTreatment.ExemptAsxListed, "Checked by me.")], LatestTaxYear);

        Classify(instrument, "AU", FifTreatment.ExemptAsxListed, CheckedNote, AssumedNote).ShouldBe(DemoClassification.AlreadyClassified);

        Describe(instrument).ShouldBe("AU|2027 ExemptAsxListed Checked by me.");
    }

    // R6: a note on a row where the seed writes none.
    [Test]
    public void ANoteWhereTheSeedWritesNone_IsLeftUnchanged()
    {
        var instrument = NewInstrument("AAPL", "USD");
        instrument.SetTaxAttributes("US", [new FifTreatmentInput(2027, FifTreatment.Attributing, "by hand")], LatestTaxYear);

        Classify(instrument, "US", FifTreatment.Attributing, null, null).ShouldBe(DemoClassification.AlreadyClassified);

        Describe(instrument).ShouldBe("US|2027 Attributing by hand");
    }

    // R6: two or more rows, such as the workaround of the known issue or a row of 2028.
    [TestCase(2026, TestName = "The row of 2026 added by hand")]
    [TestCase(2028, TestName = "A row of 2028")]
    public void TwoRows_AreLeftUnchanged(int otherYear)
    {
        var instrument = NewInstrument("AAPL", "USD");
        instrument.SetTaxAttributes(
            "US",
            [new FifTreatmentInput(2027, FifTreatment.Attributing, null), new FifTreatmentInput(otherYear, FifTreatment.AttributingNoFdr, null)],
            2028);
        var before = Describe(instrument);

        Classify(instrument, "US", FifTreatment.Attributing, null, null).ShouldBe(DemoClassification.AlreadyClassified);

        Describe(instrument).ShouldBe(before);
    }

    // R7: a second call on the result of R4 or R5 changes nothing.
    [Test]
    public void SecondCall_ChangesNothing()
    {
        var created = NewInstrument("AAPL", "USD");
        Classify(created, "US", FifTreatment.Attributing, null, null);
        var completed = NewInstrument("BHP", "AUD");
        completed.SetTaxAttributes("AU", [new FifTreatmentInput(2027, FifTreatment.ExemptAsxListed, AssumedNote)], LatestTaxYear);
        Classify(completed, "AU", FifTreatment.ExemptAsxListed, CheckedNote, AssumedNote);
        var before = (Describe(created), Describe(completed));

        Classify(created, "US", FifTreatment.Attributing, null, null).ShouldBe(DemoClassification.AlreadyClassified);
        Classify(completed, "AU", FifTreatment.ExemptAsxListed, CheckedNote, AssumedNote).ShouldBe(DemoClassification.AlreadyClassified);

        (Describe(created), Describe(completed)).ShouldBe(before);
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
