namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A configured provider connection, of either kind.</summary>
public sealed record ProviderConnection(string Name, string Country, string? CountryName);

public enum ProviderKind
{
    Screening,
    IdentityCheck
}

/// <summary>Back-office-due-diligence BO-D10 to BO-D13: the select of a provider. "None", the configured connections,
/// and the tenant's own connection when the host no longer configures it, so the select shows what is stored.</summary>
public sealed class ProviderChoice
{
    public const string None = "";

    private const string NoneLabel = "None";

    private readonly ProviderKind _kind;
    private readonly IReadOnlyList<ProviderConnection> _connections;

    public ProviderChoice(ProviderKind kind, IReadOnlyList<ProviderConnection> connections, string? stored)
    {
        _kind = kind;
        _connections = connections;
        Value = stored ?? None;
        var options = new List<string> { None };
        options.AddRange(connections.Select(connection => connection.Name));
        if (!string.IsNullOrEmpty(stored) && !options.Contains(stored))
        {
            options.Add(stored);
        }

        Options = options;
    }

    public string Value { get; set; }

    public IReadOnlyList<string> Options { get; }

    public string Label(string? value) =>
        string.IsNullOrEmpty(value) ? NoneLabel
        : Listed(value) is not null ? value
        : $"{value} (not configured on this host)";

    /// <summary>"Holds what it is sent in …" for a connection of the list, or null. It follows the choice before it is
    /// saved.</summary>
    public string? CountryLine =>
        Listed(Value) is { } connection
            ? $"Holds what it is sent in {DueDiligenceText.Country(connection.Country, connection.CountryName)}."
            : null;

    /// <summary>The notice of a chosen connection that the host does not configure, or null.</summary>
    public string? NotConfiguredNotice =>
        !string.IsNullOrEmpty(Value) && Listed(Value) is null
            ? $"This connection is not configured on this host. No {(_kind == ProviderKind.Screening ? "screening" : "identity check")} is asked of it, and the firm is told that it has no provider. The server takes a save only with a provider of the list or None."
            : null;

    /// <summary>The sentence of a host that configures no connection of the kind, or null.</summary>
    public string? NoneConfigured =>
        _connections.Count > 0 ? null
        : _kind == ProviderKind.Screening ? "No screening connection is configured on this host."
        : "No identity check connection is configured on this host.";

    public bool IsNone => string.IsNullOrEmpty(Value);

    /// <summary>The <c>connection</c> of the body: null for "None".</summary>
    public string? ToBody() => IsNone ? null : Value;

    private ProviderConnection? Listed(string? value) =>
        _connections.FirstOrDefault(connection => connection.Name == value);
}
