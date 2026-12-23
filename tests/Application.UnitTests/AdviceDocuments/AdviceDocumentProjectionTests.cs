using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.AdviceDocuments.AdviceDocumentFixture;

namespace MyWealthV2.Application.UnitTests.AdviceDocuments;

/// <summary>Goal-projections R35, R36: the part "What this may lead to" of the advice document: every sentence of it, and that
/// each figure is a field of the record.</summary>
public class AdviceDocumentProjectionTests
{
    private const string MayLead = "What this may lead to";

    private static readonly string[] Statements =
    [
        "An assumed return is after fees and tax, as Demo Wealth Limited estimates them. No fee and no tax is taken off beside it.",
        "The estimates count only the money named above. They take no account of other savings or income you may have or be "
            + "entitled to, such as New Zealand Superannuation.",
        "The assumptions are about the future: what returns and prices will do, and that the amounts shown are added each year. "
            + "What happens will differ, and the result may be much lower or higher."
    ];

    [Test]
    public void TheProjectionOfTheExample_IsPrintedWithWhatItWasWorkedOutFrom() => Lines(BuildWith(Projecting(Retire)), MayLead).ShouldBe(
    [
        "These are estimates, not promises. They show what the money named below may come to if every assumption holds.",
        "# Retire at 65, by 2051-12-29",
        "About 326,000 NZD on that day, in today's money.",
        "Spent over 25 years from then, that would be about 270 NZD a week, in today's money.",
        "You told us this goal needs 400,000.00 NZD in today's money. The estimate is 74,000.00 NZD below that.",
        "Worked out on 2026-12-29 from:",
        "Counted or assumed | Figure",
        "In the account Term deposit | 20,000.00 NZD",
        "Other money you count for this goal | 30,000.00 NZD",
        "Starting amount | 50,000.00 NZD",
        "Added each year | 6,000.00 NZD, rising by 3.5 % a year",
        "Years | 25",
        "Assumed return | 4.5 % a year, the return Demo Wealth Limited assumes for the risk profile Growth",
        "Assumed inflation | 2 % a year",
        "Assumed return while the money is spent | 2.5 % a year",
        "The assumptions are those of Demo Wealth Limited, version 3.",
        "The rates of the Schedule for KiwiSaver statements.",
        .. Statements
    ]);

    [Test]
    public void ThePart_IsBetweenWhatTheAdviceRestsOnAndWhatItCosts_AndOnlyWithAProjection()
    {
        BuildWith(Projecting(Retire)).Parts.Select(part => part.Heading).Skip(3).Take(3)
            .ShouldBe(["What this advice rests on", MayLead, "What it costs"]);
        Build().Parts.Select(part => part.Heading).ShouldNotContain(MayLead);
    }

    [TestCase("Reaches", 26000, "You told us this goal needs 400,000.00 NZD in today's money. The estimate is 26,000.00 NZD above that.")]
    [TestCase("Reaches", 0, "You told us this goal needs 400,000.00 NZD in today's money. The estimate equals that.")]
    [TestCase("Short", -1000, "You told us this goal needs 400,000.00 NZD in today's money. The estimate is 1,000.00 NZD below that.")]
    [TestCase("OtherCurrency", null, "You gave the amount of this goal in NZD. It is not compared with this estimate.")]
    [TestCase("NoAmount", null, null)]
    public void TheComparison_IsOneSentence_OrNone(string comparison, int? difference, string? sentence)
    {
        var projection = Retire with { Result = Retire.Result! with { Comparison = comparison, Difference = difference, Weekly = null } };

        var lines = Lines(BuildWith(Projecting(projection)), MayLead);

        lines.Skip(3).TakeWhile(line => !line.StartsWith("Worked out on", StringComparison.Ordinal))
            .ShouldBe(sentence is null ? [] : [sentence]);
    }

    [TestCase(null)]
    [TestCase(0)]
    public void WhatWasNotCounted_IsLeftOut(int? nothing)
    {
        var projection = Retire with
        {
            Accounts = [], OtherAmount = nothing, ContributionPerYear = nothing, SpendingYears = null,
            Result = Retire.Result! with { Weekly = null, Assumptions = Retire.Result.Assumptions with { Basis = null } }
        };

        var lines = Lines(BuildWith(Projecting(projection)), MayLead);

        lines.SkipWhile(line => !line.StartsWith("Counted", StringComparison.Ordinal)).ShouldBe(
        [
            "Counted or assumed | Figure",
            "Starting amount | 50,000.00 NZD",
            "Years | 25",
            "Assumed return | 4.5 % a year, the return Demo Wealth Limited assumes for the risk profile Growth",
            "Assumed inflation | 2 % a year",
            "The assumptions are those of Demo Wealth Limited, version 3.",
            .. Statements
        ]);
        lines.ShouldNotContain(line => line.StartsWith("Spent over", StringComparison.Ordinal));
    }

    [Test]
    public void AValueThatLeftSomethingOut_SaysSoUnderTheValue()
    {
        var projection = Retire with
        {
            Accounts = [new GoalProjectionAccountDto(Guid.NewGuid(), "Shares", 1000m, false), .. Retire.Accounts]
        };

        Lines(BuildWith(Projecting(projection)), MayLead).ShouldContain(
            "In the account Shares | 1,000.00 NZD\nThis leaves out holdings that had no price on that day.");
    }

    /// <summary>The rounded figures have no decimal places in any currency; every other amount has those of its currency.</summary>
    [Test]
    public void AnAmount_HasTheFormatOfItsCurrency_ButTheRoundedFiguresHaveNoDecimalPlaces()
    {
        var yen = Retire with { Currency = "JPY", Result = Retire.Result! with { Comparison = "OtherCurrency", Difference = null } };

        var lines = Lines(BuildWith(Projecting(yen)), MayLead);

        lines.ShouldContain("About 326,000 JPY on that day, in today's money.");
        lines.ShouldContain("Starting amount | 50,000 JPY");
    }

    [Test]
    public void SpentOverOneYear_SaysYear() =>
        Lines(BuildWith(Projecting(Retire with { SpendingYears = 1 })), MayLead)
            .ShouldContain("Spent over 1 year from then, that would be about 270 NZD a week, in today's money.");

    [Test]
    public void SeveralProjections_AreInTheOrderOfTheRecord_AndNameTheirVersionOnce_UnlessItDiffers()
    {
        const string Three = "The assumptions are those of Demo Wealth Limited, version 3.";
        const string Four = "The assumptions are those of Demo Wealth Limited, version 4.";
        var travel = Retire with { Goal = Retire.Goal with { Name = "A year of travel" } };
        var ofFour = travel with { Result = travel.Result! with { Assumptions = travel.Result.Assumptions with { Version = 4 } } };

        Marked(Projecting(travel, Retire)).ShouldBe(["# A year of travel, by 2051-12-29", "# Retire at 65, by 2051-12-29", Three]);
        Marked(Projecting(Retire, ofFour)).ShouldBe(["# Retire at 65, by 2051-12-29", Three, "# A year of travel, by 2051-12-29", Four]);

        static string[] Marked(Func<AdviceRecordDto, AdviceRecordDto> change) =>
            Lines(BuildWith(change), MayLead).Where(line => line[0] == '#' || line == Three || line == Four).ToArray();
    }

    private static Func<AdviceRecordDto, AdviceRecordDto> Projecting(params GoalProjectionDto[] projections) =>
        record => record with { Projections = projections };

    /// <summary>The projection of goal-projections §1.1, with a part of the starting amount in an account.</summary>
    private static GoalProjectionDto Retire { get; } = new(
        new GoalProjectionGoalDto(Guid.NewGuid(), "Retire at 65", new FactFindAmountDto(400_000m, "NZD"), new DateOnly(2051, 12, 29)),
        "NZD",
        [new GoalProjectionAccountDto(Guid.NewGuid(), "Term deposit", 20_000m, true)],
        30_000m,
        6_000m,
        "Growth",
        25,
        [],
        new GoalProjectionResultDto(
            GivenOn, 25, 50_000m, true,
            new GoalProjectionAssumptionsDto(3, "The rates of the Schedule for KiwiSaver statements.", 4.5m, 2m, 3.5m, 2.5m),
            326_000m, "Short", -74_000m, 270m));
}
