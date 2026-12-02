using Microsoft.Extensions.Configuration;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>Rich-demo-seed R6: the generator every choice of the seed is drawn from.</summary>
public static class RichSeedRandom
{
    public static Random For(int seed, string purpose, long sequence) => new(0);
}

/// <summary>Rich-demo-seed R7: the run day and the seed window, the 365 days before it.</summary>
public readonly record struct SeedWindow(DateOnly RunDay)
{
    public DateOnly From => default;

    public DateOnly To => default;

    public int Days => 0;

    public static SeedWindow StartingAt(DateTimeOffset now) => default;

    public DateOnly DayAt(int index) => default;
}

/// <summary>Rich-demo-seed R6, R8: the seed number and the scale.</summary>
public sealed record RichSeedSettings(int Seed, decimal Scale)
{
    public static RichSeedSettings From(IConfiguration configuration) => new(0, 0m);

    public int Count(int baseCount) => 0;
}
