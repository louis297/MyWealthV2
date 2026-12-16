using System.Net;
using System.Text;
using System.Text.Json;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.IdentityChecks;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.IdentityChecks;

/// <summary>Due-diligence-identity-checks R18 to R20, R38: <c>SimulatorIdentityChecks</c> against canned HTTP.</summary>
public class SimulatorIdentityChecksTests
{
    private const string Key = "test-party-api-key-0123456789abcdef";

    private static readonly IdentityCheckConnectionSettings Connection = new(
        "simulator", "Simulator", "NZ", new Uri("http://simulator:8082/"), Key, TimeoutSeconds: 1, PollMinutes: 1);

    private static readonly IdentityCheckQuestion Check = new(
        Guid.Parse("c41a1e1e-7c7c-4d55-9b53-0b8f5d3f6a11"), "Casey", null, "Ngata", new DateOnly(1992, 11, 3),
        new IdentityCheckQuestionDocument("Passport", "NZ", "LN112233", new DateOnly(2031, 6, 30)));

    private const string Answer = """
        {
          "reference": "w-IC7",
          "results": [
            { "source": "Sample credit file", "name": "Matched", "dateOfBirth": "Matched", "document": "NotChecked", "detail": null },
            { "source": "Sample passport register", "name": "Matched", "dateOfBirth": "NotMatched", "document": "Matched",
              "detail": "Sample entry." }
          ]
        }
        """;

    [Test]
    public async Task AnAnswer_IsReturnedAsGiven_AndTheCheckSendsTheIdTheNameTheDateOfBirthAndTheDocument_WithTheKey()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Answer);

        var result = await Checks(handler).CheckAsync(Connection, Check, CancellationToken.None);

        result.Failure.ShouldBeNull();
        var answer = result.Answer.ShouldNotBeNull();
        answer.Reference.ShouldBe("w-IC7");
        answer.Results.ShouldBe([
            new IdentityCheckAnswerResult("Sample credit file", "Matched", "Matched", "NotChecked", null),
            new IdentityCheckAnswerResult("Sample passport register", "Matched", "NotMatched", "Matched", "Sample entry.")
        ]);
        var sent = handler.Requests.ShouldHaveSingleItem();
        sent.Method.ShouldBe(HttpMethod.Post);
        sent.RequestUri!.AbsoluteUri.ShouldBe("http://simulator:8082/party/identity-checks/checks");
        sent.Headers.GetValues("X-Api-Key").ShouldBe([Key]);
        using var body = JsonDocument.Parse(handler.Bodies.Single());
        var root = body.RootElement;
        root.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["checkId", "firstName", "middleNames", "familyName", "dateOfBirth", "document"], ignoreOrder: true);
        root.GetProperty("checkId").GetString().ShouldBe("c41a1e1e-7c7c-4d55-9b53-0b8f5d3f6a11");
        root.GetProperty("firstName").GetString().ShouldBe("Casey");
        root.GetProperty("middleNames").ValueKind.ShouldBe(JsonValueKind.Null);
        root.GetProperty("familyName").GetString().ShouldBe("Ngata");
        root.GetProperty("dateOfBirth").GetString().ShouldBe("1992-11-03");
        var document = root.GetProperty("document");
        document.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["type", "issuingCountry", "number", "expiryDate"], ignoreOrder: true);
        (document.GetProperty("type").GetString(), document.GetProperty("issuingCountry").GetString(),
            document.GetProperty("number").GetString(), document.GetProperty("expiryDate").GetString())
            .ShouldBe(("Passport", "NZ", "LN112233", "2031-06-30"));
    }

    [Test]
    public async Task ACheckWithNoDocument_SendsNull_AndADocumentWithNoExpiry_SendsNullForIt()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "reference": "w-IC1", "results": [] }""");

        await Checks(handler).CheckAsync(Connection, Check with { Document = null }, CancellationToken.None);
        await Checks(handler).CheckAsync(
            Connection,
            Check with { Document = new IdentityCheckQuestionDocument("NationalIdentityCard", "AU", "X1", null) },
            CancellationToken.None);

        using var none = JsonDocument.Parse(handler.Bodies[0]);
        none.RootElement.GetProperty("document").ValueKind.ShouldBe(JsonValueKind.Null);
        using var card = JsonDocument.Parse(handler.Bodies[1]);
        card.RootElement.GetProperty("document").GetProperty("expiryDate").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase(HttpStatusCode.Unauthorized, IdentityCheckFailure.Unauthorized)]
    [TestCase(HttpStatusCode.ServiceUnavailable, IdentityCheckFailure.Unavailable)]
    [TestCase(HttpStatusCode.BadRequest, IdentityCheckFailure.BadResponse)]
    [TestCase(HttpStatusCode.Conflict, IdentityCheckFailure.BadResponse)]
    [TestCase(HttpStatusCode.NotFound, IdentityCheckFailure.BadResponse)]
    [TestCase(HttpStatusCode.InternalServerError, IdentityCheckFailure.BadResponse)]
    public async Task AStatus_MapsToItsFailure(HttpStatusCode status, IdentityCheckFailure expected)
    {
        var result = await Checks(new StubHandler(status, "")).CheckAsync(Connection, Check, CancellationToken.None);

        (result.Failure, result.Answer).ShouldBe(((IdentityCheckFailure?)expected, (IdentityCheckAnswer?)null));
    }

    [TestCase("not json")]
    [TestCase("")]
    [TestCase("null")]
    [TestCase("""{ "reference": "w-IC1" }""")]
    [TestCase("""{ "reference": "w-IC1", "results": null }""")]
    [TestCase("""{ "reference": "w-IC1", "results": [ null ] }""")]
    [TestCase("""{ "reference": "w-IC1", "results": [ { "source": "A", "name": 1 } ] }""")]
    [TestCase("""{ "reference": 12, "results": [] }""")]
    public async Task ABodyItCannotRead_IsABadResponse(string body)
    {
        var result = await Checks(new StubHandler(HttpStatusCode.OK, body)).CheckAsync(Connection, Check, CancellationToken.None);

        result.Failure.ShouldBe(IdentityCheckFailure.BadResponse);
    }

    [Test]
    public async Task NoAnswerWithinTheTimeout_IsATimeout()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}", delay: TimeSpan.FromSeconds(10));

        (await Checks(handler).CheckAsync(Connection, Check, CancellationToken.None)).Failure.ShouldBe(IdentityCheckFailure.Timeout);
    }

    [Test]
    public async Task ARefusedConnection_IsUnreachable()
    {
        var refused = Connection with { BaseUrl = new Uri("http://127.0.0.1:1") };
        var checks = new SimulatorIdentityChecks(new Clients(new SocketsHttpHandler()));

        (await checks.CheckAsync(refused, Check, CancellationToken.None)).Failure.ShouldBe(IdentityCheckFailure.Unreachable);
    }

    [Test]
    public async Task TheDispatcher_SendsToTheAdapterOfTheConnection_AndAConnectionItDoesNotHaveIsUnreachable()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{ "reference": "w-IC1", "results": [] }""");
        var dispatcher = new IdentityChecksDispatcher(new ConfiguredIdentityCheckConnections([Connection]), [Checks(handler)]);

        (await dispatcher.CheckAsync("simulator", Check, CancellationToken.None)).Answer.ShouldNotBeNull();
        (await dispatcher.CheckAsync("other", Check, CancellationToken.None)).Failure.ShouldBe(IdentityCheckFailure.Unreachable);
        var webApi = new IdentityChecksDispatcher(
            new ConfiguredIdentityCheckConnections([Connection with { BaseUrl = null, ApiKey = null }]), [Checks(handler)]);
        (await webApi.CheckAsync("simulator", Check, CancellationToken.None)).Failure.ShouldBe(IdentityCheckFailure.Unreachable);
        handler.Requests.Count.ShouldBe(1);
    }

    private static SimulatorIdentityChecks Checks(HttpMessageHandler handler) => new(new Clients(handler));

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
