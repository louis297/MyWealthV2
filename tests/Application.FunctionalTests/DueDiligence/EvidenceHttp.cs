using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The evidence routes (docs/features/due-diligence-evidence.md §8).</summary>
internal static class EvidenceHttp
{
    public const string Number = "LM654321";

    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    public static string EvidencePath(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/evidence";

    public static string DocumentsPath(Guid customerId, Guid partyId) =>
        $"{DueDiligenceHttp.Path(customerId)}/parties/{partyId}/documents";

    public static string DocumentPath(Guid customerId, Guid documentId) =>
        $"{DueDiligenceHttp.Path(customerId)}/documents/{documentId}";

    public static string ReadsPath(Guid customerId, Guid documentId) => $"{DocumentPath(customerId, documentId)}/reads";

    public static string FilesPath(Guid customerId, Guid documentId) => $"{DocumentPath(customerId, documentId)}/files";

    public static string FilePath(Guid customerId, Guid documentId, Guid fileId) =>
        $"{FilesPath(customerId, documentId)}/{fileId}";

    public static string ContentPath(Guid customerId, Guid documentId, Guid fileId) =>
        $"{FilePath(customerId, documentId, fileId)}/content";

    public static string VerificationsPath(Guid customerId, Guid partyId) =>
        $"{DueDiligenceHttp.Path(customerId)}/parties/{partyId}/verifications";

    public static string WithdrawPath(Guid customerId, Guid verificationId) =>
        $"{DueDiligenceHttp.Path(customerId)}/verifications/{verificationId}/withdraw";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        DueDiligenceHttp.Send(method, path, accessToken, body);

    /// <summary>§1.1: Jordan's passport.</summary>
    public static Dictionary<string, object?> Passport(string number = Number, string country = "NZ") => new()
    {
        ["type"] = "Passport",
        ["issuingCountry"] = country,
        ["number"] = number,
        ["issueDate"] = "2022-05-04",
        ["expiryDate"] = "2032-05-04"
    };

    /// <summary>§8.1: a certified copy of a driver licence.</summary>
    public static Dictionary<string, object?> CertifiedLicence() => new()
    {
        ["type"] = "DriverLicence",
        ["description"] = null,
        ["issuingCountry"] = "NZ",
        ["number"] = "DX123456",
        ["issueDate"] = "2021-09-10",
        ["expiryDate"] = "2031-09-10",
        ["certification"] = new Dictionary<string, object?>
        {
            ["certifierName"] = "Alex Referee",
            ["capacity"] = "Justice of the peace",
            ["certifiedOn"] = "2026-11-28"
        }
    };

    /// <summary>Saves the whole record of KY1 for <paramref name="customerId"/> and returns the id of its Customer
    /// party.</summary>
    public static async Task<Guid> RecordAsync(string accessToken, Guid customerId, Dictionary<string, object?>? body = null)
    {
        await DueDiligenceHttp.SaveAsync(accessToken, customerId, body);
        return PartyIdOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
    }

    public static Guid PartyIdOf(JsonElement item) => item.GetProperty("parties")[0].GetProperty("id").GetGuid();

    public static Task<HttpResponseMessage> PostDocumentAsync(
        string accessToken, Guid customerId, Guid partyId, object body) =>
        Send(HttpMethod.Post, DocumentsPath(customerId, partyId), accessToken, body);

    public static async Task<Guid> AddDocumentAsync(
        string accessToken, Guid customerId, Guid partyId, Dictionary<string, object?>? body = null) =>
        await CreatedIdAsync(await PostDocumentAsync(accessToken, customerId, partyId, body ?? Passport()));

    public static async Task<JsonElement> GetEvidenceAsync(string accessToken, Guid customerId) =>
        await ReadAsync(await Send(HttpMethod.Get, EvidencePath(customerId), accessToken));

    /// <summary>The documents of the first party of the evidence read.</summary>
    public static JsonElement[] Documents(JsonElement evidence) =>
        evidence.GetProperty("parties")[0].GetProperty("documents").EnumerateArray().ToArray();

    public static JsonElement[] Verifications(JsonElement evidence) =>
        evidence.GetProperty("parties")[0].GetProperty("verifications").EnumerateArray().ToArray();

    public static string[] Unverified(JsonElement party) =>
        party.GetProperty("unverified").EnumerateArray().Select(entry => entry.GetString()!).ToArray();

    public static async Task<Guid> CreatedIdAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    /// <summary>The field keys of the <c>errors</c> of a 400.</summary>
    public static async Task<string[]> ErrorKeysAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().Select(error => error.Name).ToArray()
            : [];
    }

    /// <summary>The problem <c>code</c> of a response.</summary>
    public static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    /// <summary>Uploads <paramref name="bytes"/> as the body with <paramref name="contentType"/> (none when null).</summary>
    public static async Task<HttpResponseMessage> UploadAsync(
        string accessToken,
        Guid customerId,
        Guid documentId,
        byte[] bytes,
        string? contentType = "image/jpeg",
        HttpClient? client = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, FilesPath(customerId, documentId));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new ByteArrayContent(bytes);
        if (contentType is not null)
        {
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        }

        return await (client ?? FunctionalTestSetup.WebClient).SendAsync(request);
    }

    /// <summary>Uploads a copy, its content type read from its first byte.</summary>
    public static async Task<Guid> AddCopyAsync(string accessToken, Guid customerId, Guid documentId, byte[]? bytes = null)
    {
        bytes ??= Jpeg;
        var contentType = bytes[0] switch
        {
            0x89 => "image/png",
            (byte)'%' => "application/pdf",
            _ => "image/jpeg"
        };
        return await CreatedIdAsync(await UploadAsync(accessToken, customerId, documentId, bytes, contentType));
    }

    /// <summary>§1.1 step 3: Name and DateOfBirth, in person, from <paramref name="documents"/>; the row version is filled
    /// in by <see cref="PostVerificationAsync"/> when not given.</summary>
    public static Dictionary<string, object?> InPerson(params Guid[] documents) => new()
    {
        ["verifies"] = new[] { "Name", "DateOfBirth" },
        ["method"] = "InPerson",
        ["documents"] = documents,
        ["verifiedOn"] = "2026-12-01"
    };

    /// <summary>§8.1: a check a provider made outside the platform.</summary>
    public static Dictionary<string, object?> ElectronicCheck() => new()
    {
        ["verifies"] = new[] { "Name", "DateOfBirth" },
        ["method"] = "Electronic",
        ["documents"] = Array.Empty<Guid>(),
        ["verifiedOn"] = "2026-12-01",
        ["source"] = "Example Identity Service",
        ["sourceReference"] = "CHK-0000123",
        ["note"] = "Linked by a first payment from a bank account in the Customer's name."
    };

    /// <summary>Posts <paramref name="body"/>, with the record's current row version unless the body has one.</summary>
    public static async Task<HttpResponseMessage> PostVerificationAsync(
        string accessToken, Guid customerId, Guid partyId, Dictionary<string, object?> body)
    {
        if (!body.ContainsKey("rowVersion"))
        {
            body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
        }

        return await Send(HttpMethod.Post, VerificationsPath(customerId, partyId), accessToken, body);
    }

    public static async Task<Guid> AddVerificationAsync(
        string accessToken, Guid customerId, Guid partyId, Dictionary<string, object?> body) =>
        await CreatedIdAsync(await PostVerificationAsync(accessToken, customerId, partyId, body));

    public static Task<HttpResponseMessage> WithdrawAsync(
        string accessToken, Guid customerId, Guid verificationId, string? reason = "The passport was recorded for the wrong Customer.") =>
        Send(HttpMethod.Post, WithdrawPath(customerId, verificationId), accessToken, new Dictionary<string, object?> { ["reason"] = reason });

    /// <summary>The row of a document, removed or not, as stored.</summary>
    public static async Task<IdentityDocument> StoredDocumentAsync(Guid documentId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.IdentityDocuments.IgnoreQueryFilters().AsNoTracking().Include(row => row.Files)
            .SingleAsync(row => row.PublicId == documentId);
    }

    public static async Task<int> CountAsync<T>()
        where T : class
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Set<T>().IgnoreQueryFilters().CountAsync();
    }

    /// <summary>The world of withdrawals §10 with a whole record for Ned, the Customer of Ann.</summary>
    public static async Task<(NominatedWorld World, Guid PartyId)> RecordedWorldAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        return (world, await RecordAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }
}
