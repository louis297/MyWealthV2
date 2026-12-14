using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>An adapter of the port <see cref="IScreeningChecks"/>, chosen by the adapter its connection names (ADR 0021
/// rule 3).</summary>
public interface IScreeningChecksAdapter
{
    string Adapter { get; }

    Task<ScreeningCheckResult> ScreenAsync(
        ScreeningConnectionSettings connection,
        ScreeningCheck check,
        CancellationToken cancellationToken);
}

/// <summary>
/// The screening adapter for <c>Adapter = Simulator</c> (docs/features/due-diligence-screening.md R18 to R20, R49):
/// one check at the simulator's screening provider, with the connection's key and timeout. It keeps its own wire types
/// (ADR 0021, no shared contracts) and logs nothing: every failure comes back as a result (R57).
/// </summary>
public sealed class SimulatorScreeningChecks(IHttpClientFactory httpClients) : IScreeningChecksAdapter
{
    public const string HttpClientName = "screening-checks-simulator";
    public const string ApiKeyHeader = "X-Api-Key";

    private static readonly JsonSerializerOptions Json = new();

    public string Adapter => ScreeningConnectionsConfiguration.SimulatorAdapter;

    public async Task<ScreeningCheckResult> ScreenAsync(
        ScreeningConnectionSettings connection,
        ScreeningCheck check,
        CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(
            HttpMethod.Post, $"{connection.BaseUrl!.ToString().TrimEnd('/')}/party/screening/checks");
        message.Content = JsonContent.Create(
            new WireCheck(
                check.CheckId.ToString(),
                check.FirstName,
                check.MiddleNames,
                check.FamilyName,
                check.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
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
                return ScreeningCheckResult.Failed(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => ScreeningFailure.Unauthorized,
                    HttpStatusCode.ServiceUnavailable => ScreeningFailure.Unavailable,
                    _ => ScreeningFailure.BadResponse
                });
            }

            body = await response.Content.ReadAsStringAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ScreeningCheckResult.Failed(ScreeningFailure.Timeout);
        }
        catch (HttpRequestException)
        {
            return ScreeningCheckResult.Failed(ScreeningFailure.Unreachable);
        }

        // R20: what the adapter cannot read is a bad response; whether the answer can be stored is the platform's.
        var answer = Read(body);
        return answer is { Hits: { } hits } && hits.All(hit => hit is not null)
            ? ScreeningCheckResult.Answered(new ScreeningAnswer(
                answer.Reference,
                hits.Select(hit => new ScreeningAnswerHit(
                        hit!.Id, hit.Kind, hit.Name, hit.DateOfBirth, hit.Country, hit.ListName, hit.Detail, hit.Score))
                    .ToList(),
                answer.More ?? false))
            : ScreeningCheckResult.Failed(ScreeningFailure.BadResponse);
    }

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
        [property: JsonPropertyName("dateOfBirth")] string DateOfBirth);

    private sealed record WireAnswer(
        [property: JsonPropertyName("reference")] string? Reference,
        [property: JsonPropertyName("hits")] List<WireHit?>? Hits,
        [property: JsonPropertyName("more")] bool? More);

    private sealed record WireHit(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("kind")] string? Kind,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("dateOfBirth")] string? DateOfBirth,
        [property: JsonPropertyName("country")] string? Country,
        [property: JsonPropertyName("listName")] string? ListName,
        [property: JsonPropertyName("detail")] string? Detail,
        [property: JsonPropertyName("score")] int? Score);
}

/// <summary>ADR 0021 rule 3: sends a check to the adapter its connection names; a connection or an adapter this host
/// does not have is <c>Unreachable</c>.</summary>
public sealed class ScreeningChecksDispatcher(
    ConfiguredScreeningConnections connections,
    IEnumerable<IScreeningChecksAdapter> adapters) : IScreeningChecks
{
    public Task<ScreeningCheckResult> ScreenAsync(string connection, ScreeningCheck check, CancellationToken cancellationToken)
    {
        var settings = connections.Settings.FirstOrDefault(entry => entry.Name == connection);
        var adapter = settings is null ? null : adapters.FirstOrDefault(entry => entry.Adapter == settings.Adapter);
        return adapter is null || settings!.BaseUrl is null
            ? Task.FromResult(ScreeningCheckResult.Failed(ScreeningFailure.Unreachable))
            : adapter.ScreenAsync(settings, check, cancellationToken);
    }
}
