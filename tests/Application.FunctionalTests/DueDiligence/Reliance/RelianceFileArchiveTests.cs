using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.RelianceFileTests;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R27, R28: the reliance file with the copies, as an archive. Not parallel: it changes the
/// files in the folder of the document store, as the archive of a due diligence file does.</summary>
public class RelianceFileArchiveTests : TestBase
{
    private static readonly byte[] Pdf = "%PDF-1.7\n%evidence\n"u8.ToArray();

    /// <summary>An approved Customer whose passport, which the approval rests on, has a JPEG and a PDF copy, and a bill
    /// with a copy that no verification rests on; and an outward arrangement.</summary>
    private static async Task<(NominatedBankAccounts.NominatedWorld World, Guid Document, Guid Jpeg, Guid Pdf, Guid Outward)> WorldAsync()
    {
        var (world, party, outward) = await ApprovedWithOutwardAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var document = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(token, customer))[0].GetProperty("id").GetGuid();
        var jpeg = await EvidenceHttp.AddCopyAsync(token, customer, document, EvidenceHttp.Jpeg);
        var pdf = await EvidenceHttp.AddCopyAsync(token, customer, document, Pdf);
        var bill = await EvidenceHttp.AddDocumentAsync(token, customer, party, EnhancedHttp.Supporting("UtilityDocument"));
        await EvidenceHttp.AddCopyAsync(token, customer, bill, EvidenceHttp.Jpeg);
        return (world, document, jpeg, pdf, outward);
    }

    private static string StoreRoot() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<IOptions<IdentityDocumentStorageOptions>>().Value.StorageRoot!;

    private static string StoredPath(Tenant tenant, Guid file) =>
        System.IO.Path.Combine(StoreRoot(), tenant.PublicId.ToString("D"), file.ToString("D"));

    private static async Task<List<(DocumentReadKind Kind, int ReadBy)>> CopyReadsAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerId);
        return (await db.DocumentReads.IgnoreQueryFilters().Where(read => read.TenantId == customer.TenantId).ToListAsync())
            .Where(read => read.Kind == DocumentReadKind.Copy)
            .Select(read => (read.Kind, read.ReadByUserId)).ToList();
    }

    private static Dictionary<string, byte[]> Entries(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        return archive.Entries.ToDictionary(entry => entry.FullName, entry =>
        {
            using var stream = entry.Open();
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        });
    }

    [Test]
    public async Task AnArchive_HoldsThePdfAndTheCopiesOfThePrintedDocuments_RecordsAReadOfEach_AndTheRow()
    {
        var (world, _, jpeg, pdf, outward) = await WorldAsync();
        var customer = world.Customer.PublicId;

        var zip = await BytesAsync(
            await MakeAsync(world.TenantAdmin.AccessToken, customer, outward, copies: true, requestedOn: "2026-12-10"), customer, "zip");

        var entries = Entries(zip);
        entries.Keys.Order(StringComparer.Ordinal).ShouldBe([
            $"copies/01-Passport-{jpeg:D}.jpg",
            $"copies/02-Passport-{pdf:D}.pdf",
            "reliance-file.pdf"
        ]);
        entries[$"copies/01-Passport-{jpeg:D}.jpg"].ShouldBe(EvidenceHttp.Jpeg);
        entries[$"copies/02-Passport-{pdf:D}.pdf"].ShouldBe(Pdf);
        var text = FileHttp.Text(entries["reliance-file.pdf"]);
        text.ShouldContain("With copies: 2 in this archive, 0 left out");
        string.Concat(text.Where(character => !char.IsWhiteSpace(character))).ShouldContain($"copies/01-Passport-{jpeg:D}.jpg");
        var reads = await CopyReadsAsync(customer);
        reads.Count.ShouldBe(2);
        var export = (await FileHttp.StoredExportsAsync(world.Customer.Id)).ShouldHaveSingleItem();
        reads.ShouldAllBe(read => read.ReadBy == export.MadeByUserId);
        (export.Form, export.WithCopies, export.CopiesIncluded, export.CopiesMissing, export.RequestedOn)
            .ShouldBe((DueDiligenceFileForm.Reliance, true, 2, 0, new DateOnly(2026, 12, 10)));
    }

    [Test]
    public async Task ACopyWhoseBytesAreGone_OrChanged_IsLeftOut_CountedAndSaidOnItsLine()
    {
        var (world, _, jpeg, pdf, outward) = await WorldAsync();
        var customer = world.Customer.PublicId;
        File.Delete(StoredPath(world.Tenant, jpeg));
        await File.WriteAllBytesAsync(StoredPath(world.Tenant, pdf), [.. Pdf, 0x00]);

        var zip = await BytesAsync(await MakeAsync(world.TenantAdmin.AccessToken, customer, outward, copies: true), customer, "zip");

        var entries = Entries(zip);
        entries.Keys.ShouldBe(["reliance-file.pdf"]);
        var text = FileHttp.Text(entries["reliance-file.pdf"]);
        text.ShouldContain("With copies: 0 in this archive, 2 left out");
        text.ShouldContain("Not in this archive: the stored copy could not be read");
        (await CopyReadsAsync(customer)).ShouldBeEmpty();
        var export = (await FileHttp.StoredExportsAsync(world.Customer.Id)).ShouldHaveSingleItem();
        (export.WithCopies, export.CopiesIncluded, export.CopiesMissing).ShouldBe((true, 0, 2));
    }

    [Test]
    public async Task CopiesAboveTheLimitOfTheHost_AreRefusedAtCopies_AndNothingIsRecorded()
    {
        var (world, _, outward) = await ApprovedWithOutwardAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var document = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(token, customer))[0].GetProperty("id").GetGuid();
        byte[] large = [.. EvidenceHttp.Jpeg, .. new byte[600_000]];
        await EvidenceHttp.AddCopyAsync(token, customer, document, large);
        await EvidenceHttp.AddCopyAsync(token, customer, document, large);
        var identity = FunctionalTestSetup.Identity;
        await using var host = new WebApiFactory(
            FunctionalTestSetup.ConnectionString,
            identity.ClientOptions.BaseAddress!.ToString().TrimEnd('/'),
            identity.Server.CreateHandler(),
            settings: new Dictionary<string, string>
            {
                [IdentityDocumentStorageOptions.StorageRootKey] = StoreRoot(),
                [IdentityDocumentStorageOptions.UploadEnabledKey] = "true",
                [IdentityDocumentStorageOptions.MaxArchiveBytesKey] = "1048576"
            });
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, Path(customer));
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        request.Content = System.Net.Http.Json.JsonContent.Create(new { arrangement = outward, copies = true, reason = Reason });

        var response = await client.SendAsync(request);

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe(["Copies"]);
        (await FileHttp.StoredExportsAsync(world.Customer.Id)).ShouldBeEmpty();
        (await CopyReadsAsync(customer)).ShouldBeEmpty();
    }
}
