namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A configured provider connection, of either kind.</summary>
public sealed record ProviderConnection(string Name, string Country, string? CountryName);

public enum ProviderKind
{
    Screening,
    IdentityCheck
}

/// <summary>Back-office-due-diligence BO-D10 to BO-D13: the select of a provider. "None", the configured connections,
/// and the tenant's own connection when the host no longer configures it.</summary>
public sealed class ProviderChoice
{
    public const string None = "";

    public ProviderChoice(ProviderKind kind, IReadOnlyList<ProviderConnection> connections, string? stored)
    {
    }

    public string Value { get; set; } = None;

    public IReadOnlyList<string> Options => [];

    public string Label(string? value) => "";

    /// <summary>"Holds what it is sent in …" for a connection of the list, or null.</summary>
    public string? CountryLine => null;

    /// <summary>The notice of a chosen connection that the host does not configure, or null.</summary>
    public string? NotConfiguredNotice => null;

    /// <summary>The sentence of a host that configures no connection of the kind, or null.</summary>
    public string? NoneConfigured => null;

    /// <summary>The <c>connection</c> of the body: null for "None".</summary>
    public string? ToBody() => null;
}
