using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using MyWealthV2.Shared;

namespace MyWealthV2.BffAdviserPortal;

public static class ApiProxy
{
    public const string RequestHeaderName = "X-MyWealth-Request";

    private static readonly string[] Prefixes =
    [
        "/users",
        "/tenants",
        "/currencies",
        "/countries",
        "/accounts",
        "/instruments",
        "/transactions",
        "/net-worth",
        "/reports",
        "/portfolios",
        "/fees",
        "/statement-lines",
        "/nominated-bank-accounts",
        "/withdrawals",
        "/bank-reconciliations",
        "/interest",
        "/corporate-actions",
        "/orders",
        "/trade-settlements",
        "/rebalances",
        "/migration-batches",
        "/in-kind-transfers",
        "/custody-movements",
        "/custodian-reconciliations",
        "/adjustment-requests",
        "/period-close",
        "/ledger-replays",
        "/screening-hits",
        "/review-reasons",
        "/monitoring-alerts",
        "/suspicion-records",
        "/reliance-arrangements",
        "/advice-records",
        "/advice-review-reasons",
        "/managed-funds",
        "/dealing-instructions",
        "/dealing-funds"
    ];

    public static WebApplication MapBffApi(this WebApplication app)
    {
        app.Map("/api/{**remainder}", ProxyAsync);
        return app;
    }

    public static bool IsAllowed(string path)
    {
        foreach (var prefix in Prefixes)
        {
            if (path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsMutating(string method) =>
        HttpMethods.IsPost(method) ||
        HttpMethods.IsPut(method) ||
        HttpMethods.IsPatch(method) ||
        HttpMethods.IsDelete(method);

    private static async Task ProxyAsync(HttpContext http, string? remainder, IWebApiTransport transport)
    {
        var path = "/" + (remainder ?? "").TrimStart('/');
        if (!IsAllowed(path))
        {
            await WriteProblem(http, StatusCodes.Status404NotFound, "Not Found",
                "https://tools.ietf.org/html/rfc9110#section-15.5.5");
            return;
        }

        if (IsMutating(http.Request.Method) &&
            !string.Equals(http.Request.Headers[RequestHeaderName], "1", StringComparison.Ordinal))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        if (http.User.Identity?.IsAuthenticated != true)
        {
            await WriteProblem(http, StatusCodes.Status401Unauthorized, "Unauthorized",
                "https://tools.ietf.org/html/rfc9110#section-15.5.2");
            return;
        }

        var baseAddress = http.RequestServices.GetRequiredService<IConfiguration>()["Api:BaseAddress"]
            ?? "https+http://webapi";
        var target = baseAddress.TrimEnd('/') + path + http.Request.QueryString;
        var accessToken = await http.GetTokenAsync("access_token");

        // R25: a body that is a file is forwarded as a stream and sent once. Buffering it for a retry would put it in a
        // temporary file of this host above 30 KiB, so the token is refreshed before the send when it is near its end.
        var fileBody = IsFileBody(http.Request);
        if (fileBody)
        {
            if (await ExpiresWithinAMinuteAsync(http))
            {
                accessToken = await TryRefreshAsync(http);
                if (accessToken is null)
                {
                    await SignOutAsync(http);
                    return;
                }
            }
        }
        else
        {
            http.Request.EnableBuffering();
        }

        var inbound = await SendAsync(http, transport, target, accessToken);
        if (inbound.StatusCode == HttpStatusCode.Unauthorized && fileBody)
        {
            inbound.Dispose();
            await SignOutAsync(http);
            return;
        }

        if (inbound.StatusCode == HttpStatusCode.Unauthorized)
        {
            inbound.Dispose();
            var refreshed = await TryRefreshAsync(http);
            if (refreshed is null)
            {
                await SignOutAsync(http);
                return;
            }

            if (http.Request.Body.CanSeek)
            {
                http.Request.Body.Position = 0;
            }

            inbound = await SendAsync(http, transport, target, refreshed);
        }

        using (inbound)
        {
            http.Response.StatusCode = (int)inbound.StatusCode;
            if (inbound.Content.Headers.ContentType is { } contentType)
            {
                http.Response.ContentType = contentType.ToString();
            }

            // R26: the Cache-Control of webapi reaches the browser; none is added where webapi sent none.
            if (inbound.Headers.CacheControl is { } cacheControl)
            {
                http.Response.Headers.CacheControl = cacheControl.ToString();
            }

            if (inbound.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.ResetContent or HttpStatusCode.NotModified))
            {
                await inbound.Content.CopyToAsync(http.Response.Body, http.RequestAborted);
            }
        }
    }

    /// <summary>R25: a request with a body whose media type is not <c>application/json</c>.</summary>
    private static bool IsFileBody(HttpRequest request)
    {
        if (request.ContentLength is not > 0 && !request.Headers.ContainsKey("Transfer-Encoding"))
        {
            return false;
        }

        return !MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !string.Equals(mediaType.MediaType, "application/json", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the access token has expired or expires within one minute; a session with no expiry kept is
    /// taken as expiring.</summary>
    private static async Task<bool> ExpiresWithinAMinuteAsync(HttpContext http)
    {
        var expiresText = await http.GetTokenAsync("expires_at");
        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        return !DateTimeOffset.TryParse(
                   expiresText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiresAt)
               || expiresAt <= now.AddMinutes(1);
    }

    /// <summary>Clears the session cookie and answers 401, as when a refresh fails.</summary>
    private static async Task SignOutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await WriteProblem(http, StatusCodes.Status401Unauthorized, "Unauthorized",
            "https://tools.ietf.org/html/rfc9110#section-15.5.2");
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpContext http,
        IWebApiTransport transport,
        string target,
        string? accessToken)
    {
        var outbound = new HttpRequestMessage(new HttpMethod(http.Request.Method), target);
        if (http.Request.ContentLength is > 0 || http.Request.Headers.ContainsKey("Transfer-Encoding"))
        {
            outbound.Content = new StreamContent(http.Request.Body);
            // EnableBuffering wraps the body in a seekable stream whose Length is only the
            // bytes buffered so far. StreamContent would advertise that short length, and
            // HttpClient then refuses the rest of the body. Use the inbound length, or
            // leave it unset when the caller sent no Content-Length (chunked).
            outbound.Content.Headers.ContentLength = http.Request.ContentLength;
            if (!string.IsNullOrEmpty(http.Request.ContentType))
            {
                outbound.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(http.Request.ContentType);
            }
        }

        if (http.Request.Headers.TryGetValue("Accept", out var accept) && !StringValues.IsNullOrEmpty(accept))
        {
            outbound.Headers.TryAddWithoutValidation("Accept", accept.ToArray());
        }

        if (http.Request.Headers.TryGetValue("Idempotency-Key", out var idempotencyKey) &&
            !StringValues.IsNullOrEmpty(idempotencyKey))
        {
            outbound.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToArray());
        }

        if (!string.IsNullOrEmpty(accessToken))
        {
            outbound.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await transport.SendAsync(outbound, http.RequestAborted);
    }

    private static async Task<string?> TryRefreshAsync(HttpContext http)
    {
        var refreshToken = await http.GetTokenAsync("refresh_token");
        if (string.IsNullOrEmpty(refreshToken))
        {
            return null;
        }

        var next = await http.RequestServices.GetRequiredService<RefreshTokenExchange>()
            .ExchangeAsync(refreshToken, http.RequestAborted);
        if (next is null)
        {
            return null;
        }

        var idToken = next.IdToken ?? await http.GetTokenAsync("id_token");
        var authenticated = await http.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (authenticated.Principal is null || authenticated.Properties is null)
        {
            return null;
        }

        authenticated.Properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = next.AccessToken },
            new AuthenticationToken { Name = "refresh_token", Value = next.RefreshToken },
            new AuthenticationToken { Name = "id_token", Value = idToken ?? "" },
            new AuthenticationToken { Name = "token_type", Value = "Bearer" },
            new AuthenticationToken { Name = "expires_at", Value = next.ExpiresAt.ToString("o") }
        ]);
        authenticated.Properties.IsPersistent = false;
        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            authenticated.Principal,
            authenticated.Properties);
        return next.AccessToken;
    }

    private static Task WriteProblem(HttpContext http, int status, string title, string type)
    {
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Type = type
        });
    }
}
