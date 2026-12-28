using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-tax-statements R34 to R39 (docs/features/fund-tax-statements.md): the lines of §1.1, character for character, and how a
/// text gets into a file.</summary>
public class InlandRevenueFileLayoutTests
{
    private const string Fund = "North Balanced Fund";

    private static readonly IrdNumber FundNumber = IrdNumber.TryParse("49091850")!;
    private static readonly DateOnly Today = new(2028, 5, 10);
    private static readonly FundTaxYear Year = FundTaxYear.Of([Applied(), AppliedFourthQuarter()]);

    private static UnitHolderParticulars Person(
        string first, DateOnly? born, string[] address, string email, string? number = null, string country = "NZ") =>
        UnitHolderParticulars.From(
            first, email,
            PersonParticulars.Create(first, null, "Example", born, address.Length == 0 ? null : Address.Create(address, country), Today),
            IrdNumber.TryParse(number));

    private static InvestorCertificate Certificate(int account, string reference, UnitHolderParticulars holder) =>
        new(reference, Year.Summaries.Single(summary => summary.AccountId == account), holder);

    private static string[] Fields(string line) => line.TrimEnd('\n').Split(',');

    private static InvestorCertificate Bo(UnitHolderParticulars? holder = null) => Certificate(
        B, "J8N3R5TWD-2028", holder ?? Person("Bo", new DateOnly(1987, 7, 22), ["12 Sample Road", "Tauranga 3110"], "bo@example.test", "49098576"));

    private static string Certificates(params InvestorCertificate[] certificates) =>
        InlandRevenueFileLayout.InvestorCertificates(Fund, FundNumber, Year.To, certificates);

    /// <summary>R35: the return of quarter 4.</summary>
    [Test]
    public void ThePeriodicReturn_OfTheExample()
    {
        var incomes = IncomesOfTheFourthQuarter();
        var figures = QuarterReturnFigures.From(
            AppliedFourthQuarter(), incomes, [.. incomes.Select(income => FundAttribution.From(income, UnitsAfterTheThirdQuarter, RunId, At))],
            840_102.36m);

        var line = InlandRevenueFileLayout.PeriodicReturn(Fund, FundNumber, figures);

        line.ShouldBe(
            "IR852,0003,North Balanced Fund,049091850,20280331,840102.36,10513.42,2513.42,8000.00,0.00,8000.00,0.00,0.00,0.00,0.00,8000.00,0.00,0.00,0.00,0.00,8000.00,0.00,800.12,0.00,1200.58,0.00,0.00,0.00,5999.30,0.00,389.90,0.00,389.90,875.98,0.00,539.99,0.00\n");
        Fields(line).Length.ShouldBe(37);
    }

    /// <summary>R36.</summary>
    [Test]
    public void TheAnnualReconciliation_OfTheExample()
    {
        var line = InlandRevenueFileLayout.AnnualReconciliation(Fund, FundNumber, Year);

        line.ShouldBe(
            "IR853,0004,North Balanced Fund,049091850,20280331,5,12500.00,2025.62,510.43,915.00,-9.87,170.00,2006.12,140.01,0.00,158.01,0.00,0.00\n");
        Fields(line).Length.ShouldBe(18);
    }

    /// <summary>R37: B, a company with no number, and one who left, in the order of their references.</summary>
    [Test]
    public void TheCertificates_OfTheExample()
    {
        var delta = UnitHolderParticulars.From(
            "D", "accounts@delta.example.test",
            new PartyParticulars(
                null,
                EntityParticulars.Create(
                    "Delta Example Limited", null, null, null, null, Address.Create(["4 Sample Quay", "Wellington 6011"], "NZ"), null, null, null, Today),
                null),
            null);

        var file = Certificates(
            Certificate(E, "P5TWD8N3R-2028", Person("Eli", new DateOnly(1968, 1, 21), ["15 Sample Street", "Nelson 7010"], "eli@example.test")),
            Certificate(D, "M2Q9XTB4K-2028", delta),
            Bo());

        file.ShouldBe(
            "PIEC,IR854,0005,North Balanced Fund,049091850,20280331,Bo Example,049098576,J8N3R5TWD-2028,28.00,Y,2915.38,570.08,150.16,915.00,-9.87,170.00,0.00,0.00,0.00,0.00,0.00,0.00,19870722,12 Sample Road Tauranga 3110,NZ,bo@example.test,,0,0.00\n" +
            "PIEC,IR854,0005,North Balanced Fund,049091850,20280331,Delta Example Limited,000000000,M2Q9XTB4K-2028,0.00,N,1166.12,0.00,0.00,0.00,0.00,0.00,1166.12,140.01,0.00,88.01,0.00,0.00,,4 Sample Quay Wellington 6011,NZ,accounts@delta.example.test,,0,0.00\n" +
            "PIEC,IR854,0005,North Balanced Fund,049091850,20280331,Eli Example,000000000,P5TWD8N3R-2028,0.00,N,840.00,0.00,0.00,0.00,0.00,0.00,840.00,0.00,0.00,70.00,0.00,0.00,19680121,15 Sample Street Nelson 7010,NZ,eli@example.test,,0,0.00\n");
        file.TrimEnd('\n').Split('\n').ShouldAllBe(line => Fields(line).Length == 30);
        file.ShouldAllBe(character => char.IsAscii(character));
    }

    /// <summary>R37: a year that is not taxed at a lower rate, and a net tax below 0.</summary>
    [Test]
    public void ANumberBelowZero_HasALeadingMinus()
    {
        var fields = Fields(Certificates(Certificate(C, "C-2028", Person("Cy", null, [], "cy@example.test"))));

        fields[9..17].ShouldBe(["10.50", "N", "1749.58", "315.75", "-132.04", "0.00", "0.00", "0.00"]);
    }

    /// <summary>R12, R37: what a record with nothing on it gives, and where the holder lives otherwise.</summary>
    [Test]
    public void WhatIsMissing_IsLeftOut_OrStoodInFor()
    {
        var fields = Fields(Certificates(Bo(UnitHolderParticulars.From("Bo", "bo@example.test", null, null))));

        (fields[6], fields[7], fields[23], fields[24], fields[25]).ShouldBe(("Bo", "000000000", "", "Not held", "NZ"));
        Fields(Certificates(Bo(Person("Bo", null, ["1 Example Street"], "bo@example.test", country: "AU"))))[25].ShouldBe("AU");
    }

    /// <summary>R37: an address that the layout does not take is left out, not changed into another one.</summary>
    [TestCase("bo@example.test", "bo@example.test")]
    [TestCase("b.o+tax'1@example.test", "b.o+tax'1@example.test")]
    [TestCase("bo,x@example.test", "")]
    [TestCase("b\u014d@example.test", "")]
    [TestCase("bo x@example.test", "")]
    public void AnEmailAddress_IsWrittenAsItIs_OrNotAtAll(string email, string written) =>
        Fields(Certificates(Bo(Person("Bo", null, ["1 Example Street"], email))))[26].ShouldBe(written);

    /// <summary>R38.</summary>
    [TestCase("T\u0101ne \u014cAkau", 74, "Tane OAkau")]
    [TestCase("Ren\u00e9e Fran\u00e7ois", 74, "Renee Francois")]
    [TestCase("Example, Bo [Trustee] \"B\" ~ C\\D", 74, "Example Bo Trustee B C D")]
    [TestCase("  O'Neil & Co. (NZ)  Ltd | #1  ", 74, "O'Neil & Co. (NZ) Ltd | #1")]
    [TestCase("\u5f20\u4f1f", 74, "Not held")]
    [TestCase("", 74, "Not held")]
    [TestCase("One\r\nTwo\tThree", 74, "One Two Three")]
    [TestCase("Alpha Beta Gamma", 11, "Alpha Beta")]
    [TestCase("Alpha Beta Gamma", 12, "Alpha Beta G")]
    public void AText_IsCleaned(string text, int size, string cleaned) => InlandRevenueFileLayout.Clean(text, size).ShouldBe(cleaned);

    /// <summary>R34, R37: a name is cut to 74 characters and an address to 255.</summary>
    [Test]
    public void ALongText_IsCutToItsSize()
    {
        var name = new string('n', 90);
        var line = new string('a', 100);

        var fields = Fields(Certificates(Bo(Person(name, null, [line, line, line], "bo@example.test"))));

        (fields[6].Length, fields[24].Length).ShouldBe((74, 255));
        Fields(InlandRevenueFileLayout.AnnualReconciliation(name, FundNumber, Year))[2].Length.ShouldBe(74);
    }

    [TestCase(InlandRevenueFileKind.PeriodicReturn, "NBF", "IR852-NBF-20280331.csv")]
    [TestCase(InlandRevenueFileKind.AnnualReconciliation, "N.B/F-1", "IR853-NBF1-20280331.csv")]
    [TestCase(InlandRevenueFileKind.InvestorCertificates, "nbf", "IR854-nbf-20280331.csv")]
    public void AFile_IsNamedByItsReturn_TheSymbol_AndThePeriod(InlandRevenueFileKind kind, string symbol, string name) =>
        InlandRevenueFileLayout.FileName(kind, symbol, new DateOnly(2028, 3, 31)).ShouldBe(name);

    private static InlandRevenueFile Record(
        InlandRevenueFileKind kind = InlandRevenueFileKind.InvestorCertificates, int? quarterId = null, int lines = 5, int missing = 2, int hash = 32) =>
        InlandRevenueFile.Record(7, 3, kind, 2028, quarterId, Year.To, lines, missing, new byte[hash], 41, "Tess Admin", At);

    /// <summary>R39.</summary>
    [Test]
    public void TheRecordOfAFile_SaysWhatWasMade_AndByWhom()
    {
        var record = Record();

        record.PublicId.ShouldNotBe(Guid.Empty);
        (record.TenantId, record.ManagedFundId, record.Kind, record.TaxYear, record.FundTaxQuarterId, record.PeriodEnd)
            .ShouldBe((7, 3, InlandRevenueFileKind.InvestorCertificates, 2028, null, Year.To));
        (record.Lines, record.InvestorNumbersMissing, record.MadeByUserId, record.MadeByName, record.MadeAt).ShouldBe((5, 2, 41, "Tess Admin", At));
        Record(InlandRevenueFileKind.PeriodicReturn, quarterId: 9, lines: 1, missing: 0).FundTaxQuarterId.ShouldBe(9);
    }

    [Test]
    public void ARecordThatDoesNotFitItsFile_IsRefused()
    {
        Should.Throw<DomainException>(() => Record(quarterId: 9));
        Should.Throw<DomainException>(() => Record(InlandRevenueFileKind.PeriodicReturn));
        Should.Throw<DomainException>(() => Record(lines: 0, missing: 0));
        Should.Throw<DomainException>(() => Record(missing: 6));
        Should.Throw<DomainException>(() => Record(hash: 31));
    }
}
