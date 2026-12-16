using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-file-and-register §8: the routes of the due diligence file.</summary>
internal static class FileHttp
{
    public const string Reason = "Notice of the supervisor of 3 June 2027.";

    public static string Path(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/file";

    public static string ExportsPath(Guid customerId) => $"{Path(customerId)}/exports";

    public static Task<HttpResponseMessage> MakeAsync(string? token, Guid customerId, bool? copies = null, string? reason = Reason)
    {
        var body = new Dictionary<string, object?> { ["reason"] = reason };
        if (copies is { } withCopies)
        {
            body["copies"] = withCopies;
        }

        return DueDiligenceHttp.Send(HttpMethod.Post, Path(customerId), token, body);
    }

    /// <summary>The bytes of a file the response carries, after the status and the headers of R15 are checked.</summary>
    public static async Task<byte[]> BytesAsync(HttpResponseMessage response, Guid customerId, string extension)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, System.Text.Encoding.UTF8.GetString(bytes.Take(2000).ToArray()));
        response.Content.Headers.ContentType!.MediaType.ShouldBe(extension == "pdf" ? "application/pdf" : "application/zip");
        var disposition = response.Content.Headers.ContentDisposition!;
        disposition.DispositionType.ShouldBe("attachment");
        disposition.FileName!.Trim('"')
            .ShouldBe($"due-diligence-file-{customerId:D}-{DateTime.UtcNow:yyyyMMdd}.{extension}");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        return bytes;
    }

    public static async Task<string> PdfTextAsync(string token, Guid customerId) =>
        Text(await BytesAsync(await MakeAsync(token, customerId), customerId, "pdf"));

    public static string Text(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join('\n', document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))));
    }

    public static async Task<JsonElement[]> ExportsAsync(string token, Guid customerId) =>
        (await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, ExportsPath(customerId), token)))
        .GetProperty("items").EnumerateArray().ToArray();

    public static async Task<List<DueDiligenceFileExport>> StoredExportsAsync(int customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceFileExports.IgnoreQueryFilters().AsNoTracking()
            .Where(export => export.CustomerId == customerId).ToListAsync();
    }
}
