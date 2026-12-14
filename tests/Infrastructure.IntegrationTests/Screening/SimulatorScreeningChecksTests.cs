using System.Net;
using System.Text;
using System.Text.Json;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Screening;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.Screening;

/// <summary>Due-diligence-screening R18 to R20, R49: <c>SimulatorScreeningChecks</c> against canned HTTP.</summary>
public class SimulatorScreeningChecksTests
{
    private const string Key = "test-party-api-key-0123456789abcdef";

    private static readonly ScreeningConnectionSettings Connection = new(
        "simulator", "Simulator", "NZ", new Uri("http://simulator:8082/"), Key, TimeoutSeconds: 1, PollMinutes: 1);

    private static readonly ScreeningCheck Check = new(
        Guid.Parse("5f0c1e1e-7c7c-4d55-9b53-0b8f5d3f6a11"), "Jordan", "Mere", "Lee", new DateOnly(1984, 3, 17));

    private const string Answer = """
        {
          "reference": "w-SC12",
          "hits": [
            { "id": "w-SE3", "kind": "PoliticallyExposedPerson", "name": "Sam Rivers", "dateOfBirth": "1961-05-02",
              "country": null, "listName": "Sample list of prominent public functions",
              "detail": "Sample entry: a former deputy minister.", "score": 40 },
            { "id": "w-SE4", "kind": "Sanctions", "name": "Sam Rivers", "listName": "Sample consolidated list" }
          ],
          "more": true
        }
        """;

    [Test]
    public async Task AnAnswer_IsReturnedAsGiven_AndTheCheckSendsTheIdNameAndDateOfBirthOnly_WithTheKey()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Answer);

        var result = await Checks(handler).ScreenAsync(Connection, Check, CancellationToken.None);

        result.Failure.ShouldBeNull();
        var answer = result.Answer.ShouldNotBeNull();
        (answer.Reference, answer.More).ShouldBe(("w-SC12", true));
        answer.Hits.ShouldBe([
            new ScreeningAnswerHit("w-SE3", "PoliticallyExposedPerson", "Sam Rivers", "1961-05-02", null,
                "Sample list of prominent public functions", "Sample entry: a former deputy minister.", 40),
            new ScreeningAnswerHit("w-SE4", "Sanctions", "Sam Rivers", null, null, "Sample consolidated list", null, null)
        ]);
        var sent = handler.Requests.ShouldHaveSingleItem();
        sent.Method.ShouldBe(HttpMethod.Post);
        sent.RequestUri!.AbsoluteUri.ShouldBe("http://simulator:8082/party/screening/checks");
        sent.Headers.GetValues("X-Api-Key").ShouldBe([Key]);
        using var body = JsonDocument.Parse(handler.Bodies.Single());
        var root = body.RootElement;
        root.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["checkId", "firstName", "middleNames", "familyName", "dateOfBirth"], ignoreOrder: true);
        root.GetProperty("checkId").GetString().ShouldBe("5f0c1e1e-7c7c-4d55-9b53-0b8f5d3f6a11");
        root.GetProperty("firstName").GetString().ShouldBe("Jordan");
        root.GetProperty("middleNames").GetString().ShouldBe("Mere");
        root.GetProperty("familyName").GetString().ShouldBe("Lee");
        root.GetProperty("dateOfBirth").GetString().ShouldBe("1984-03-17");
    }

    [Test]
    public async Task ACheckWithoutAFirstName_SendsNull()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "reference": "w-SC1", "hits": [], "more": false }""");

        await Checks(handler).ScreenAsync(Connection, Check with { FirstName = null, MiddleNames = null }, CancellationToken.None);

        using var body = JsonDocument.Parse(handler.Bodies.Single());
        body.RootElement.GetProperty("firstName").ValueKind.ShouldBe(JsonValueKind.Null);
        body.RootElement.GetProperty("middleNames").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AnAnswerWithoutMore_IsNotMore()
    {
        var result = await Checks(new StubHandler(HttpStatusCode.OK, """{ "reference": "w-SC1", "hits": [] }"""))
            .ScreenAsync(Connection, Check, CancellationToken.None);

        result.Answer.ShouldNotBeNull().More.ShouldBeFalse();
    }

    [TestCase(HttpStatusCode.Unauthorized, ScreeningFailure.Unauthorized)]
    [TestCase(HttpStatusCode.ServiceUnavailable, ScreeningFailure.Unavailable)]
    [TestCase(HttpStatusCode.BadRequest, ScreeningFailure.BadResponse)]
    [TestCase(HttpStatusCode.Conflict, ScreeningFailure.BadResponse)]
    [TestCase(HttpStatusCode.NotFound, ScreeningFailure.BadResponse)]
    [TestCase(HttpStatusCode.InternalServerError, ScreeningFailure.BadResponse)]
    public async Task AStatus_MapsToItsFailure(HttpStatusCode status, ScreeningFailure expected)
    {
        var result = await Checks(new StubHandler(status, "")).ScreenAsync(Connection, Check, CancellationToken.None);

        (result.Failure, result.Answer).ShouldBe(((ScreeningFailure?)expected, (ScreeningAnswer?)null));
    }

    [TestCase("not json")]
    [TestCase("")]
    [TestCase("null")]
    [TestCase("""{ "reference": "w-SC1" }""")]
    [TestCase("""{ "reference": "w-SC1", "hits": null }""")]
    [TestCase("""{ "reference": "w-SC1", "hits": [ null ] }""")]
    [TestCase("""{ "reference": "w-SC1", "hits": [ { "id": "w-SE1", "score": "high" } ] }""")]
    [TestCase("""{ "reference": "w-SC1", "hits": [ { "id": "w-SE1", "score": 40.5 } ] }""")]
    [TestCase("""{ "reference": 12, "hits": [] }""")]
    public async Task ABodyItCannotRead_IsABadResponse(string body)
    {
        var result = await Checks(new StubHandler(HttpStatusCode.OK, body)).ScreenAsync(Connection, Check, CancellationToken.None);

        result.Failure.ShouldBe(ScreeningFailure.BadResponse);
    }

    [Test]
    public async Task NoAnswerWithinTheTimeout_IsATimeout()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}", delay: TimeSpan.FromSeconds(10));

        (await Checks(handler).ScreenAsync(Connection, Check, CancellationToken.None)).Failure.ShouldBe(ScreeningFailure.Timeout);
    }

    [Test]
    public async Task ARefusedConnection_IsUnreachable()
    {
        var refused = Connection with { BaseUrl = new Uri("http://127.0.0.1:1") };
        var checks = new SimulatorScreeningChecks(new Clients(new SocketsHttpHandler()));

        (await checks.ScreenAsync(refused, Check, CancellationToken.None)).Failure.ShouldBe(ScreeningFailure.Unreachable);
    }

    [Test]
    public async Task TheDispatcher_SendsToTheAdapterOfTheConnection_AndAConnectionItDoesNotHaveIsUnreachable()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "reference": "w-SC1", "hits": [], "more": false }""");
        var dispatcher = new ScreeningChecksDispatcher(new ConfiguredScreeningConnections([Connection]), [Checks(handler)]);

        (await dispatcher.ScreenAsync("simulator", Check, CancellationToken.None)).Answer.ShouldNotBeNull();
        (await dispatcher.ScreenAsync("other", Check, CancellationToken.None)).Failure.ShouldBe(ScreeningFailure.Unreachable);
        var webApi = new ScreeningChecksDispatcher(
            new ConfiguredScreeningConnections([Connection with { BaseUrl = null, ApiKey = null }]), [Checks(handler)]);
        (await webApi.ScreenAsync("simulator", Check, CancellationToken.None)).Failure.ShouldBe(ScreeningFailure.Unreachable);
        handler.Requests.Count.ShouldBe(1);
    }

    private static SimulatorScreeningChecks Checks(HttpMessageHandler handler) => new(new Clients(handler));

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class StubHandler(HttpStatusCode status, string body, TimeSpan? delay = null) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            if (delay is not null)
            {
                await Task.Delay(delay.Value, cancellationToken);
            }

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
