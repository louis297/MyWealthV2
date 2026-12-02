using Microsoft.Extensions.Configuration;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-demo-seed R6: every choice comes from a generator built from the seed number, a purpose and a sequence number.
public class RichSeedRandomTests
{
    [Test]
    public void SameSeedPurposeAndSequence_GiveTheSameNumbers()
    {
        Draw(2026, "names", 0).ShouldBe(Draw(2026, "names", 0));
    }

    [Test]
    public void AnotherSeedPurposeOrSequence_GivesOtherNumbers()
    {
        var first = Draw(2026, "names", 0);

        Draw(2027, "names", 0).ShouldNotBe(first);
        Draw(2026, "amounts", 0).ShouldNotBe(first);
        Draw(2026, "names", 1).ShouldNotBe(first);
    }

    private static int[] Draw(int seed, string purpose, long sequence)
    {
        var random = RichSeedRandom.For(seed, purpose, sequence);
        return Enumerable.Range(0, 8).Select(_ => random.Next()).ToArray();
    }
}

// rich-demo-seed R7: the seed window is the 365 days before the run day, the UTC day the platform side starts.
public class SeedWindowTests
{
    [Test]
    public void Window_IsThe365DaysBeforeTheRunDay()
    {
        var window = new SeedWindow(new DateOnly(2026, 12, 2));

        window.From.ShouldBe(new DateOnly(2025, 12, 2));
        window.To.ShouldBe(new DateOnly(2026, 12, 1));
        window.Days.ShouldBe(365);
    }

    [Test]
    public void RunDay_IsTheUtcDayOfTheStart()
    {
        SeedWindow.StartingAt(new DateTimeOffset(2026, 12, 2, 20, 30, 0, TimeSpan.FromHours(-5)))
            .RunDay.ShouldBe(new DateOnly(2026, 12, 3));
        SeedWindow.StartingAt(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(13)))
            .RunDay.ShouldBe(new DateOnly(2026, 12, 2));
    }

    [Test]
    public void DayAt_CountsFromTheFirstDay()
    {
        var window = new SeedWindow(new DateOnly(2026, 12, 2));

        window.DayAt(0).ShouldBe(window.From);
        window.DayAt(364).ShouldBe(window.To);
        Should.Throw<ArgumentOutOfRangeException>(() => window.DayAt(365));
        Should.Throw<ArgumentOutOfRangeException>(() => window.DayAt(-1));
    }
}

// rich-demo-seed R6, R8: the seed number and the scale come from configuration.
public class RichSeedSettingsTests
{
    [Test]
    public void NothingConfigured_UsesTheDefaults()
    {
        var settings = RichSeedSettings.From(Configuration());

        settings.Seed.ShouldBe(2026);
        settings.Scale.ShouldBe(1m);
    }

    [Test]
    public void ConfiguredValues_AreRead()
    {
        var settings = RichSeedSettings.From(Configuration(("RichSeed:Seed", "7"), ("RichSeed:Scale", "0.25")));

        settings.Seed.ShouldBe(7);
        settings.Scale.ShouldBe(0.25m);
    }

    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("many")]
    public void ScaleThatIsNotAPositiveNumber_IsRefused(string scale)
    {
        Should.Throw<InvalidOperationException>(() => RichSeedSettings.From(Configuration(("RichSeed:Scale", scale))));
    }

    [Test]
    public void SeedThatIsNotANumber_IsRefused()
    {
        Should.Throw<InvalidOperationException>(() => RichSeedSettings.From(Configuration(("RichSeed:Seed", "abc"))));
    }

    [TestCase(1, 24, 24)]
    [TestCase(0.5, 24, 12)]
    [TestCase(0.125, 24, 3)]
    [TestCase(0.01, 24, 1)]
    [TestCase(2, 24, 48)]
    public void Count_ScalesABaseCountAndNeverGoesBelowOne(decimal scale, int baseCount, int expected)
    {
        new RichSeedSettings(2026, scale).Count(baseCount).ShouldBe(expected);
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();
}
