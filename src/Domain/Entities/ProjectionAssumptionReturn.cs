namespace MyWealthV2.Domain.Entities;

/// <summary>Goal-projections R7, R8: the return of a year, after fees and tax, that a version of the projection assumptions gives
/// for a risk profile. The name is that of the firm's list when the version was written, and it stays (R10).</summary>
public class ProjectionAssumptionReturn
{
    private ProjectionAssumptionReturn()
    {
    }

    public int VersionId { get; private set; }

    /// <summary>The place in the order sent, from 0.</summary>
    public int Position { get; private set; }

    public int TenantId { get; private set; }

    public string ProfileName { get; private set; } = null!;

    public decimal ReturnPercent { get; private set; }

    internal static ProjectionAssumptionReturn Create(int tenantId, int position, string profileName, decimal returnPercent) =>
        new() { TenantId = tenantId, Position = position, ProfileName = profileName, ReturnPercent = returnPercent };
}
