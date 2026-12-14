extern alias BffHost;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace MyWealthV2.Application.FunctionalTests.Bff;

/// <summary>
/// bff-adviser-portal R25 and R26 (adviser-portal-due-diligence S3): a body that is a file is forwarded once, as a
/// stream, without the buffer that lets a request be sent again; and the <c>Cache-Control</c> of a <c>webapi</c>
/// response reaches the browser.
/// </summary>
public class BffFileBodyTests
{
    private const string SessionCookie = "__Host-bff-adviser-portal";
    private const string RequestHeader = "X-MyWealth-Request";

    /// <summary>Above the 30 KiB a buffered body keeps in memory before ASP.NET writes it to a temporary file.</summary>
    private const int FileSize = 40 * 1024;

    private RecordingWebApi _api = null!;
    private BffRefreshTests.TokenExchangeCounter _tokens = null!;
    private ManualClock _clock = null!;
    private BodyStreams _bodies = null!;
    private BffFactory _factory = null!;
    private HttpClient _bff = null!;
    private HttpClient _identity = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        using var probe = FunctionalTestSetup.Identity.CreateClient();
        _api = new RecordingWebApi();
        _tokens = new BffRefreshTests.TokenExchangeCounter(FunctionalTestSetup.Identity.Server.CreateHandler());
        _clock = new ManualClock(DateTimeOffset.UtcNow);
        _bodies = new BodyStreams();
        _factory = new BffFactory(
            probe.BaseAddress!.ToString(),
            _tokens,
            api: _api,
            apiBaseAddress: FunctionalTestSetup.WebClient.BaseAddress!.ToString(),
            time: _clock,
            services: services => services.AddSingleton<IStartupFilter>(_bodies));
        _bff = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        _identity = FunctionalTestSetup.Identity.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        await RegisterOriginAsync();
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        _bff.Dispose();
        _identity.Dispose();
        _tokens.Dispose();
        await _factory.DisposeAsync();
    }

    [SetUp]
    public void Clear()
    {
        _clock.UtcNow = DateTimeOffset.UtcNow;
        _api.Calls.Clear();
        _api.Next.Clear();
        _bodies.Seen.Clear();
    }

    private static string FilesPath => $"/users/customers/{Guid.NewGuid()}/due-diligence/documents/{Guid.NewGuid()}/files";

    private static byte[] Jpeg()
    {
        var bytes = new byte[FileSize];
        new Random(17).NextBytes(bytes);
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        return bytes;
    }

    private static HttpRequestMessage Upload(string cookie, string path, byte[] bytes)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api" + path);
        request.Headers.TryAddWithoutValidation("Cookie", cookie);
        request.Headers.TryAddWithoutValidation(RequestHeader, "1");
        request.Content = new ByteArrayContent(bytes);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return request;
    }

    [Test]
    public async Task AFileBody_ReachesWebApiWhole_WithoutTheRetryBuffer()
    {
        var cookie = await SignInAsync();
        var path = FilesPath;
        var bytes = Jpeg();
        _api.Scripts[path] = (HttpStatusCode.Created, """{"id":"copy"}""");

        using var request = Upload(cookie, path, bytes);
        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var call = _api.Calls.ShouldHaveSingleItem();
        call.Path.ShouldBe(path);
        call.ContentType.ShouldBe("image/jpeg");
        call.Body.ShouldBe(bytes);
        _bodies.Seen.ShouldContain(seen => seen.Path == "/api" + path);
        _bodies.Seen.Where(seen => seen.Path == "/api" + path)
            .ShouldAllBe(seen => seen.BodyType != "FileBufferingReadStream");
    }

    [Test]
    public async Task AFileBody_WithAnAccessTokenAMinuteFromItsEnd_IsRefreshedFirst_AndSentOnce()
    {
        var cookie = await SignInAsync();
        var signedInBearer = await BearerAsync(cookie);
        var refreshesBefore = _tokens.RefreshGrants;
        _clock.UtcNow = DateTimeOffset.UtcNow.AddMinutes(14).AddSeconds(30);
        var path = FilesPath;
        var bytes = Jpeg();
        _api.Scripts[path] = (HttpStatusCode.Created, """{"id":"copy"}""");

        using var request = Upload(cookie, path, bytes);
        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (_tokens.RefreshGrants - refreshesBefore).ShouldBe(1);
        var call = _api.Calls.ShouldHaveSingleItem();
        call.Authorization.ShouldNotBe(signedInBearer);
        call.Body.ShouldBe(bytes);
    }

    [Test]
    public async Task AFileBody_ThatMeetsA401_IsNotSentAgain_AndTheCookieIsCleared()
    {
        var cookie = await SignInAsync();
        var refreshesBefore = _tokens.RefreshGrants;
        _api.Next.Enqueue((HttpStatusCode.Unauthorized, """{"title":"Unauthorized"}"""));
        _api.Next.Enqueue((HttpStatusCode.Created, """{"id":"copy"}"""));

        using var request = Upload(cookie, FilesPath, Jpeg());
        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
        _api.Calls.Count.ShouldBe(1);
        (_tokens.RefreshGrants - refreshesBefore).ShouldBe(0);
        response.Headers.TryGetValues("Set-Cookie", out var setCookies).ShouldBeTrue();
        setCookies.ShouldContain(value =>
            value.StartsWith(SessionCookie, StringComparison.Ordinal) &&
            value.Contains("expires=", StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public async Task AJsonBody_ThatMeetsA401_IsRefreshedAndSentAgain_AsBefore()
    {
        var cookie = await SignInAsync();
        var refreshesBefore = _tokens.RefreshGrants;
        _api.Next.Enqueue((HttpStatusCode.Unauthorized, """{"title":"Unauthorized"}"""));
        _api.Next.Enqueue((HttpStatusCode.Created, """{"id":"account"}"""));
        const string json = """{"name":"Cash","type":"Cash","currency":"NZD"}""";

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/accounts");
        request.Headers.TryAddWithoutValidation("Cookie", cookie);
        request.Headers.TryAddWithoutValidation(RequestHeader, "1");
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (_tokens.RefreshGrants - refreshesBefore).ShouldBe(1);
        _api.Calls.Count.ShouldBe(2);
        _api.Calls.ShouldAllBe(call => Encoding.UTF8.GetString(call.Body!) == json);
    }

    [Test]
    public async Task TheCacheControlOfWebApi_ReachesTheBrowser_AndNoneIsAddedWhereWebApiSentNone()
    {
        var cookie = await SignInAsync();
        var content = $"{FilesPath}/{Guid.NewGuid()}/content";
        _api.Scripts[content] = (HttpStatusCode.OK, "{}");
        _api.ScriptHeaders[content] = new Dictionary<string, string> { ["Cache-Control"] = "no-store" };
        _api.Scripts["/currencies"] = (HttpStatusCode.OK, "[]");

        using var copy = new HttpRequestMessage(HttpMethod.Get, "/api" + content);
        copy.Headers.TryAddWithoutValidation("Cookie", cookie);
        var copyResponse = await _bff.SendAsync(copy);
        using var plain = new HttpRequestMessage(HttpMethod.Get, "/api/currencies");
        plain.Headers.TryAddWithoutValidation("Cookie", cookie);
        var plainResponse = await _bff.SendAsync(plain);

        copyResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        copyResponse.Headers.CacheControl.ShouldNotBeNull();
        copyResponse.Headers.CacheControl!.NoStore.ShouldBeTrue();
        plainResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        plainResponse.Headers.CacheControl.ShouldBeNull();
    }

    private async Task<string?> BearerAsync(string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/me");
        request.Headers.TryAddWithoutValidation("Cookie", cookie);
        (await _bff.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var bearer = _api.Calls.Last().Authorization;
        _api.Calls.Clear();
        return bearer;
    }

    private async Task RegisterOriginAsync()
    {
        using var scope = FunctionalTestSetup.Identity.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await manager.FindByClientIdAsync(Services.AdviserPortal)
            ?? throw new InvalidOperationException("adviser-portal is not registered.");
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application);
        descriptor.ClientSecret = AdviserPortalTestSecret.Value;
        var origin = _bff.BaseAddress!.ToString().TrimEnd('/');
        var redirect = new Uri(origin + "/signin-oidc");
        if (!descriptor.RedirectUris.Contains(redirect))
        {
            descriptor.RedirectUris.Add(redirect);
        }

        var postLogout = new Uri(origin + "/");
        if (!descriptor.PostLogoutRedirectUris.Contains(postLogout))
        {
            descriptor.PostLogoutRedirectUris.Add(postLogout);
        }

        await manager.UpdateAsync(application, descriptor);
    }

    private async Task<string> SignInAsync()
    {
        var login = await _bff.GetAsync("/bff/login");
        var cookie = CookieHeader(login);
        var callback = await FollowLoginAsync(login.Headers.Location!);
        using var callbackRequest = new HttpRequestMessage(HttpMethod.Get, callback.PathAndQuery);
        callbackRequest.Headers.TryAddWithoutValidation("Cookie", cookie);
        var signedIn = await _bff.SendAsync(callbackRequest);
        signedIn.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        _api.Calls.Clear();
        return CookieHeader(signedIn);
    }

    private async Task<Uri> FollowLoginAsync(Uri authorize)
    {
        var url = authorize.PathAndQuery;
        var prefix = _bff.BaseAddress!.ToString().TrimEnd('/') + "/signin-oidc";
        for (var i = 0; i < 8; i++)
        {
            var response = await _identity.GetAsync(url);
            if (response.Headers.Location is { } early)
            {
                var earlyTarget = early.IsAbsoluteUri ? early : new Uri(_identity.BaseAddress!, early);
                if (earlyTarget.AbsoluteUri.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return earlyTarget;
                }
            }

            if ((int)response.StatusCode is < 300 or >= 400)
            {
                throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
            }

            var next = response.Headers.Location!;
            url = next.IsAbsoluteUri ? next.PathAndQuery : next.ToString();
            if (url.StartsWith("/login", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        var html = await (await _identity.GetAsync(url)).Content.ReadAsStringAsync();
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        if (string.IsNullOrEmpty(token))
        {
            token = Regex.Match(html, "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"").Groups[1].Value;
        }

        var staff = await BffStaffLogin.CreateAsync();

        using var form = new FormUrlEncodedContent(new Dictionary<string, string?>
        {
            ["Email"] = staff.Email,
            ["Password"] = BffStaffLogin.Password,
            ["TenantCode"] = staff.TenantCode,
            ["__RequestVerificationToken"] = token
        });
        var posted = await _identity.PostAsync(url, form);
        for (var i = 0; i < 8; i++)
        {
            var next = posted.Headers.Location ?? throw new InvalidOperationException(await posted.Content.ReadAsStringAsync());
            var target = next.IsAbsoluteUri ? next : new Uri(_identity.BaseAddress!, next);
            if (target.AbsoluteUri.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return target;
            }

            posted.Dispose();
            posted = await _identity.GetAsync(target);
        }

        throw new InvalidOperationException("No callback.");
    }

    private static string CookieHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? string.Join("; ", values.Select(value => value.Split(';', 2)[0]))
            : "";

    /// <summary>Records, after each request, the type of the request body stream the proxy left: a body that was
    /// buffered for a retry is a <c>FileBufferingReadStream</c>, which writes above 30 KiB to a temporary file.</summary>
    private sealed class BodyStreams : IStartupFilter
    {
        public ConcurrentQueue<(string Path, string BodyType)> Seen { get; } = new();

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, inner) =>
            {
                await inner(context);
                Seen.Enqueue((context.Request.Path.Value ?? "", context.Request.Body.GetType().Name));
            });
            next(app);
        };
    }
}
