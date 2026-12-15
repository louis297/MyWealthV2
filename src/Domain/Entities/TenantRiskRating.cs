using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>Due-diligence-decision R23: a stored row of the risk ratings of a <see cref="Tenant"/>, at its position.</summary>
public class TenantRiskRating
{
    private TenantRiskRating()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>0 for the first rating of the list.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = null!;

    public RiskBand Band { get; private set; }

    /// <summary>Due-diligence-enhanced R33.</summary>
    public bool RequiresEnhanced { get; private set; }

    /// <summary>Due-diligence-review R31.</summary>
    public int? ReviewMonths { get; private set; }

    public RiskRating Rating => new(Name, Band) { RequiresEnhanced = RequiresEnhanced, ReviewMonths = ReviewMonths };

    internal static TenantRiskRating Create(int position, RiskRating rating) =>
        new()
        {
            Position = position,
            Name = rating.Name,
            Band = rating.Band,
            RequiresEnhanced = rating.RequiresEnhanced,
            ReviewMonths = rating.ReviewMonths
        };
}
