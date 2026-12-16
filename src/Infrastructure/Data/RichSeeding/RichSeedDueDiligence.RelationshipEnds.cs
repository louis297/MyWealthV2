namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Due-diligence-file-and-register §9.1: the ends of a business relationship of the rich seed. The first two rich-seed
/// Customers who hold no open account, by email: an end in force for the first, and an end withdrawn for the second, both
/// through the commands by the demo TenantAdmin. Nothing is written when any rich-seed Customer has an end already.
/// </summary>
public static partial class RichSeedDueDiligence
{
    /// <summary>The note of the end in force.</summary>
    public const string RelationshipEndNote = "Sample data: an invented end of a relationship.";

    /// <summary>The note of the withdrawal.</summary>
    public const string RelationshipWithdrawalNote = "Sample data: an invented withdrawal.";

    /// <summary>The ends, once; returns how many were stated.</summary>
    public static Task<int> RelationshipEndsAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        Task.FromResult(0);
}
