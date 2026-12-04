using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R6: the generator every choice of the seed is drawn from, built from the seed number, a purpose name
/// and a sequence number, as the simulator's generators are (simulator R26). Never <c>Random.Shared</c>.
/// </summary>
public static class RichSeedRandom
{
    public static Random For(int seed, string purpose, long sequence) => new(DerivedSeed(seed, purpose, sequence));

    /// <summary>The first four bytes, little-endian, of SHA-256 over <c>"{seed}|{purpose}|{sequence}"</c> in UTF-8.</summary>
    private static int DerivedSeed(int seed, string purpose, long sequence)
    {
        var input = Encoding.UTF8.GetBytes(FormattableString.Invariant($"{seed}|{purpose}|{sequence}"));
        return BinaryPrimitives.ReadInt32LittleEndian(SHA256.HashData(input));
    }
}

/// <summary>Rich-demo-seed R7: the run day and the seed window, the 365 days before it.</summary>
public readonly record struct SeedWindow(DateOnly RunDay)
{
    public const int Length = 365;

    public DateOnly From => RunDay.AddDays(-Length);

    public DateOnly To => RunDay.AddDays(-1);

    public int Days => Length;

    /// <summary>The run day is the UTC day of <paramref name="now"/>.</summary>
    public static SeedWindow StartingAt(DateTimeOffset now) => new(DateOnly.FromDateTime(now.UtcDateTime));

    /// <summary>The day <paramref name="index"/> days after <see cref="From"/>; 0 is the first day, 364 the last.</summary>
    public DateOnly DayAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Length);
        return From.AddDays(index);
    }
}

/// <summary>
/// Rich-demo-seed R6, R8: the seed number (<c>RichSeed:Seed</c>) and the scale (<c>RichSeed:Scale</c>); and the
/// configured password (<c>RichSeed:Password</c>, rich-seed-outside-development R2), which the record never prints.
/// </summary>
public sealed record RichSeedSettings(int Seed, decimal Scale, string? Password = null)
{
    public const string SeedKey = "RichSeed:Seed";
    public const string ScaleKey = "RichSeed:Scale";
    public const string PasswordKey = RichSeedPassword.Key;
    public const int DefaultSeed = 2026;
    public const decimal DefaultScale = 1m;

    public static RichSeedSettings From(IConfiguration configuration)
    {
        var seed = DefaultSeed;
        var seedText = configuration[SeedKey];
        if (!string.IsNullOrWhiteSpace(seedText)
            && !int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
        {
            throw new InvalidOperationException($"{SeedKey} must be a whole number.");
        }

        var scale = DefaultScale;
        var scaleText = configuration[ScaleKey];
        if (!string.IsNullOrWhiteSpace(scaleText)
            && (!decimal.TryParse(scaleText, NumberStyles.Number, CultureInfo.InvariantCulture, out scale) || scale <= 0m))
        {
            throw new InvalidOperationException($"{ScaleKey} must be a number above 0.");
        }

        return new RichSeedSettings(seed, scale, configuration[PasswordKey]);
    }

    /// <summary>R2 of rich-seed-outside-development: the password never reaches a log, so the record does not print it.</summary>
    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append(FormattableString.Invariant($"Seed = {Seed}, Scale = {Scale}, Password = {(Password is null ? "null" : "***")}"));
        return true;
    }

    /// <summary>R8: <paramref name="baseCount"/> at scale 1, scaled and rounded, and never below one.</summary>
    public int Count(int baseCount) =>
        Math.Max(1, (int)Math.Round(baseCount * Scale, MidpointRounding.AwayFromZero));
}
