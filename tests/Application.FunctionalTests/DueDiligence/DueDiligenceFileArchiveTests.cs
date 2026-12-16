using System.IO.Compression;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.FileHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-file-and-register R16, R17: the file with the copies, as an archive. Not parallel: it changes
/// the files in the folder of the document store, as the tests of a copy do.</summary>
public class DueDiligenceFileArchiveTests : TestBase
{
    private const string CopiesTooLarge =
        "The copies of this customer are larger than this host puts in one archive. Make the file without copies and open each copy on its own.";

    private static readonly byte[] Pdf = "%PDF-1.7\n%evidence\n"u8.ToArray();

    /// <summary>An approved Customer whose passport has a JPEG copy and a PDF copy, in that order.</summary>
    private static async Task<(NominatedBankAccounts.NominatedWorld World, Guid Document, Guid Jpeg, Guid Pdf)> WorldAsync()
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId))[0]
            .GetProperty("id").GetGuid();
        var jpeg = await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, document, EvidenceHttp.Jpeg);
        var pdf = await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, document, Pdf);
        _ = party;
        return (world, document, jpeg, pdf);
    }

    private static string StoreRoot() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<IOptions<IdentityDocumentStorageOptions>>().Value.StorageRoot!;

    private static string StoredPath(Tenant tenant, Guid file) =>
        System.IO.Path.Combine(StoreRoot(), tenant.PublicId.ToString("D"), file.ToString("D"));

    private static async Task<List<(DocumentReadKind Kind, int? FileId, int ReadBy)>> ReadsAsync(Guid document)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.IdentityDocuments.IgnoreQueryFilters().Where(row => row.PublicId == document).Select(row => row.Id).SingleAsync();
        return (await db.DocumentReads.IgnoreQueryFilters().Where(read => read.DocumentId == id).ToListAsync())
            .Select(read => (read.Kind, read.FileId, read.ReadByUserId)).ToList();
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

    private static WebApiFactory Host(Dictionary<string, string> settings)
    {
        var identity = FunctionalTestSetup.Identity;
        settings[IdentityDocumentStorageOptions.StorageRootKey] = StoreRoot();
        return new WebApiFactory(
            FunctionalTestSetup.ConnectionString,
            identity.ClientOptions.BaseAddress!.ToString().TrimEnd('/'),
            identity.Server.CreateHandler(),
            settings: settings);
    }

    private static async Task<HttpResponseMessage> MakeWithAsync(HttpClient client, string token, Guid customerId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path(customerId));
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        request.Content = System.Net.Http.Json.JsonContent.Create(new { copies = true, reason = Reason });
        return await client.SendAsync(request);
    }

    [Test]
    public async Task AnArchive_HoldsThePdfAndEachCopyByItsNumberAndType_AndRecordsAReadOfEachCopy_AndTheRow()
    {
        var (world, document, jpeg, pdf) = await WorldAsync();

        var zip = await BytesAsync(await MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, copies: true), world.Customer.PublicId, "zip");

        var entries = Entries(zip);
        entries.Keys.Order(StringComparer.Ordinal).ShouldBe([
            $"copies/01-Passport-{jpeg:D}.jpg",
            $"copies/02-Passport-{pdf:D}.pdf",
            "due-diligence-file.pdf"
        ]);
        entries[$"copies/01-Passport-{jpeg:D}.jpg"].ShouldBe(EvidenceHttp.Jpeg);
        entries[$"copies/02-Passport-{pdf:D}.pdf"].ShouldBe(Pdf);
        var text = Text(entries["due-diligence-file.pdf"]);
        text.ShouldContain("With copies: 2 in this archive, 0 left out");
        // A long name wraps in the PDF, so the words are read without the space between them.
        string.Concat(text.Where(character => !char.IsWhiteSpace(character))).ShouldContain($"copies/01-Passport-{jpeg:D}.jpg");

        var reads = await ReadsAsync(document);
        reads.Count(read => read.Kind == DocumentReadKind.Copy).ShouldBe(2);
        var export = (await StoredExportsAsync(world.Customer.Id)).ShouldHaveSingleItem();
        reads.ShouldAllBe(read => read.ReadBy == export.MadeByUserId);
        (export.WithCopies, export.CopiesIncluded, export.CopiesMissing).ShouldBe((true, 2, 0));
    }

    [Test]
    public async Task ACopyWhoseBytesAreGone_OrChanged_IsLeftOut_CountedAndSaidOnItsLine()
    {
        var (world, document, jpeg, pdf) = await WorldAsync();
        File.Delete(StoredPath(world.Tenant, jpeg));
        await File.WriteAllBytesAsync(StoredPath(world.Tenant, pdf), [.. Pdf, 0x00]);

        var zip = await BytesAsync(await MakeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, copies: true), world.Customer.PublicId, "zip");

        var entries = Entries(zip);
        entries.Keys.ShouldBe(["due-diligence-file.pdf"]);
        var text = Text(entries["due-diligence-file.pdf"]);
        text.ShouldContain("With copies: 0 in this archive, 2 left out");
        text.ShouldContain("Not in this archive: the stored copy could not be read");
        (await ReadsAsync(document)).Count(read => read.Kind == DocumentReadKind.Copy).ShouldBe(0);
        var export = (await StoredExportsAsync(world.Customer.Id)).ShouldHaveSingleItem();
        (export.WithCopies, export.CopiesIncluded, export.CopiesMissing).ShouldBe((true, 0, 2));
    }

    [Test]
    public async Task CopiesAboveTheLimitOfTheHost_AreRefusedAtCopies_AndNothingIsRecorded()
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId))[0]
            .GetProperty("id").GetGuid();
        byte[] large = [.. EvidenceHttp.Jpeg, .. new byte[600_000]];
        await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, document, large);
        await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, document, large);
        _ = party;
        await using var host = Host(new Dictionary<string, string>
        {
            [IdentityDocumentStorageOptions.UploadEnabledKey] = "true",
            [IdentityDocumentStorageOptions.MaxArchiveBytesKey] = "1048576"
        });
        using var client = host.CreateClient();

        var response = await MakeWithAsync(client, token, world.Customer.PublicId);

        (await DecisionHttp.ErrorsAtAsync(response, "Copies")).ShouldBe([CopiesTooLarge]);
        (await StoredExportsAsync(world.Customer.Id)).ShouldBeEmpty();
        (await ReadsAsync(document)).ShouldBeEmpty();
    }

    [Test]
    public async Task AHostWithTheUploadOff_PutsInTheCopiesOfTheTimeBefore()
    {
        var (world, _, jpeg, pdf) = await WorldAsync();
        await using var host = Host(new Dictionary<string, string>
        {
            [IdentityDocumentStorageOptions.UploadEnabledKey] = "false"
        });
        using var client = host.CreateClient();

        var response = await MakeWithAsync(client, world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Entries(bytes).Keys.Order(StringComparer.Ordinal).ShouldBe([
            $"copies/01-Passport-{jpeg:D}.jpg",
            $"copies/02-Passport-{pdf:D}.pdf",
            "due-diligence-file.pdf"
        ]);
    }

    [Test]
    public async Task ACustomerWithNoCopy_GetsAnArchiveWithThePdfAlone()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();

        var zip = await BytesAsync(await MakeAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, copies: true), world.OtherCustomer.PublicId, "zip");

        Entries(zip).Keys.ShouldBe(["due-diligence-file.pdf"]);
        var export = (await StoredExportsAsync(world.OtherCustomer.Id)).ShouldHaveSingleItem();
        (export.WithCopies, export.CopiesIncluded, export.CopiesMissing).ShouldBe((true, 0, 0));
    }
}
