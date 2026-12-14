using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The last send of one screening connection (docs/features/due-diligence-screening.md R23; ADR 0021 rule 16): when a
/// send last succeeded, when one last failed and how. Platform data: no tenant.
/// </summary>
public class ScreeningConnectionState
{
    public const int ConnectionMaxLength = 50;

    private ScreeningConnectionState()
    {
    }

    public string Connection { get; private set; } = string.Empty;

    public DateTimeOffset? LastSucceededAt { get; private set; }

    public DateTimeOffset? LastFailedAt { get; private set; }

    public ScreeningFailure? LastFailure { get; private set; }

    /// <summary>A connection before its first send.</summary>
    public static ScreeningConnectionState Start(string connection) => new() { Connection = connection };

    public void Succeeded(DateTimeOffset at)
    {
    }

    public void Failed(ScreeningFailure failure, DateTimeOffset at)
    {
    }
}
