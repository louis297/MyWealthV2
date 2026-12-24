using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Portfolio-purpose R12 to R14, R18 to R20, R28: <see cref="Portfolio.StatePurpose"/> and
/// <see cref="Portfolio.MatchFor"/>.</summary>
public class PortfolioPurposeTests
{
    private const string ProfilesMessage =
        "SuitedProfiles must name risk profiles of the firm's current risk questionnaire, each once.";

    private static readonly DateTimeOffset At = new(2026, 12, 23, 2, 10, 0, TimeSpan.Zero);

    private static readonly PurposeAuthor Alex = new(9, "Alex Adviser");

    private static readonly string[] FirmList = ["Defensive", "Conservative", "Balanced", "Growth", "Aggressive"];

    [Test]
    public void NewPortfolio_HasNoPurposeStated()
    {
        var portfolio = Model();

        ShouldHaveNone(portfolio);
        portfolio.PurposeStatedAt.ShouldBeNull();
    }

    [Test]
    public void StatePurpose_StoresTheThreeTrimmed_WithTheTimeAndThePortfoliosTenant()
    {
        var portfolio = Model(tenantId: 7);

        portfolio.StatePurpose("  Shares and bonds. ", " Moderate growth over ten years. ", [" Balanced ", "Growth"], At);

        portfolio.HasPurpose.ShouldBeTrue();
        portfolio.Description.ShouldBe("Shares and bonds.");
        portfolio.Objective.ShouldBe("Moderate growth over ten years.");
        Names(portfolio).ShouldBe(["Balanced", "Growth"]);
        portfolio.SuitedProfiles.ShouldAllBe(row => row.TenantId == 7);
        portfolio.PurposeStatedAt.ShouldBe(At);
    }

    [Test]
    public void ASecondStatement_ReplacesTheThree()
    {
        var portfolio = Model();
        portfolio.StatePurpose("Shares and bonds.", "Moderate growth.", ["Balanced", "Growth"], At);

        portfolio.StatePurpose(null, "High growth.", ["Aggressive", "GROWTH"], At.AddDays(1));

        portfolio.Description.ShouldBeNull();
        portfolio.Objective.ShouldBe("High growth.");
        Names(portfolio).ShouldBe(["Aggressive", "GROWTH"]);
        portfolio.PurposeStatedAt.ShouldBe(At.AddDays(1));
    }

    [Test]
    public void AStatementThatClearsAllThree_SetsTheTimeToo()
    {
        var portfolio = Model();
        portfolio.StatePurpose("Shares and bonds.", "Moderate growth.", ["Balanced"], At);

        portfolio.StatePurpose("", "   ", [], At.AddDays(1));

        ShouldHaveNone(portfolio);
        portfolio.PurposeStatedAt.ShouldBe(At.AddDays(1));
    }

    // R20: the person goes with the time. A SystemAdmin has a name and no id, and a seed has nobody.
    [Test]
    public void EachStatement_KeepsItsPerson_AndReplacesTheOneBefore()
    {
        var portfolio = Model();
        StatedBy(portfolio).ShouldBe((null, null));

        portfolio.StatePurpose("Shares and bonds.", null, ["Balanced"], At, Alex);
        StatedBy(portfolio).ShouldBe((9, "Alex Adviser"));

        portfolio.StatePurpose(null, null, [], At.AddDays(1), new PurposeAuthor(null, "Sam System"));
        StatedBy(portfolio).ShouldBe((null, "Sam System"), "one that clears all three names its person too");

        portfolio.StatePurpose("Shares and bonds.", null, [], At.AddDays(2), Alex);
        portfolio.StatePurpose("Shares.", null, [], At.AddDays(3));
        StatedBy(portfolio).ShouldBe((null, null), "Alex did not write this one");
    }

    [Test]
    public void Create_TakesAPurpose_WithItsPerson()
    {
        var portfolio = Model(purpose: new PortfolioPurpose("Shares and bonds.", null, ["Balanced"], At, Alex));

        portfolio.Description.ShouldBe("Shares and bonds.");
        Names(portfolio).ShouldBe(["Balanced"]);
        portfolio.PurposeStatedAt.ShouldBe(At);
        StatedBy(portfolio).ShouldBe((9, "Alex Adviser"));
    }

    [Test]
    public void Create_WithAPurposeThatStatesNothing_HasNoTimeAndNoPerson()
    {
        var portfolio = Model(purpose: new PortfolioPurpose(" ", null, [], At, Alex));

        ShouldHaveNone(portfolio);
        portfolio.PurposeStatedAt.ShouldBeNull();
        StatedBy(portfolio).ShouldBe((null, null));
    }

    [Test]
    public void TheTexts_AreAtMost1000Characters()
    {
        Portfolio.PurposeRefusals($" {new string('d', 1000)} ", new string('o', 1000), []).ShouldBeEmpty();
        Portfolio.PurposeRefusals(new string('d', 1001), new string('o', 1001), []).ShouldBe(
        [
            new PortfolioPurposeRefusal("Description", "Description must be at most 1000 characters."),
            new PortfolioPurposeRefusal("Objective", "Objective must be at most 1000 characters.")
        ]);
    }

    private static (int? UserId, string? Name) StatedBy(Portfolio portfolio) =>
        (portfolio.PurposeStatedByUserId, portfolio.PurposeStatedByName);

    private static IEnumerable<TestCaseData> RefusedNames()
    {
        yield return Case("an 11th name", Enumerable.Range(1, 11).Select(number => $"Profile {number}").ToArray());
        yield return Case("a name twice in another case", "Balanced", " balanced ");
        yield return Case("an empty name", "Balanced", "");
        yield return Case("no name", "Balanced", null);
        yield return Case("a name of 51 characters", new string('p', 51));

        static TestCaseData Case(string name, params string?[] names) => new TestCaseData((object)names).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(RefusedNames))]
    public void NamesThatCannotBeStored_AreRefused(string?[] names)
    {
        var portfolio = Model();

        Portfolio.PurposeRefusals(null, null, names).ShouldBe([new PortfolioPurposeRefusal("SuitedProfiles", ProfilesMessage)]);
        Should.Throw<DomainException>(() => portfolio.StatePurpose("Shares.", null, names!, At)).Message.ShouldBe(ProfilesMessage);
        ShouldHaveNone(portfolio);
        portfolio.PurposeStatedAt.ShouldBeNull();
    }

    [Test]
    public void TenNamesOf50Characters_AreTaken()
    {
        Portfolio.PurposeRefusals(null, null, Enumerable.Range(0, 10).Select(number => $"{number}{new string('p', 49)}").ToArray())
            .ShouldBeEmpty();
    }

    [Test]
    public void AChangeOfTheNameOrTheWeights_LeavesThePurpose_AndAPurposeRaisesNoEvent()
    {
        var portfolio = Model();
        portfolio.ClearDomainEvents();

        portfolio.StatePurpose("Shares and bonds.", "Moderate growth.", ["Balanced"], At);

        portfolio.DomainEvents.ShouldBeEmpty();

        portfolio.Rename("Another name");
        portfolio.ReplaceLines([(10, 50m), (11, 50m)]);

        portfolio.Description.ShouldBe("Shares and bonds.");
        portfolio.Objective.ShouldBe("Moderate growth.");
        Names(portfolio).ShouldBe(["Balanced"]);
        portfolio.PurposeStatedAt.ShouldBe(At);
    }

    [TestCase("Balanced", SuitedProfileMatch.Named)]
    [TestCase(" gROWTH ", SuitedProfileMatch.Named)]
    [TestCase("Defensive", SuitedProfileMatch.NotNamed)]
    [TestCase("Steady", SuitedProfileMatch.NotNamed)]
    public void MatchFor_SaysWhetherTheProfileIsNamed(string profile, SuitedProfileMatch match)
    {
        var portfolio = Model();
        portfolio.StatePurpose(null, null, ["Balanced", "Growth"], At);

        portfolio.MatchFor(profile, FirmList).ShouldBe(match);
    }

    [Test]
    public void MatchFor_WithNoSuitedProfile_IsNotStated()
    {
        var portfolio = Model();
        portfolio.StatePurpose("Shares and bonds.", null, [], At);

        portfolio.MatchFor("Balanced", FirmList).ShouldBe(SuitedProfileMatch.NotStated);
    }

    [Test]
    public void MatchFor_ANameThatIsOffTheList_CountsForNothing()
    {
        string[] renamed = ["Defensive", "Moderate", "Growth"];
        var alone = Model();
        alone.StatePurpose(null, null, ["Balanced"], At);
        var besideAnother = Model();
        besideAnother.StatePurpose(null, null, ["Balanced", "Growth"], At);

        alone.MatchFor("Balanced", renamed).ShouldBe(SuitedProfileMatch.NotStated);
        alone.MatchFor("Moderate", renamed).ShouldBe(SuitedProfileMatch.NotStated);
        besideAnother.MatchFor("Balanced", renamed).ShouldBe(SuitedProfileMatch.NotNamed);
        besideAnother.MatchFor("Growth", renamed).ShouldBe(SuitedProfileMatch.Named);
    }

    private static void ShouldHaveNone(Portfolio portfolio)
    {
        portfolio.HasPurpose.ShouldBeFalse();
        portfolio.Description.ShouldBeNull();
        portfolio.Objective.ShouldBeNull();
        portfolio.SuitedProfiles.ShouldBeEmpty();
    }

    private static IEnumerable<string> Names(Portfolio portfolio) =>
        portfolio.SuitedProfiles.Select(row => row.Name).Order(StringComparer.Ordinal);

    private static Portfolio Model(int tenantId = 1, PortfolioPurpose? purpose = null) => Portfolio.Create(
        tenantId, "Balanced model", Currency.Create("NZD", "New Zealand Dollar", 2), [(10, 60m), (11, 40m)], purpose: purpose);
}
