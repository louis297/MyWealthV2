using System.Globalization;
using Microsoft.Extensions.Configuration;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Infrastructure.Screening;

/// <summary>Which host reads the configuration: only <c>worker</c> holds the URL and the secret
/// (docs/features/due-diligence-screening.md R5).</summary>
public enum ScreeningConnectionHost
{
    WebApi,
    Worker
}

/// <summary>One configured screening connection (R5). <see cref="BaseUrl"/> and <see cref="ApiKey"/> are set only on
/// <c>worker</c>.</summary>
public sealed record ScreeningConnectionSettings(
    string Name,
    string Adapter,
    string Country,
    Uri? BaseUrl,
    string? ApiKey,
    int TimeoutSeconds,
    int PollMinutes);

/// <summary>
/// Reads <c>ScreeningConnections:{name}</c> (R5). Throws <see cref="InvalidOperationException"/> on a bad entry, so a
/// host that calls it before <c>Build()</c> stops before it listens. Reads the configuration, never the environment
/// name (ADR 0021 rule 3). A name follows the rule of a bank connection name.
/// </summary>
public static class ScreeningConnectionsConfiguration
{
    public const string SectionName = "ScreeningConnections";
    public const string SimulatorAdapter = "Simulator";
    public const int DefaultTimeoutSeconds = 10;
    public const int DefaultPollMinutes = 1;

    /// <summary>Every value divides an hour, so every run starts on the same minutes of each hour.</summary>
    public static readonly IReadOnlyList<int> AllowedPollMinutes = [1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30, 60];

    public static IReadOnlyList<ScreeningConnectionSettings> Read(IConfiguration configuration, ScreeningConnectionHost host)
    {
        var result = new List<ScreeningConnectionSettings>();
        foreach (var section in configuration.GetSection(SectionName).GetChildren())
        {
            var name = section.Key;
            if (!BankConnectionName.IsValid(name))
            {
                throw Bad(name, "the name must be 1 to 50 characters: a lower-case letter, then lower-case letters, digits and hyphens");
            }

            if (!string.Equals(section["Adapter"], SimulatorAdapter, StringComparison.Ordinal))
            {
                throw Bad(name, $"Adapter must be {SimulatorAdapter}");
            }

            var country = section["Country"];
            if (!Countries.IsKnown(country))
            {
                throw Bad(name, "Country must be a country code, such as NZ");
            }

            if (host == ScreeningConnectionHost.WebApi)
            {
                result.Add(new ScreeningConnectionSettings(
                    name, SimulatorAdapter, country!, null, null, DefaultTimeoutSeconds, DefaultPollMinutes));
                continue;
            }

            if (!Uri.TryCreate(section["BaseUrl"], UriKind.Absolute, out var baseUrl)
                || baseUrl.Scheme is not ("http" or "https"))
            {
                throw Bad(name, "BaseUrl must be an absolute http or https URL");
            }

            var apiKey = section["ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw Bad(name, "ApiKey must be set");
            }

            var timeoutSeconds = ReadInteger(section, name, "TimeoutSeconds", DefaultTimeoutSeconds);
            if (timeoutSeconds is < 1 or > 60)
            {
                throw Bad(name, "TimeoutSeconds must be an integer from 1 to 60");
            }

            var pollMinutes = ReadInteger(section, name, "PollMinutes", DefaultPollMinutes);
            if (!AllowedPollMinutes.Contains(pollMinutes))
            {
                throw Bad(name, $"PollMinutes must be one of {string.Join(", ", AllowedPollMinutes)}");
            }

            result.Add(new ScreeningConnectionSettings(
                name, SimulatorAdapter, country!, baseUrl, apiKey, timeoutSeconds, pollMinutes));
        }

        return result.OrderBy(entry => entry.Name, StringComparer.Ordinal).ToList();
    }

    private static int ReadInteger(IConfigurationSection section, string name, string key, int defaultValue)
    {
        var value = section[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw Bad(name, $"{key} must be an integer");
    }

    private static InvalidOperationException Bad(string name, string problem) =>
        new($"{SectionName}:{name} is not valid: {problem}.");
}

/// <summary>The configured connections, as the Application sees them.</summary>
public sealed class ConfiguredScreeningConnections(IReadOnlyList<ScreeningConnectionSettings> settings) : IScreeningConnections
{
    public IReadOnlyList<ScreeningConnectionSettings> Settings { get; } = settings;

    public IReadOnlyList<ScreeningConnectionInfo> All { get; } = settings
        .OrderBy(entry => entry.Name, StringComparer.Ordinal)
        .Select(entry => new ScreeningConnectionInfo(entry.Name, entry.Adapter, entry.Country))
        .ToList();

    public bool IsConfigured(string? name) => Find(name) is not null;

    public ScreeningConnectionInfo? Find(string? name) => All.FirstOrDefault(entry => entry.Name == name);
}
