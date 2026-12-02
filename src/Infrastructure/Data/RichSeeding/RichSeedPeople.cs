using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

public sealed record PlannedAdviser(string Name, string Email, bool Disabled);

public sealed record PlannedTaxProfile(TaxResidency Residency, bool IrdNumberHeld, decimal? RwtRatePercent);

public sealed record PlannedCustomer(string Name, string Email, string AdviserEmail, bool Disabled, PlannedTaxProfile? TaxProfile);

public sealed record PeoplePlan(IReadOnlyList<PlannedAdviser> Advisers, IReadOnlyList<PlannedCustomer> Customers);

/// <summary>Rich-demo-seed R9–R13: the people the rich seed creates.</summary>
public static class RichSeedPeople
{
    public static PeoplePlan Plan(RichSeedSettings settings) => new([], []);
}
