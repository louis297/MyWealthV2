using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Infrastructure.IdentityChecks;

/// <summary>An adapter of the port <see cref="IIdentityChecks"/>, chosen by the adapter its connection names (ADR 0021
/// rule 3).</summary>
public interface IIdentityChecksAdapter
{
    string Adapter { get; }

    Task<IdentityCheckCallResult> CheckAsync(
        IdentityCheckConnectionSettings connection,
        IdentityCheckQuestion check,
        CancellationToken cancellationToken);
}

/// <summary>
/// The identity check adapter for <c>Adapter = Simulator</c> (docs/features/due-diligence-identity-checks.md R18 to
/// R20, R38): one check at the simulator's identity check provider, with the connection's key and timeout. It keeps
/// its own wire types (ADR 0021, no shared contracts) and logs nothing: every failure comes back as a result (R46).
/// </summary>
public sealed class SimulatorIdentityChecks(IHttpClientFactory httpClients) : IIdentityChecksAdapter
{
    public const string HttpClientName = "identity-checks-simulator";
    public const string ApiKeyHeader = "X-Api-Key";

    private static readonly JsonSerializerOptions Json = new();

    public string Adapter => IdentityCheckConnectionsConfiguration.SimulatorAdapter;

    public async Task<IdentityCheckCallResult> CheckAsync(
        IdentityCheckConnectionSettings connection,
        IdentityCheckQuestion check,
        CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(
            HttpMethod.Post, $"{connection.BaseUrl!.ToString().TrimEnd('/')}/party/identity-checks/checks");
        message.Content = JsonContent.Create(
            new WireCheck(
                check.CheckId.ToString(),
                check.FirstName,
                check.MiddleNames,
                check.FamilyName,
                Day(check.DateOfBirth),
                check.Document is { } document
                    ? new WireDocument(
                        document.Type,
                        document.IssuingCountry,
                        document.Number,
                        document.ExpiryDate is { } expiry ? Day(expiry) : null)
                    : null),
            options: Json);
        message.Headers.Add(ApiKeyHeader, connection.ApiKey);
        var http = httpClients.CreateClient(HttpClientName);
        http.Timeout = Timeout.InfiniteTimeSpan;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(connection.TimeoutSeconds));
        string body;
        try
        {
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return IdentityCheckCallResult.Failed(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => IdentityCheckFailure.Unauthorized,
                    HttpStatusCode.ServiceUnavailable => IdentityCheckFailure.Unavailable,
                    _ => IdentityCheckFailure.BadResponse
                });
            }

            body = await response.Content.ReadAsStringAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return IdentityCheckCallResult.Failed(IdentityCheckFailure.Timeout);
        }
        catch (HttpRequestException)
        {
            return IdentityCheckCallResult.Failed(IdentityCheckFailure.Unreachable);
        }

        // R20: what the adapter cannot read is a bad response; whether the answer can be stored is the platform's.
        var answer = Read(body);
        return answer is { Results: { } results } && results.All(result => result is not null)
            ? IdentityCheckCallResult.Answered(new IdentityCheckAnswer(
                answer.Reference,
                results.Select(result => new IdentityCheckAnswerResult(
                        result!.Source, result.Name, result.DateOfBirth, result.Document, result.Detail))
                    .ToList()))
            : IdentityCheckCallResult.Failed(IdentityCheckFailure.BadResponse);
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static WireAnswer? Read(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<WireAnswer>(body, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record WireCheck(
        [property: JsonPropertyName("checkId")] string CheckId,
        [property: JsonPropertyName("firstName")] string? FirstName,
        [property: JsonPropertyName("middleNames")] string? MiddleNames,
        [property: JsonPropertyName("familyName")] string FamilyName,
        [property: JsonPropertyName("dateOfBirth")] string DateOfBirth,
        [property: JsonPropertyName("document")] WireDocument? Document);

    private sealed record WireDocument(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("issuingCountry")] string? IssuingCountry,
        [property: JsonPropertyName("number")] string Number,
        [property: JsonPropertyName("expiryDate")] string? ExpiryDate);

    private sealed record WireAnswer(
        [property: JsonPropertyName("reference")] string? Reference,
        [property: JsonPropertyName("results")] List<WireResult?>? Results);

    private sealed record WireResult(
        [property: JsonPropertyName("source")] string? Source,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("dateOfBirth")] string? DateOfBirth,
        [property: JsonPropertyName("document")] string? Document,
        [property: JsonPropertyName("detail")] string? Detail);
}

/// <summary>ADR 0021 rule 3: sends a check to the adapter its connection names; a connection or an adapter this host
/// does not have is <c>Unreachable</c>.</summary>
public sealed class IdentityChecksDispatcher(
    ConfiguredIdentityCheckConnections connections,
    IEnumerable<IIdentityChecksAdapter> adapters) : IIdentityChecks
{
    public Task<IdentityCheckCallResult> CheckAsync(string connection, IdentityCheckQuestion check, CancellationToken cancellationToken)
    {
        var settings = connections.Settings.FirstOrDefault(entry => entry.Name == connection);
        var adapter = settings is null ? null : adapters.FirstOrDefault(entry => entry.Adapter == settings.Adapter);
        return adapter is null || settings!.BaseUrl is null
            ? Task.FromResult(IdentityCheckCallResult.Failed(IdentityCheckFailure.Unreachable))
            : adapter.CheckAsync(settings, check, cancellationToken);
    }
}
