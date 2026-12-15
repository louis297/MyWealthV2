using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The last send of one identity check connection (docs/features/due-diligence-identity-checks.md R22; ADR 0021 rule
/// 16): when a send last succeeded, when one last failed and how. Platform data: no tenant.
/// </summary>
public class IdentityCheckConnectionState
{
    public const int ConnectionMaxLength = 50;

    private IdentityCheckConnectionState()
    {
    }

    public string Connection { get; private set; } = string.Empty;

    public DateTimeOffset? LastSucceededAt { get; private set; }

    public DateTimeOffset? LastFailedAt { get; private set; }

    public IdentityCheckFailure? LastFailure { get; private set; }

    /// <summary>A connection before its first send.</summary>
    public static IdentityCheckConnectionState Start(string connection) => new() { Connection = connection };

    /// <summary>R22: a send was answered and stored. The last failure stays, so a reader can tell which came later.</summary>
    public void Succeeded(DateTimeOffset at) => LastSucceededAt = at.ToUniversalTime();

    /// <summary>R22: a send failed. The last success stays.</summary>
    public void Failed(IdentityCheckFailure failure, DateTimeOffset at)
    {
        LastFailure = failure;
        LastFailedAt = at.ToUniversalTime();
    }
}
