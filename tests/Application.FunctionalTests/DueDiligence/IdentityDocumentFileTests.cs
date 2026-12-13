using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-evidence R15 to R21, R34: copies of an identity document in the document store.</summary>
[Parallelizable]
public class IdentityDocumentFileTests : TestBase
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] Pdf = "%PDF-1.7\n%evidence\n"u8.ToArray();

    [Test]
    public async Task UploadAndDownload_ReturnTheSameBytes_WithTheHeadersOfR20_AndTheDownloadIsRecorded()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);

        var upload = await UploadAsync(token, world.Customer.PublicId, document, Jpeg);
        upload.Headers.Location!.ToString().ShouldEndWith($"/documents/{document}/files/{await CreatedIdAsync(upload)}");
        var file = await CreatedIdAsync(upload);
        (await CountAsync<DocumentRead>()).ShouldBe(0);
        var download = await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), token);

        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await download.Content.ReadAsByteArrayAsync()).ShouldBe(Jpeg);
        download.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        download.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        download.Content.Headers.ContentDisposition.FileName!.Trim('"').ShouldBe($"{file:D}.jpg");
        download.Headers.CacheControl!.NoStore.ShouldBeTrue();
        download.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        var read = await SingleReadAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, document);
        read.Kind.ShouldBe("Copy");
        read.FileId.ShouldBe(file);
        read.ReadBy.ShouldBe(world.Adviser.PublicId);
    }

    [Test]
    public async Task TheEvidenceRead_ListsTheCopy_WithItsSizeAndHash_AndNoFileName()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var jpeg = await AddCopyAsync(token, world.Customer.PublicId, document);
        var png = await AddCopyAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, document, Png);

        var copies = Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).Single()
            .GetProperty("copies").EnumerateArray().ToArray();

        copies.Select(copy => copy.GetProperty("id").GetGuid()).ShouldBe([jpeg, png]);
        copies[0].GetProperty("contentType").GetString().ShouldBe("image/jpeg");
        copies[0].GetProperty("sizeBytes").GetInt32().ShouldBe(Jpeg.Length);
        copies[0].GetProperty("sha256").GetString().ShouldBe(Convert.ToHexStringLower(SHA256.HashData(Jpeg)));
        copies[0].GetProperty("uploadedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        copies[0].GetProperty("uploadedAt").GetString()!.ShouldEndWith("Z");
        copies[1].GetProperty("contentType").GetString().ShouldBe("image/png");
        copies[1].GetProperty("uploadedBy").GetProperty("name").GetString().ShouldNotBe(world.Adviser.Name);
        copies[0].EnumerateObject().Select(property => property.Name)
            .ShouldBe(["id", "contentType", "sizeBytes", "sha256", "uploadedBy", "uploadedAt"]);
    }

    [Test]
    public async Task APdf_DownloadsWithItsExtension_AndTheFileIsStoredUnderTheTenantAndTheCopyIds()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);

        var file = await AddCopyAsync(token, world.Customer.PublicId, document, Pdf);

        var path = Path.Combine(StoreRoot(), world.Tenant.PublicId.ToString("D"), file.ToString("D"));
        (await File.ReadAllBytesAsync(path)).ShouldBe(Pdf);
        var download = await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), token);
        download.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        download.Content.Headers.ContentDisposition!.FileName!.Trim('"').ShouldBe($"{file:D}.pdf");
    }

    [Test]
    public async Task ABodyOneByteOverTheLimit_Returns413_AndStoresNothing()
    {
        var (world, party) = await RecordedWorldAsync();
        var document = await AddDocumentAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);
        var bytes = new byte[IdentityDocumentStorageOptions.DefaultMaxFileBytes + 1];
        Jpeg.CopyTo(bytes, 0);

        var response = await UploadAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, document, bytes);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await CodeAsync(response)).ShouldBeNull();
        StoredFiles(world.Tenant).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("text/plain")]
    [TestCase("image/gif")]
    [TestCase("multipart/form-data")]
    public async Task AnotherContentType_OrNone_Returns415(string? contentType)
    {
        var (world, party) = await RecordedWorldAsync();
        var document = await AddDocumentAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);

        var response = await UploadAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, document, Jpeg, contentType);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        (await CodeAsync(response)).ShouldBeNull();
        StoredFiles(world.Tenant).ShouldBeEmpty();
    }

    [Test]
    public async Task BytesNotOfTheDeclaredType_OrNone_Return400AtContent()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);

        (await ErrorKeysAsync(await UploadAsync(token, world.Customer.PublicId, document, Png, "image/jpeg"))).ShouldBe(["Content"]);
        (await ErrorKeysAsync(await UploadAsync(token, world.Customer.PublicId, document, "Jordan Lee"u8.ToArray(), "application/pdf")))
            .ShouldBe(["Content"]);
        (await ErrorKeysAsync(await UploadAsync(token, world.Customer.PublicId, document, [], "image/png"))).ShouldBe(["Content"]);

        StoredFiles(world.Tenant).ShouldBeEmpty();
    }

    [Test]
    public async Task TheEleventhCopy_Returns400AtFiles()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        for (var i = 0; i < 10; i++)
        {
            await AddCopyAsync(token, world.Customer.PublicId, document);
        }

        (await ErrorKeysAsync(await UploadAsync(token, world.Customer.PublicId, document, Jpeg))).ShouldBe(["Files"]);
        StoredFiles(world.Tenant).Length.ShouldBe(10);
    }

    [Test]
    public async Task WithTheUploadOff_AnUploadReturns409_AndStoresNothing_AndEveryOtherRouteWorks()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var file = await AddCopyAsync(token, world.Customer.PublicId, document);
        await using var host = UploadOffHost();
        using var client = host.CreateClient();

        var refused = await UploadAsync(token, world.Customer.PublicId, document, Jpeg, client: client);

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(refused)).ShouldBe("document_upload_off");
        StoredFiles(world.Tenant).Length.ShouldBe(1);
        var evidence = await ReadAsync(await SendWith(client, HttpMethod.Get, EvidencePath(world.Customer.PublicId), token));
        evidence.GetProperty("upload").GetProperty("enabled").GetBoolean().ShouldBeFalse();
        (await CreatedIdAsync(await SendWith(client, HttpMethod.Post, DocumentsPath(world.Customer.PublicId, party), token, CertifiedLicence())))
            .ShouldNotBe(Guid.Empty);
        var download = await SendWith(client, HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), token);
        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await download.Content.ReadAsByteArrayAsync()).ShouldBe(Jpeg);
    }

    [Test]
    public async Task ARemovedCopy_IsGoneFromTheStoreAndEveryRead_AndASecondRemovalIs404()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var kept = await AddCopyAsync(token, world.Customer.PublicId, document);
        var removed = await AddCopyAsync(token, world.Customer.PublicId, document, Png);

        (await Send(HttpMethod.Delete, FilePath(world.Customer.PublicId, document, removed), token))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        StoredFiles(world.Tenant).Select(Path.GetFileName).ShouldBe([kept.ToString("D")]);
        Documents(await GetEvidenceAsync(token, world.Customer.PublicId)).Single().GetProperty("copies")
            .EnumerateArray().Select(copy => copy.GetProperty("id").GetGuid()).ShouldBe([kept]);
        (await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, removed), token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, FilePath(world.Customer.PublicId, document, removed), token))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var stored = (await StoredDocumentAsync(document)).Files.Single(row => row.PublicId == removed);
        stored.IsRemoved.ShouldBeTrue();
        stored.RemovedByUserId.ShouldBe(world.Adviser.Id);
    }

    [Test]
    public async Task RemovingTheDocument_DeletesTheBytesOfEveryCopy()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        await AddCopyAsync(token, world.Customer.PublicId, document);
        await AddCopyAsync(token, world.Customer.PublicId, document, Pdf);

        (await Send(HttpMethod.Delete, DocumentPath(world.Customer.PublicId, document), token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        StoredFiles(world.Tenant).ShouldBeEmpty();
        (await StoredDocumentAsync(document)).Files.ShouldAllBe(file => file.IsRemoved);
    }

    [Test]
    public async Task BytesChangedOnDisk_Return409_AndTheReadIsStillRecorded()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var file = await AddCopyAsync(token, world.Customer.PublicId, document);
        await File.WriteAllBytesAsync(StoredFiles(world.Tenant).Single(), [.. Jpeg, 0x00]);

        var response = await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), token);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("document_copy_unavailable");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("JFIF");
        (await SingleReadAsync(token, world.Customer.PublicId, document)).Kind.ShouldBe("Copy");
    }

    [Test]
    public async Task BytesDeletedOnDisk_Return409()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var file = await AddCopyAsync(token, world.Customer.PublicId, document);
        File.Delete(StoredFiles(world.Tenant).Single());

        var response = await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), token);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(response)).ShouldBe("document_copy_unavailable");
    }

    [Test]
    public async Task SystemAdmin_AndCustomer_Return403_AndNoBearer_401()
    {
        var (world, party) = await RecordedWorldAsync();
        var document = await AddDocumentAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);
        var file = await AddCopyAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, document);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await UploadAsync(token, world.Customer.PublicId, document, Jpeg)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Delete, FilePath(world.Customer.PublicId, document, file), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, document, file), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        StoredFiles(world.Tenant).Length.ShouldBe(1);
    }

    [Test]
    public async Task ADocumentOfAnotherCustomer_OrACopyOfAnotherDocument_Returns404()
    {
        var (world, party) = await RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var document = await AddDocumentAsync(token, world.Customer.PublicId, party);
        var file = await AddCopyAsync(token, world.Customer.PublicId, document);
        var second = await AddDocumentAsync(token, world.Customer.PublicId, party, CertifiedLicence());
        var otherParty = await RecordAsync(token, world.OtherCustomer.PublicId);
        var otherDocument = await AddDocumentAsync(token, world.OtherCustomer.PublicId, otherParty);
        var otherFile = await AddCopyAsync(token, world.OtherCustomer.PublicId, otherDocument);

        (await UploadAsync(token, world.Customer.PublicId, otherDocument, Jpeg)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, otherDocument, otherFile), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, FilePath(world.Customer.PublicId, otherDocument, otherFile), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, ContentPath(world.Customer.PublicId, second, file), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Delete, FilePath(world.Customer.PublicId, second, file), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UploadAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, otherDocument, Jpeg))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, ContentPath(world.OtherCustomer.PublicId, otherDocument, otherFile), world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        StoredFiles(world.Tenant).Length.ShouldBe(2);
        (await CountAsync<DocumentRead>()).ShouldBe(0);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsDocumentAndCopy_Return404_AndNothingIsStored()
    {
        var (world, _) = await RecordedWorldAsync();
        var (south, southParty) = await RecordedWorldAsync("South Advisory", "south-advisory");
        var southDocument = await AddDocumentAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty);
        var southFile = await AddCopyAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southDocument);
        var token = world.TenantAdmin.AccessToken;

        foreach (var customer in new[] { south.Customer.PublicId, world.Customer.PublicId })
        {
            (await UploadAsync(token, customer, southDocument, Jpeg)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Get, ContentPath(customer, southDocument, southFile), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Delete, FilePath(customer, southDocument, southFile), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        StoredFiles(south.Tenant).Length.ShouldBe(1);
        StoredFiles(world.Tenant).ShouldBeEmpty();
        (await CountAsync<DocumentRead>()).ShouldBe(0);
    }

    private static string StoreRoot() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<IOptions<IdentityDocumentStorageOptions>>().Value.StorageRoot!;

    /// <summary>Every file of the tenant in the store of the host. The folder outlives the reset of the database, so a
    /// test counts only under the tenant it made.</summary>
    private static string[] StoredFiles(Tenant tenant)
    {
        var folder = Path.Combine(StoreRoot(), tenant.PublicId.ToString("D"));
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    /// <summary>A second webapi on the same database, store and identity, with the upload off.</summary>
    private static WebApiFactory UploadOffHost()
    {
        var identity = FunctionalTestSetup.Identity;
        return new WebApiFactory(
            FunctionalTestSetup.ConnectionString,
            identity.ClientOptions.BaseAddress!.ToString().TrimEnd('/'),
            identity.Server.CreateHandler(),
            settings: new Dictionary<string, string>
            {
                [IdentityDocumentStorageOptions.UploadEnabledKey] = "false",
                [IdentityDocumentStorageOptions.StorageRootKey] = StoreRoot()
            });
    }

    private static async Task<HttpResponseMessage> SendWith(
        HttpClient client, HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = System.Net.Http.Json.JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    private static async Task<(string Kind, Guid? FileId, Guid ReadBy)> SingleReadAsync(
        string tenantAdminToken, Guid customerId, Guid documentId)
    {
        var page = await ReadAsync(await Send(HttpMethod.Get, ReadsPath(customerId, documentId), tenantAdminToken));
        var read = page.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        var fileId = read.GetProperty("fileId");
        return (read.GetProperty("kind").GetString()!,
            fileId.ValueKind == System.Text.Json.JsonValueKind.Null ? null : fileId.GetGuid(),
            read.GetProperty("readBy").GetProperty("id").GetGuid());
    }
}
