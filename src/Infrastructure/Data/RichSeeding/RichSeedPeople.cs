using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Interest;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

public sealed record PlannedAdviser(string Name, string Email, bool Disabled);

public sealed record PlannedTaxProfile(TaxResidency Residency, bool IrdNumberHeld, decimal? RwtRatePercent);

public sealed record PlannedCustomer(string Name, string Email, string AdviserEmail, bool Disabled, PlannedTaxProfile? TaxProfile);

public sealed record PeoplePlan(IReadOnlyList<PlannedAdviser> Advisers, IReadOnlyList<PlannedCustomer> Customers);

/// <summary>Rich-demo-seed R9–R13: the people the rich seed creates.</summary>
public static class RichSeedPeople
{
    public const string SecondAdviserEmail = "rich-adviser-2@localhost";
    public const string DisabledAdviserEmail = "rich-adviser-3@localhost";

    /// <summary>R10: base counts at scale 1. The disabled Adviser always has exactly two, both disabled (R12).</summary>
    private const int DemoAdviserCustomers = 20;
    private const int FirstAdviserCustomers = 2;
    private const int DisabledCustomers = 2;

    private static readonly PlannedAdviser[] Advisers =
    [
        new("Aroha Te Rangi", RichSeed.MarkerEmail, false),
        new("Michael Chen", SecondAdviserEmail, false),
        new("Priya Raman", DisabledAdviserEmail, true)
    ];

    /// <summary>R11: always taken first, so every scale shows them.</summary>
    private static readonly string[] EdgeNames =
    [
        "Maximilian Alexander Fitzgerald-Montgomery Worthington-Smythe III",
        "Tāne Ngāwhika",
        "Siobhán O'Connor",
        "陈美玲",
        "Hannah Lee-Whitaker"
    ];

    /// <summary>R11: the rest, shuffled by the generator.</summary>
    private static readonly string[] OtherNames =
    [
        "James Wilson", "Olivia Brown", "Noah Taylor", "Charlotte Smith", "William Jones", "Amelia Williams",
        "Oliver Thompson", "Isla Walker", "Jack Harris", "Ruby Martin", "Leo Anderson", "Mia Robinson",
        "Hemi Parata", "Mere Tūhoe", "Sione Fifita", "Ana Tupou", "Raj Patel", "Ananya Sharma",
        "Wei Zhang", "Yuki Tanaka", "Min-jun Kim", "Lucas García", "Sofía Martínez", "Liam O'Brien",
        "Emma Johansson", "Lars Nielsen", "Chloe Dubois", "Mateo Rossi", "Grace Campbell", "Ethan Stewart"
    ];

    /// <summary>R13: each withholding kind a profile can give, the elective RWT rates first.</summary>
    private static readonly PlannedTaxProfile[] TaxProfiles =
    [
        .. WithholdingRates.Elective.Select(rate => new PlannedTaxProfile(TaxResidency.NewZealand, true, rate)),
        new(TaxResidency.NewZealand, true, null),
        new(TaxResidency.NewZealand, false, null),
        new(TaxResidency.Overseas, false, null)
    ];

    public static PeoplePlan Plan(RichSeedSettings settings)
    {
        var owners = Enumerable.Repeat(DevelopmentIdentitySeeder.AdviserEmail, settings.Count(DemoAdviserCustomers))
            .Concat(Enumerable.Repeat(RichSeed.MarkerEmail, settings.Count(FirstAdviserCustomers)))
            .Concat(Enumerable.Repeat(DisabledAdviserEmail, DisabledCustomers))
            .ToList();

        var names = Names(settings, owners.Count);
        var customers = new List<PlannedCustomer>(owners.Count);
        var profiles = 0;
        for (var index = 0; index < owners.Count; index++)
        {
            // R13: two in every three.
            PlannedTaxProfile? profile = index % 3 == 2 ? null : TaxProfiles[profiles++ % TaxProfiles.Length];
            customers.Add(new PlannedCustomer(
                names[index],
                $"rich-customer-{index + 1:00}@localhost",
                owners[index],
                owners[index] == DisabledAdviserEmail,
                profile));
        }

        return new PeoplePlan(Advisers, customers);
    }

    private static List<string> Names(RichSeedSettings settings, int count)
    {
        var random = RichSeedRandom.For(settings.Seed, "customer-names", 0);
        var others = OtherNames.ToArray();
        random.Shuffle(others);
        var names = EdgeNames.Concat(others).ToList();
        if (count > names.Count)
        {
            // Past the list, a number keeps each name unique.
            names.AddRange(Enumerable.Range(names.Count, count - names.Count).Select(index => $"{others[index % others.Length]} {index}"));
        }

        return names.Take(count).ToList();
    }
}
