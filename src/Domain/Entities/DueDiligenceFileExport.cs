namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-file-and-register R17: the record that a due diligence file of a Customer was made: who made it, with the
/// name as it was, when, the reason the person gave, whether it had copies, how many were put in and how many were left
/// out. Written once; never changed or deleted. The file itself is not stored (R14).
/// </summary>
public class DueDiligenceFileExport : BaseAuditableEntity
{
    public const int ReasonMaxLength = 500;

    public const string ReasonMessage = "Reason is required and must be at most 500 characters.";

    private DueDiligenceFileExport()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public int MadeByUserId { get; private set; }

    public string MadeByName { get; private set; } = null!;

    public DateTimeOffset MadeAt { get; private set; }

    public string Reason { get; private set; } = null!;

    public bool WithCopies { get; private set; }

    public int CopiesIncluded { get; private set; }

    public int CopiesMissing { get; private set; }

    /// <summary>R15, R17: a file made with the reason trimmed; counts of copies only for a file with copies.</summary>
    public static DueDiligenceFileExport Record(
        int tenantId,
        int customerId,
        int madeByUserId,
        string madeByName,
        DateTimeOffset madeAt,
        string? reason,
        bool withCopies,
        int copiesIncluded,
        int copiesMissing,
        Guid? publicId = null)
    {
        if (copiesIncluded < 0 || copiesMissing < 0 || (!withCopies && (copiesIncluded > 0 || copiesMissing > 0)))
        {
            throw new DomainException("The counts of copies must be 0 or more, and 0 for a file without copies.");
        }

        return new DueDiligenceFileExport
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            MadeByUserId = madeByUserId,
            MadeByName = madeByName,
            MadeAt = madeAt,
            Reason = CustomerRestriction.Text(reason, ReasonMaxLength) ?? throw new DomainException(ReasonMessage),
            WithCopies = withCopies,
            CopiesIncluded = copiesIncluded,
            CopiesMissing = copiesMissing
        };
    }
}
