using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Period-close R9: the record of one change of a Tenant's close date: its kind, the date before and after, the note,
/// the person and the platform time. Built only by <see cref="Tenant.ChangeCloseDate"/>; never changed.
/// </summary>
public class CloseDateChange : BaseAuditableEntity
{
    private CloseDateChange()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public CloseDateChangeKind Kind { get; private set; }

    public DateOnly? ClosedThroughBefore { get; private set; }

    public DateOnly? ClosedThroughAfter { get; private set; }

    public string? Note { get; private set; }

    public int ChangedByUserId { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    internal static CloseDateChange Record(
        int tenantId,
        CloseDateChangeKind kind,
        DateOnly? before,
        DateOnly? after,
        string? note,
        int changedByUserId,
        DateTimeOffset changedAt) => new()
    {
        PublicId = Guid.NewGuid(),
        TenantId = tenantId,
        Kind = kind,
        ClosedThroughBefore = before,
        ClosedThroughAfter = after,
        Note = note,
        ChangedByUserId = changedByUserId,
        ChangedAt = changedAt
    };
}
