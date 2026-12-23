using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.GoalProjections;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.GoalProjections;

/// <summary>Goal-projections R4 to R7 and R9: what a version of the projection assumptions holds, and what a write of one is
/// refused for.</summary>
public class ProjectionAssumptionsTests
{
    private static readonly string[] Profiles = ["Defensive", "Conservative", "Balanced", "Growth", "Aggressive"];

    [Test]
    public void TheStartingVersion_HasTheValuesOfTheSchedule()
    {
        var version = ProjectionAssumptionsVersion.Starting(7);

        (version.TenantId, version.Number, version.IsStarting).ShouldBe((7, 1, true));
        version.Basis.ShouldBe(
            "The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.");
        (version.InflationPercent, version.ContributionGrowthPercent, version.SpendingReturnPercent).ShouldBe((2m, 3.5m, 2.5m));
        version.ReturnsInOrder().Select(row => (row.ProfileName, row.ReturnPercent)).ShouldBe(
            [("Defensive", 1.5m), ("Conservative", 2.5m), ("Balanced", 3.5m), ("Growth", 4.5m), ("Aggressive", 5.5m)]);
    }

    [Test]
    public void AWrittenVersion_HoldsTheWholeDocument_InTheOrderSent()
    {
        var version = ProjectionAssumptionsVersion.Write(
            7, 2, Content(basis: "  Our committee's view.  ", returns: [new("Growth", 4m), new("Balanced", 3.25m)]), Profiles);

        (version.TenantId, version.Number, version.IsStarting, version.Basis).ShouldBe((7, 2, false, "Our committee's view."));
        (version.InflationPercent, version.ContributionGrowthPercent, version.SpendingReturnPercent).ShouldBe((2m, 3m, 2.5m));
        version.ReturnsInOrder().Select(row => (row.Position, row.ProfileName, row.ReturnPercent))
            .ShouldBe([(0, "Growth", 4m), (1, "Balanced", 3.25m)]);
    }

    /// <summary>R4, R9: version 1 is the starting one, so a write has a higher number.</summary>
    [TestCase(1)]
    [TestCase(0)]
    public void AWrite_WithTheNumberOfTheStartingVersion_Throws(int number) =>
        Should.Throw<DomainException>(() => ProjectionAssumptionsVersion.Write(7, number, Content(), Profiles));

    /// <summary>R7: matched after trimming and without regard to case, and stored as the list writes it.</summary>
    [Test]
    public void AProfile_IsStoredAsTheListWritesIt_AndIsFoundWithoutRegardToCase()
    {
        var version = ProjectionAssumptionsVersion.Write(7, 2, Content(returns: [new("  gROWTH ", 4m)]), Profiles);

        version.Returns.Single().ProfileName.ShouldBe("Growth");
        version.ReturnFor(" growth ")!.ReturnPercent.ShouldBe(4m);
        version.ReturnFor("Balanced").ShouldBeNull();
        version.ReturnFor(null).ShouldBeNull();
        version.ReturnFor(" ").ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ABasisWithNothingInIt_IsNone(string? basis)
    {
        Content(basis: basis).Refusals(Profiles).ShouldBeEmpty();
        ProjectionAssumptionsVersion.Write(7, 2, Content(basis: basis), Profiles).Basis.ShouldBeNull();
    }

    [Test]
    public void ABasis_HasAtMost500Characters_AfterTrimming()
    {
        Content(basis: $" {new string('b', 500)} ").Refusals(Profiles).ShouldBeEmpty();
        ShouldRefuse(Content(basis: new string('b', 501)), "Basis", "Basis must be at most 500 characters.");
    }

    [TestCase("0")]
    [TestCase("20")]
    [TestCase("3.25")]
    [TestCase("3.500")]
    public void APercentageFrom0To20_WithAtMost2Places_IsTaken(string text)
    {
        var percent = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        new ProjectionAssumptionsContent(null, percent, percent, percent, [new("Growth", percent)])
            .Refusals(Profiles).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("-0.01")]
    [TestCase("20.01")]
    [TestCase("3.255")]
    public void AnyOtherPercentage_IsRefusedAtItsKey(string? text)
    {
        decimal? percent = text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        ShouldRefuse(
            new ProjectionAssumptionsContent(null, percent, 3m, 2m, [new("Growth", 4m)]), "InflationPercent",
            "InflationPercent is required and must be a percentage from 0 to 20 with at most 2 decimal places.");
        ShouldRefuse(
            new ProjectionAssumptionsContent(null, 2m, percent, 2m, [new("Growth", 4m)]), "ContributionGrowthPercent",
            "ContributionGrowthPercent is required and must be a percentage from 0 to 20 with at most 2 decimal places.");
        ShouldRefuse(
            new ProjectionAssumptionsContent(null, 2m, 3m, percent, [new("Growth", 4m)]), "SpendingReturnPercent",
            "SpendingReturnPercent is required and must be a percentage from 0 to 20 with at most 2 decimal places.");
        ShouldRefuse(Content(returns: [new("Growth", percent)]), "Returns", ReturnsMessage);
    }

    [Test]
    public void TheReturns_NameAProfileOfTheListOnce_AndThereIsOneAtLeast()
    {
        ShouldRefuse(Content(returns: []), "Returns", ReturnsMessage);
        ShouldRefuse(Content(returns: [new(null, 4m)]), "Returns", ReturnsMessage);
        ShouldRefuse(Content(returns: [new(" ", 4m)]), "Returns", ReturnsMessage);
        ShouldRefuse(Content(returns: [new("Growth", 4m), new(" growth", 4m)]), "Returns", ReturnsMessage);
        ShouldRefuse(Content(returns: [new("Speculative", 4m)]), "Returns", ReturnsMessage);
        var eleven = Enumerable.Range(1, 11).Select(number => $"Profile {number}").ToList();
        Content(returns: eleven.Take(10).Select(name => new ProfileReturnEntry(name, 4m)).ToList()).Refusals(eleven).ShouldBeEmpty();
        Content(returns: eleven.Select(name => new ProfileReturnEntry(name, 4m)).ToList()).Refusals(eleven)
            .ShouldBe([new GoalProjectionRefusal("Returns", ReturnsMessage)]);
    }

    /// <summary>The shape is checked before the firm's list is read; only the names wait for it.</summary>
    [Test]
    public void WithoutTheList_TheNamesAreNotLookedUp()
    {
        Content(returns: [new("Speculative", 4m)]).Refusals().ShouldBeEmpty();
        Content(returns: [new("Speculative", 4m), new("speculative", 4m)]).Refusals()
            .ShouldBe([new GoalProjectionRefusal("Returns", ReturnsMessage)]);
    }

    /// <summary>R7: the platform does not check that a profile with more risk has a higher return.</summary>
    [Test]
    public void ALowerReturnForMoreRisk_IsTaken() =>
        Content(returns: [new("Defensive", 9m), new("Aggressive", 1m)]).Refusals(Profiles).ShouldBeEmpty();

    [Test]
    public void EachKey_IsReportedOnce()
    {
        new ProjectionAssumptionsContent(new string('b', 501), null, null, null, []).Refusals(Profiles)
            .Select(refusal => refusal.Field)
            .ShouldBe(["Basis", "InflationPercent", "ContributionGrowthPercent", "SpendingReturnPercent", "Returns"]);
    }

    private const string ReturnsMessage =
        "Returns must give 1 to 10 returns, each for a risk profile of the firm's current list named once, as a percentage from 0 to 20 with at most 2 decimal places.";

    /// <summary>One refusal, and a write that throws its message.</summary>
    private static void ShouldRefuse(ProjectionAssumptionsContent content, string field, string message)
    {
        content.Refusals(Profiles).ShouldBe([new GoalProjectionRefusal(field, message)]);
        Should.Throw<DomainException>(() => ProjectionAssumptionsVersion.Write(7, 2, content, Profiles)).Message.ShouldBe(message);
    }

    private static ProjectionAssumptionsContent Content(string? basis = null, IReadOnlyList<ProfileReturnEntry>? returns = null) =>
        new(basis, 2m, 3m, 2.5m, returns ?? [new("Growth", 4m)]);
}
