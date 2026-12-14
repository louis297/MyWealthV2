extern alias BffHost;

using System.Net;
using BffHost::MyWealthV2.BffAdviserPortal;

namespace MyWealthV2.Application.FunctionalTests.Bff;

public sealed class RecordingWebApi : IWebApiTransport
{
    public List<CapturedCall> Calls { get; } = [];

    public Dictionary<string, (HttpStatusCode Status, string Body)> Scripts { get; } = [];

    public Queue<(HttpStatusCode Status, string Body)> Next { get; } = new();

    /// <summary>Response headers a scripted path answers with, beside its body.</summary>
    public Dictionary<string, Dictionary<string, string>> ScriptHeaders { get; } = [];

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        Calls.Add(new CapturedCall(
            request.Method,
            request.RequestUri?.AbsolutePath ?? "",
            request.Headers.Authorization?.ToString(),
            request.Headers.Contains("Cookie"),
            request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null,
            request.Headers.Accept.ToString(),
            request.Content?.Headers.ContentType?.ToString(),
            body));

        var path = request.RequestUri?.AbsolutePath ?? "";
        if (Next.Count > 0)
        {
            var next = Next.Dequeue();
            return Json(next.Status, next.Body);
        }

        if (Scripts.TryGetValue(path, out var script))
        {
            var response = new HttpResponseMessage(script.Status)
            {
                Content = new StringContent(script.Body, System.Text.Encoding.UTF8, "application/json")
            };
            foreach (var (name, value) in ScriptHeaders.GetValueOrDefault(path) ?? [])
            {
                response.Headers.TryAddWithoutValidation(name, value);
            }

            return response;
        }

        return Json(HttpStatusCode.OK, "{}");
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        };
}

public sealed record CapturedCall(
    HttpMethod Method,
    string Path,
    string? Authorization,
    bool HasCookie,
    string? IdempotencyKey,
    string Accept,
    string? ContentType,
    byte[]? Body = null);
